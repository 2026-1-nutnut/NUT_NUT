using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NutNut.Multiplayer
{
    public sealed partial class MultiplayerRaidRound
    {
        private const float TrapHalfWidth = .36f, TrapHalfDepth = .35f;
        private const double SnareDuration = 1;
        private const double StickyTrapLifetime = 60;

        private sealed class RaidTrap
        {
            public GameObject Visual;
            public Vector3 Position;
            public double ExpiresAt;
        }

        private RaidTrap snare, stickyTrap;

        private void SelectEquipment(RaidParticipant owner, RaidEquipment slot)
        {
            if (owner.Equipment == slot) return;
            owner.SetEquipment(slot, owner.HasSnare, owner.HasStickyTrap);
            PublishState();
        }

        private void UseEquipment(RaidParticipant owner, float aimYaw)
        {
            if (owner.Equipment == RaidEquipment.Bat)
            {
                if (Now >= owner.NextSwing) SwingBat(owner, aimYaw);
                return;
            }

            bool isSnare = owner.Equipment == RaidEquipment.Snare;
            if (!(isSnare ? owner.HasSnare : owner.HasStickyTrap) || !TryGetTrapFloor(owner, aimYaw, out var floor)) return;

            if (isSnare) SetTrap(ref snare, RaidEquipment.Snare, floor, 0);
            else SetTrap(ref stickyTrap, RaidEquipment.StickyTrap, floor, Now + StickyTrapLifetime);
            owner.SetEquipment(owner.Equipment, !isSnare && owner.HasSnare, isSnare && owner.HasStickyTrap);
            PublishState();
        }

        private static bool TryGetTrapFloor(RaidParticipant owner, float aimYaw, out Vector3 position)
        {
            Vector3 feet = owner.Root.transform.position;
            Vector3 forward = Quaternion.Euler(0, aimYaw, 0) * Vector3.forward;
            Vector3 ahead = feet + forward * 1.05f;
            position = default;
            if (!Physics.Raycast(ahead + Vector3.up * .45f, Vector3.down, out var floor, .75f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || floor.normal.y < .94f ||
                Mathf.Abs(floor.point.y - feet.y) > .28f) return false;
            if (Physics.Linecast(feet + Vector3.up * .35f, floor.point + Vector3.up * .12f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (Physics.CheckBox(floor.point + Vector3.up * .11f, new Vector3(TrapHalfWidth, .09f, TrapHalfDepth),
                    Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;

            position = floor.point;
            return true;
        }

        private static bool IsStandingOnTrap(RaidParticipant squirrel, RaidTrap trap)
        {
            if (trap == null || !squirrel.Motor.isGrounded || squirrel.VaultEnds > 0) return false;
            Vector3 offset = squirrel.Root.transform.position - trap.Position;
            return Mathf.Abs(offset.y) <= .12f && Mathf.Abs(offset.x) <= TrapHalfWidth && Mathf.Abs(offset.z) <= TrapHalfDepth;
        }

        private void TryTriggerSnare(RaidParticipant squirrel, double now)
        {
            if (!IsStandingOnTrap(squirrel, snare)) return;
            squirrel.SnaredUntil = now + SnareDuration;
            squirrel.Vertical = Mathf.Min(squirrel.Vertical, 0f);
            Vector3 position = snare.Position;
            SetTrap(ref snare, RaidEquipment.Snare, null, 0);
            PublishState();

            if (net.IsHost) PlayTrapNoise(position);
            using var data = new FastBufferWriter(sizeof(uint) + sizeof(float) * 3, Allocator.Temp);
            data.WriteValueSafe(epoch);
            data.WriteValueSafe(position);
            Broadcast(TrapNoise, data);
        }

        private bool ExpireStickyTrap(double now)
        {
            if (stickyTrap == null || now < stickyTrap.ExpiresAt) return false;
            SetTrap(ref stickyTrap, RaidEquipment.StickyTrap, null, 0);
            return true;
        }

        private void SetTrap(ref RaidTrap trap, RaidEquipment equipment, Vector3? position, double expiresAt)
        {
            if (trap != null && position == trap.Position && expiresAt == trap.ExpiresAt) return;
            if (trap != null) Destroy(trap.Visual);
            trap = null;
            if (!position.HasValue) return;

            bool isSnare = equipment == RaidEquipment.Snare;
            var visual = Instantiate(isSnare ? art.snareModel : art.stickyTrapModel, position.Value, Quaternion.identity, transform);
            visual.name = isSnare ? "덫" : "끈끈이 덫";
            trap = new RaidTrap { Position = position.Value, Visual = visual, ExpiresAt = expiresAt };
        }

        private void ReceiveTrapNoise(ulong sender, FastBufferReader data)
        {
            if (net.IsServer || sender != NetworkManager.ServerClientId) return;
            data.ReadValueSafe(out uint generation);
            data.ReadValueSafe(out Vector3 position);
            if (generation == epoch && outcome == Outcome.Playing) PlayTrapNoise(position);
        }

        private void PlayTrapNoise(Vector3 position)
        {
            var clip = Resources.Load<AudioClip>("RaidSfx/sfx_woodHit");
            if (clip == null) return;
            var sound = new GameObject("덫 발동음");
            sound.transform.SetParent(transform, false);
            sound.transform.position = position;
            var source = sound.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2;
            source.maxDistance = 15;
            source.Play();
            Destroy(sound, clip.length + .1f);
        }
    }
}
