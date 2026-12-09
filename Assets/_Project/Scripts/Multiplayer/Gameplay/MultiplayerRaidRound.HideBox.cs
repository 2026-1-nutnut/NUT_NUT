using Unity.Netcode;
using UnityEngine;

namespace NutNut.Multiplayer
{
    public sealed partial class MultiplayerRaidRound
    {
        private const ulong EmptyBox = ulong.MaxValue;
        private Transform hideBox, hideBoxLid;
        private ulong boxOccupant = EmptyBox;
        private bool lidOpen = true;

        private void InitializeHideBoxes()
        {
            if (art.hideBoxModel == null) return;
            var anchor = FindFirstObjectByType<MultiplayerHideBoxAnchor>();
            if (anchor == null && selection.MapId != "house-raid") return;
            Vector3 position = anchor != null ? anchor.transform.position : new Vector3(3.15f, .065f, .8f);
            var rotation = anchor != null ? anchor.transform.rotation : Quaternion.identity;
            hideBox = Instantiate(art.hideBoxModel, position, rotation, transform).transform;
            hideBox.localScale = Vector3.one * .68f;
            hideBoxLid = hideBox.Find("Lid");
            ApplyHideBox(EmptyBox, true);
        }

        private bool IsHidden(ulong id) => id == boxOccupant;

        private bool TryUseHideBox(RaidParticipant player)
        {
            if (hideBox == null) return false;
            if (IsHidden(player.Id))
            {
                ApplyHideBox(EmptyBox, true);
                PublishState();
                return true;
            }
            Vector3 target = hideBox.position + Vector3.up * .3f;
            float reach = player.Human ? 1.35f : .7f;
            if ((target - player.Root.transform.position).sqrMagnitude > reach * reach ||
                !HasLineOfSight(player, target)) return false;
            if (player.Human)
            {
                ApplyHideBox(EmptyBox, true);
            }
            else if (boxOccupant == EmptyBox)
            {
                player.Input = Vector2.zero;
                player.Vertical = 0;
                ApplyHideBox(player.Id, false);
            }
            else return true;
            PublishState();
            return true;
        }

        private void ReleaseHideBox(ulong id)
        {
            if (IsHidden(id)) ApplyHideBox(EmptyBox, true);
        }

        private void ApplyHideBox(ulong occupant, bool open)
        {
            if (boxOccupant != occupant && pawns.TryGetValue(boxOccupant, out var previous))
                SetVisibleOutsideBox(previous, true);
            boxOccupant = occupant;
            lidOpen = open;
            if (pawns.TryGetValue(occupant, out var current)) SetVisibleOutsideBox(current, false);
            if (hideBoxLid != null) hideBoxLid.localRotation = Quaternion.Euler(open ? -106f : 0f, 0, 0);
        }

        private static void SetVisibleOutsideBox(RaidParticipant p, bool visible)
        {
            foreach (var renderer in p.Root.GetComponentsInChildren<Renderer>(true))
                renderer.forceRenderingOff = !visible;
            if (p.Motor != null && p.Fate == RaidFate.Playing) p.Motor.enabled = visible;
        }

        private void WriteHideBoxes(FastBufferWriter data)
        {
            data.WriteValueSafe(boxOccupant);
            data.WriteValueSafe(lidOpen);
        }

        private void ReadHideBoxes(FastBufferReader data)
        {
            data.ReadValueSafe(out ulong occupant);
            data.ReadValueSafe(out bool open);
            ApplyHideBox(occupant, open);
        }
    }
}
