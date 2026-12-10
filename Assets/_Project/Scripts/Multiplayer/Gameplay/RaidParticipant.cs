using UnityEngine;

namespace NutNut.Multiplayer
{
    internal enum RaidFate : byte { Playing, Escaped, Expelled, Left, TimedOut }
    internal enum RaidAction : byte { Use, UseEquipment, Jump, Pouch, SelectBat, SelectSnare, SelectStickyTrap }
    internal enum RaidEquipment : byte { Bat, Snare, StickyTrap }

    internal sealed class RaidParticipant
    {
        public readonly ulong Id;
        public readonly string Nickname;
        public readonly byte Skin; // 0 = human, 1/2/3 = original/plum/navy squirrel.
        public readonly GameObject Root;
        public readonly CharacterController Motor;
        public bool Human => Skin == 0;
        public RaidEquipment Equipment { get; private set; }
        public bool HasSnare { get; private set; }
        public bool HasStickyTrap { get; private set; }
        public double SnaredUntil;
        public bool IsSquirrelInside => !Human && Fate == RaidFate.Playing;
        public int ExtractedValue => !Human && Fate == RaidFate.Escaped ? Banked : 0;
        public int Lives = 2, Carried, Banked, PouchValue;
        public IRoundBag Bag;
        public RaidFate Fate;
        public double ImmuneUntil, NextSwing, LastInputTime, NextUse, VaultEnds;
        public Vector3 VaultStart, VaultTarget;
        public bool VaultWindow;
        public Vector2 Input;
        public float Yaw, Vertical;
        public uint InputSequence, ActionSequence;
        public Vector3 Target;
        public Quaternion TargetRotation = Quaternion.identity;
        private readonly Renderer[] modelRenderers;
        private readonly Animator animator;
        private readonly RaidBat bat;
        private Transform firstPersonView;
        private Rigidbody ragdoll;
        private CapsuleCollider ragdollShape;
        private readonly Vector3 spawnFeet;
        private Vector3 recoveryAnchor;
        private bool walking;
        private float attackUntil;
        private Vector3 caughtAt, outside, throwDirection;
        private double expulsionBegan;
        public bool ShowingExpulsion { get; private set; }
        public bool KnockedBack { get; private set; }
        public double KnockbackEnds { get; private set; }

