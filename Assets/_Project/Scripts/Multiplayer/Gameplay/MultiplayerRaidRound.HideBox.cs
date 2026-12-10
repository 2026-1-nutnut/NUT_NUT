using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace NutNut.Multiplayer
{
    public sealed partial class MultiplayerRaidRound
    {
        private const ulong EmptyBox = ulong.MaxValue;
        private sealed class HideBox
        {
            internal Transform Root, Lid;
            internal ulong Occupant = EmptyBox;
        }
        private readonly List<HideBox> boxes = new();

        private void InitializeHideBoxes()
        {
            if (art.hideBoxModel == null) return;
            var anchor = FindFirstObjectByType<MultiplayerHideBoxAnchor>();
            if (anchor == null && selection.MapId != "house-raid") return;
            Vector3 position = anchor != null ? anchor.transform.position : new Vector3(3.15f, .065f, .8f);
            var rotation = anchor != null ? anchor.transform.rotation : Quaternion.identity;
            AddHideBox(position, rotation);
        }

        private void AddHideBox(Vector3 position, Quaternion rotation)
        {
            var box = Instantiate(art.hideBoxModel, position, rotation, transform).transform;
            box.localScale = Vector3.one * .68f;
            var state = new HideBox { Root = box, Lid = box.Find("Lid") };
            boxes.Add(state);
            SetOccupant(state, EmptyBox);
        }

        private bool IsHidden(ulong id) => boxes.Exists(box => box.Occupant == id);

        private bool TryUseHideBox(RaidParticipant player)
        {
            if (IsHidden(player.Id))
            {
                ReleaseHideBox(player.Id);
                PublishState();
                return true;
            }
            float reach = player.Human ? 1.35f : .7f;
            foreach (var box in boxes.OrderBy(b => (b.Root.position - player.Root.transform.position).sqrMagnitude))
            {
                Vector3 target = box.Root.position + Vector3.up * .3f;
                if ((target - player.Root.transform.position).sqrMagnitude > reach * reach) break;
                if (!HasLineOfSight(player, target)) continue;
                if (player.Human) SetOccupant(box, EmptyBox);
                else if (box.Occupant == EmptyBox)
                {
                    player.Input = Vector2.zero;
                    SetOccupant(box, player.Id);
                }
                PublishState();
                return true;
            }
            return false;
        }

        private void ReleaseHideBox(ulong id)
        {
            var box = boxes.Find(b => b.Occupant == id);
            if (box != null) SetOccupant(box, EmptyBox);
        }

        private void SetOccupant(HideBox box, ulong occupant)
        {
            if (box.Occupant != occupant && pawns.TryGetValue(box.Occupant, out var previous))
                SetVisibleOutsideBox(previous, true);
            box.Occupant = occupant;
            if (pawns.TryGetValue(occupant, out var current)) SetVisibleOutsideBox(current, false);
            if (box.Lid != null) box.Lid.localRotation = Quaternion.Euler(occupant == EmptyBox ? -106 : 0, 0, 0);
        }

        private static void SetVisibleOutsideBox(RaidParticipant p, bool visible)
        {
            foreach (var renderer in p.Root.GetComponentsInChildren<Renderer>(true))
                renderer.forceRenderingOff = !visible;
            if (p.Motor != null && p.Fate == RaidFate.Playing) p.Motor.enabled = visible;
        }

        private void WriteHideBoxes(FastBufferWriter data)
        {
            data.WriteValueSafe((byte)boxes.Count);
            foreach (var box in boxes)
            {
                data.WriteValueSafe(box.Root.position);
                data.WriteValueSafe(box.Occupant);
            }
        }

        private void ReadHideBoxes(FastBufferReader data)
        {
            data.ReadValueSafe(out byte count);
            for (int i = 0; i < count; i++)
            {
                data.ReadValueSafe(out Vector3 point);
                data.ReadValueSafe(out ulong occupant);
                if (i >= boxes.Count) AddHideBox(point, Quaternion.identity);
                SetOccupant(boxes[i], occupant);
            }
        }
    }
}
