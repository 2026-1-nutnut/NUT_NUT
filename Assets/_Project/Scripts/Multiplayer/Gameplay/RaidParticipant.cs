using UnityEngine;

namespace NutNut.Multiplayer
{
    internal enum RaidFate : byte { Playing, Escaped, Expelled, Left, TimedOut }
    internal enum RaidAction : byte { Use, Grab, Jump, Pouch }

    internal sealed class RaidParticipant
    {
        public readonly ulong Id;
        public readonly string Nickname;
        public readonly byte Skin; // 0 = human, 1/2/3 = original/plum/navy squirrel.
        public readonly GameObject Root;
        public readonly CharacterController Motor;
        public bool Human => Skin == 0;
        public bool IsSquirrelInside => !Human && Fate == RaidFate.Playing;
        public int ExtractedValue => !Human && Fate == RaidFate.Escaped ? Banked : 0;
        public int Lives = 2, Carried, Banked, PouchValue;
        public IRoundBag Bag;
        public RaidFate Fate;
        public double ImmuneUntil, StunnedUntil, NextGrab, LastInputTime, NextUse, VaultEnds;
        public Vector3 VaultStart, VaultTarget;
        public bool VaultWindow;
        public Vector2 Input;
        public float Yaw, Vertical;
        public uint InputSequence, ActionSequence;
        public Vector3 Target;
        public float TargetYaw;
        private readonly Animator animator;
        private readonly SquirrelMovement moveSquirrel;
        public byte AirPhase, Slot;
        public float AimPitch;
        public bool JumpRequested, JumpHeld, Sneak;
        private bool walking;
        private float attackUntil;
        private Vector3 caughtAt, outside, throwDirection;
        private double expulsionBegan;
        public bool ShowingExpulsion { get; private set; }

        public RaidParticipant(ulong id, byte skin, Vector3 position, Transform parent,
            bool authoritative, MultiplayerRaidArt art, string nickname)
        {
            Id = id;
            Nickname = nickname;
            Skin = skin;
            Root = new GameObject(Human ? "집주인" : $"다람쥐 {skin}");
            Root.transform.SetParent(parent, false);
            Root.transform.position = Target = position;
            var model = Object.Instantiate(Human ? art.humanModel : art.squirrelModel, Root.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                float scale = (Human ? 1.7f : .36f) / Mathf.Max(.02f, bounds.size.y);
                model.transform.localScale *= scale;
                model.transform.localPosition += Vector3.up * ((position.y - bounds.min.y) * scale);
            }
            animator = model.GetComponentInChildren<Animator>(true);
            if (animator == null && !Human) animator = model.AddComponent<Animator>();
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
                foreach (var renderer in renderers)
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        string name = materials[i] != null ? materials[i].name.ToLowerInvariant() : "";
                        if (!name.Contains("eye") && !name.Contains("nose")) renderer.SetPropertyBlock(properties, i);
                    }
                }
            }
            if (!authoritative) return;
            Motor = Root.AddComponent<CharacterController>();
            Motor.radius = Human ? .23f : .105f;
            Motor.height = Human ? 1.68f : .36f;
            Motor.center = Vector3.up * (Motor.height * .5f);
            Motor.stepOffset = Human ? .25f : .075f;
            Motor.skinWidth = .015f;
            Motor.minMoveDistance = 0;
            if (!Human) moveSquirrel = MultiplayerRoomServices.CreateMovement?.Invoke(Root);
        }

        public void Move(double now, bool unlocked, float dt)
        {
            if (Fate != RaidFate.Playing || Motor == null || !Motor.enabled) return;
            var input = unlocked && now >= StunnedUntil && now - LastInputTime < .25 && VaultEnds == 0
                ? Vector2.ClampMagnitude(Input, 1f) : Vector2.zero;
            if (moveSquirrel != null)
            {
                if (VaultEnds != 0) return;
                var before = Root.transform.position;
                bool active = unlocked && now >= StunnedUntil && now - LastInputTime < .25;
                AirPhase = moveSquirrel(input, Yaw, JumpRequested && active, JumpHeld && active, Sneak && active, Bag?.Load ?? 0f, dt);
                JumpRequested = false;
                Animate((Root.transform.position - before).sqrMagnitude > .000001f);
                return;
            }
            var rotation = Quaternion.Euler(0, Yaw, 0);
            var direction = rotation * new Vector3(input.x, 0, input.y);
            float speed = Human ? 3.65f : 3.1f;
            if (Motor.isGrounded && Vertical < 0) Vertical = -1.5f;
            Vertical = Mathf.Max(-15f, Vertical - 16f * dt);
            Motor.Move((direction * speed + Vector3.up * Vertical) * dt);
            Root.transform.rotation = rotation;
            Animate(input.sqrMagnitude > .001f);
        }

        public void SetFate(RaidFate value)
        {
            Fate = value;
            Root.SetActive(Fate == RaidFate.Playing || Fate == RaidFate.Expelled && ShowingExpulsion);
        }

        public void Expel(Vector3 caught, Transform front, double now)
        {
            if (Fate == RaidFate.Expelled) return;
            if (Motor != null) Motor.enabled = false;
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
            if (!Human && animator != null) animator.SetInteger("AirPhase", AirPhase);
            if (animator == null || Time.unscaledTime < attackUntil || walking == moving) return;
            walking = moving;
            if (Human) animator.CrossFade(moving ? "Walk" : "Idle", .1f);
            else animator.SetBool("IsMoving", moving);
        }

        public void ShowGrab()
        {
            if (Human && animator != null) animator.CrossFade("Attack", .06f);
            attackUntil = Time.unscaledTime + .45f;
            walking = true;
        }
    }
}