        public RaidParticipant(ulong id, byte skin, Vector3 position, Transform parent,
            bool authoritative, MultiplayerRaidArt art, string nickname)
        {
            Id = id;
            Nickname = nickname;
            Skin = skin;
            spawnFeet = position;
            Root = new GameObject(Human ? "집주인" : $"다람쥐 {skin}");
            Root.transform.SetParent(parent, false);
            Root.transform.position = Target = position;
            var model = Object.Instantiate(Human ? art.humanModel : art.squirrelModel, Root.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            modelRenderers = model.GetComponentsInChildren<Renderer>(true);
            if (modelRenderers.Length > 0)
            {
                Bounds bounds = modelRenderers[0].bounds;
                foreach (var renderer in modelRenderers) bounds.Encapsulate(renderer.bounds);
                float scale = (Human ? 1.7f : .36f) / Mathf.Max(.02f, bounds.size.y);
                model.transform.localScale *= scale;
                model.transform.localPosition += Vector3.up * ((position.y - bounds.min.y) * scale);
            }
            animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.runtimeAnimatorController = Human ? art.humanAnimations : art.squirrelAnimations;
                animator.applyRootMotion = false;
            }
            if (skin >= 2)
            {
                var tint = skin == 2 ? new Color(.64f, .24f, .54f) : new Color(.23f, .32f, .66f);
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", tint);
                properties.SetColor("_Color", tint);
                foreach (var renderer in modelRenderers)
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        string name = materials[i] != null ? materials[i].name.ToLowerInvariant() : "";
                        if (!name.Contains("eye") && !name.Contains("nose")) renderer.SetPropertyBlock(properties, i);
                    }
                }
            }
            if (Human)
            {
                HasSnare = HasStickyTrap = true;
                Transform hand = animator != null && animator.avatar != null && animator.avatar.isValid && animator.isHuman
                    ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
                bat = RaidBat.Create(Root.transform, hand, art.batModel);
            }
            if (!authoritative) return;
            Motor = Root.AddComponent<CharacterController>();
            Motor.radius = Human ? .23f : .105f;
            Motor.height = Human ? 1.68f : .36f;
            Motor.center = Vector3.up * (Motor.height * .5f);
            Motor.stepOffset = Human ? .25f : .075f;
            Motor.skinWidth = .015f;
            Motor.minMoveDistance = 0;
        }

        public void SetEquipment(RaidEquipment slot, bool hasSnare, bool hasStickyTrap)
        {
            Equipment = slot;
            HasSnare = hasSnare;
            HasStickyTrap = hasStickyTrap;
            if (bat != null) bat.gameObject.SetActive(slot == RaidEquipment.Bat);
        }

        public void Move(double now, bool unlocked, float dt, bool onStickyTrap)
        {
            if (Fate != RaidFate.Playing || Motor == null || !Motor.enabled || KnockedBack) return;
            var input = unlocked && now >= SnaredUntil && now - LastInputTime < .25 && VaultEnds == 0
                ? Vector2.ClampMagnitude(Input, 1f) : Vector2.zero;
            var rotation = Quaternion.Euler(0, Yaw, 0);
            var direction = rotation * new Vector3(input.x, 0, input.y);
            float speed = Human ? 3.65f : 3.1f;
            if (onStickyTrap) speed *= .8f;
            if (Motor.isGrounded && Vertical < 0) Vertical = -1.5f;
            Vertical = Mathf.Max(-15f, Vertical - 16f * dt);
            Motor.Move((direction * speed + Vector3.up * Vertical) * dt);
            Root.transform.rotation = rotation;
            Animate(input.sqrMagnitude > .001f);
        }

        public void SetFate(RaidFate value)
        {
            if (value != RaidFate.Playing && KnockedBack) StopKnockback();
            Fate = value;
            Root.SetActive(Fate == RaidFate.Playing || Fate == RaidFate.Expelled && ShowingExpulsion);
        }

        public void Expel(Vector3 caught, Transform front, double now)
        {
            if (Fate == RaidFate.Expelled) return;
            if (Motor != null) Motor.enabled = false;
            Root.transform.rotation = Quaternion.LookRotation(front.forward, Vector3.up);
            caughtAt = caught;
            throwDirection = front.forward;
            outside = front.position + throwDirection * 1.25f;
            expulsionBegan = now;
            ShowingExpulsion = true;
            SetFate(RaidFate.Expelled);
        }

        public void UpdateExpulsion(double now)
        {
            if (!ShowingExpulsion) return;
            float t = (float)(now - expulsionBegan);
            if (t < .25f)
                Root.transform.position = caughtAt + (Vector3.up + throwDirection * .25f) * t;
            else
            {
                float landing = Mathf.Clamp01((t - .25f) / .6f);
                Root.transform.position = outside - throwDirection * ((1 - landing) * .45f) +
                    Vector3.up * (.5f * (1 - landing * landing));
            }
            if (t < 1.1f) return;
            ShowingExpulsion = false;
            Root.SetActive(false);
        }

        public void Animate(bool moving)
        {
            if (animator == null || KnockedBack || Time.unscaledTime < attackUntil) return;
            if (attackUntil == 0f && walking == moving) return;
            attackUntil = 0f;
            walking = moving;
            if (Human) animator.CrossFade(moving ? "Walk" : "Idle", .1f);
            else animator.SetBool("IsMoving", moving);
        }

        public void ShowSwing()
        {
            if (Human && animator != null) animator.CrossFade("Attack", .06f);
            bat?.Swing();
            attackUntil = Time.unscaledTime + RaidBat.SwingDuration;
            walking = true;
        }

        public void UpdateBat()
        {
            if (firstPersonView == null) bat?.Pose(null);
        }

        public void SetFirstPersonView(Transform view)
        {
            if (firstPersonView != view)
            {
                firstPersonView = view;
                foreach (var renderer in modelRenderers) renderer.forceRenderingOff = view != null;
            }
            bat?.Pose(view);
        }

        public bool OwnsCollider(Collider collider) => collider == Motor || collider == ragdollShape;

        public void BeginKnockback(Vector3 direction, double now)
        {
            recoveryAnchor = VaultEnds > 0 ? VaultStart : Root.transform.position;
            VaultEnds = 0;
            Motor.enabled = false;
            Input = Vector2.zero;
            SetKnockedBack(true);
            KnockbackEnds = now + 1.15;

            if (ragdoll == null)
            {
                ragdoll = Root.AddComponent<Rigidbody>();
                ragdoll.mass = .35f;
                ragdoll.linearDamping = .25f;
                ragdoll.angularDamping = 1.2f;
                var shape = new GameObject("Knockback physics");
                shape.transform.SetParent(Root.transform, false);
                ragdollShape = shape.AddComponent<CapsuleCollider>();
                ragdollShape.center = Motor.center;
                ragdollShape.radius = Motor.radius;
                ragdollShape.height = Motor.height;
            }
            ragdollShape.enabled = true;
            ragdoll.isKinematic = false;
            ragdoll.useGravity = true;
            ragdoll.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ragdoll.interpolation = RigidbodyInterpolation.Interpolate;
            ragdoll.linearVelocity = direction * 2.6f + Vector3.up * 2.5f;
            ragdoll.angularVelocity = Vector3.Cross(Vector3.up, direction) * 10f + Vector3.up * 3.5f;
            ragdoll.WakeUp();
        }

        public bool TryRecoverKnockback(double now)
        {
            ragdollShape.enabled = false;
            Physics.SyncTransforms();
            Vector3 feetEstimate = ragdoll.worldCenterOfMass - Vector3.up * Motor.center.y;
            if (!MultiplayerRaidRound.TryFindClearFeet(feetEstimate, Motor.radius, Motor.height, out var feet) &&
                !MultiplayerRaidRound.TryFindClearFeet(recoveryAnchor, Motor.radius, Motor.height, out feet) &&
                !MultiplayerRaidRound.TryFindClearFeet(spawnFeet, Motor.radius, Motor.height, out feet))
            {
                ragdollShape.enabled = true;
                KnockbackEnds = now + .2;
                return false;
            }

            StopKnockback();
            Root.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, Yaw, 0f));
            Vertical = 0f;
            Motor.enabled = true;
            ImmuneUntil = now + 2.5;
            return true;
        }

        private void StopKnockback()
        {
            if (ragdoll != null)
            {
                ragdollShape.enabled = false;
                ragdoll.linearVelocity = Vector3.zero;
                ragdoll.angularVelocity = Vector3.zero;
                ragdoll.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                ragdoll.interpolation = RigidbodyInterpolation.None;
                ragdoll.useGravity = false;
                ragdoll.isKinematic = true;
            }
            SetKnockedBack(false);
        }

        public void SetKnockedBack(bool value)
        {
            if (KnockedBack == value) return;
            KnockedBack = value;
            if (animator != null) animator.enabled = !value;
        }
    }
}
