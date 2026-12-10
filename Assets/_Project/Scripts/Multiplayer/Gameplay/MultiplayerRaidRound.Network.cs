using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NutNut.Multiplayer
{
    public sealed partial class MultiplayerRaidRound
    {
        private void Broadcast(string name, FastBufferWriter data, NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
        {
            foreach (var id in net.ConnectedClientsIds)
                if (id != NetworkManager.ServerClientId) Messages.SendNamedMessage(name, id, data, delivery);
        }

        private void PublishState()
        {
            foreach (var id in net.ConnectedClientsIds)
                if (id != NetworkManager.ServerClientId) SendState(id);
        }

        private void SendState(ulong id)
        {
            using var data = new FastBufferWriter(1024, Allocator.Temp);
            data.WriteValueSafe(epoch);
            data.WriteValueSafe((byte)outcome);
            data.WriteValueSafe(startAt);
            data.WriteValueSafe(teamTotal);
            data.WriteValueSafe(taken);
            data.WriteValueSafe(windowPassage != null && windowPassage.IsOpen);
            bool includeLayout = loot != null && sentLayout.Add(id);
            data.WriteValueSafe(includeLayout);
            if (includeLayout)
            {
                data.WriteValueSafe((byte)loot.Length);
                foreach (var item in loot) data.WriteValueSafe(item.transform.position);
            }
            data.WriteValueSafe((byte)pawns.Count);
            foreach (var p in pawns.Values)
            {
                data.WriteValueSafe(p.Id);
                data.WriteValueSafe(p.Nickname);
                data.WriteValueSafe(p.Skin);
                data.WriteValueSafe((byte)p.Fate);
                data.WriteValueSafe((byte)p.Lives);
                data.WriteValueSafe(p.KnockedBack);
                data.WriteValueSafe(id == p.Id ? p.Carried : 0);
                data.WriteValueSafe(id == p.Id ? p.PouchValue : 0);
                data.WriteValueSafe(p.Banked);
                data.WriteValueSafe(p.Root.transform.position);
                if (p.Human)
                {
                    data.WriteValueSafe((byte)p.Equipment);
                    data.WriteValueSafe(p.HasSnare);
                    data.WriteValueSafe(p.HasStickyTrap);
                }
            }
            WriteHideBoxes(data);
            WriteTrap(data, snare);
            WriteTrap(data, stickyTrap);
            Messages.SendNamedMessage(State, id, data);
        }

        private void ReceiveState(ulong sender, FastBufferReader data)
        {
            if (net.IsServer || sender != NetworkManager.ServerClientId) return;
            data.ReadValueSafe(out epoch);
            data.ReadValueSafe(out byte result);
            data.ReadValueSafe(out startAt);
            data.ReadValueSafe(out teamTotal);
            data.ReadValueSafe(out taken);
            data.ReadValueSafe(out bool open);
            windowPassage?.SetOpen(open);
            data.ReadValueSafe(out bool hasLayout);
            if (hasLayout)
            {
                data.ReadValueSafe(out byte slots);
                for (int i = 0; i < slots; i++)
                {
                    data.ReadValueSafe(out Vector3 position);
                    if (loot != null && i < loot.Length) loot[i].transform.position = position;
                }
            }
            data.ReadValueSafe(out byte count);
            outcome = (Outcome)result;
            for (int i = 0; i < count; i++)
            {
                data.ReadValueSafe(out ulong id);
                data.ReadValueSafe(out string nickname);
                data.ReadValueSafe(out byte skin);
                data.ReadValueSafe(out byte fate);
                data.ReadValueSafe(out byte lives);
                data.ReadValueSafe(out bool knockedBack);
                data.ReadValueSafe(out int carried);
                data.ReadValueSafe(out int pouch);
                data.ReadValueSafe(out int banked);
                data.ReadValueSafe(out Vector3 pos);
                if (!pawns.TryGetValue(id, out var p))
                {
                    p = new RaidParticipant(id, skin, pos, transform, false, art, nickname);
                    pawns.Add(id, p);
                }
                p.Lives = lives;
                p.Carried = carried;
                p.PouchValue = pouch;
                p.Banked = banked;
                if (p.KnockedBack != knockedBack)
                {
                    p.SetKnockedBack(knockedBack);
                    p.Target = pos;
                }
                if ((RaidFate)fate == RaidFate.Expelled) p.Expel(pos, layout.frontDoor, Now);
                else p.SetFate((RaidFate)fate);
                if (p.Human)
                {
                    data.ReadValueSafe(out byte equipment);
                    data.ReadValueSafe(out bool hasSnare);
                    data.ReadValueSafe(out bool hasStickyTrap);
                    p.SetEquipment((RaidEquipment)equipment, hasSnare, hasStickyTrap);
                }
            }
            ReadHideBoxes(data);
            ReadTrap(data, ref snare, RaidEquipment.Snare);
            ReadTrap(data, ref stickyTrap, RaidEquipment.StickyTrap);
            if (loot != null)
                for (int i = 0; i < loot.Length; i++) loot[i].SetActive((taken & (1u << i)) == 0);
            if (outcome == Outcome.Loading && pawns.ContainsKey(net.LocalClientId))
            {
                using var ack = new FastBufferWriter(4, Allocator.Temp);
                ack.WriteValueSafe(epoch);
                Messages.SendNamedMessage(Applied, NetworkManager.ServerClientId, ack);
            }
        }

        private static void WriteTrap(FastBufferWriter data, RaidTrap trap)
        {
            data.WriteValueSafe(trap != null);
            if (trap == null) return;
            data.WriteValueSafe(trap.Position);
            data.WriteValueSafe(trap.ExpiresAt);
        }

        private void ReadTrap(FastBufferReader data, ref RaidTrap trap, RaidEquipment equipment)
        {
            data.ReadValueSafe(out bool active);
            if (!active)
            {
                SetTrap(ref trap, equipment, null, 0);
                return;
            }
            data.ReadValueSafe(out Vector3 position);
            data.ReadValueSafe(out double expiresAt);
            SetTrap(ref trap, equipment, expiresAt > 0 && Now >= expiresAt ? null : position, expiresAt);
        }

        private void SendPoses()
        {
            using var data = new FastBufferWriter(164, Allocator.Temp);
            data.WriteValueSafe(epoch);
            data.WriteValueSafe((byte)pawns.Count);
            foreach (var p in pawns.Values)
            {
                data.WriteValueSafe(p.Id);
                data.WriteValueSafe(p.Root.transform.position);
                data.WriteValueSafe(p.Root.transform.rotation);
            }
            Broadcast(Poses, data, NetworkDelivery.UnreliableSequenced);
        }

        private void ReceivePoses(ulong sender, FastBufferReader data)
        {
            if (net.IsServer || sender != NetworkManager.ServerClientId) return;
            data.ReadValueSafe(out uint generation);
            if (epoch != generation || outcome != Outcome.Playing) return;
            data.ReadValueSafe(out byte count);
            for (int i = 0; i < count; i++)
            {
                data.ReadValueSafe(out ulong id);
                data.ReadValueSafe(out Vector3 position);
                data.ReadValueSafe(out Quaternion rotation);
                if (!pawns.TryGetValue(id, out var p)) continue;
                p.Animate((position - p.Target).sqrMagnitude > .0001f);
                p.Target = position;
                p.TargetRotation = rotation;
            }
        }

        private void SmoothReplicas()
        {
            float alpha = 1f - Mathf.Exp(-22 * Time.unscaledDeltaTime);
            foreach (var p in pawns.Values)
            {
                if (p.Fate != RaidFate.Playing) continue;
                var t = p.Root.transform;
                t.position = Vector3.Lerp(t.position, p.Target, alpha);
                t.rotation = Quaternion.Slerp(t.rotation, p.TargetRotation, alpha);
            }
        }

        private void ReceiveDoor(ulong sender, FastBufferReader data)
        {
            if (net.IsServer || sender != NetworkManager.ServerClientId) return;
            data.ReadValueSafe(out uint generation);
            if (generation != epoch) return;
            data.ReadValueSafe(out string door);
            MultiplayerRoomServices.ReplayOpenDoor?.Invoke(door);
        }

        private void ReceiveSwing(ulong sender, FastBufferReader data)
        {
            if (net.IsServer || sender != NetworkManager.ServerClientId) return;
            data.ReadValueSafe(out uint generation);
            data.ReadValueSafe(out ulong id);
            if (generation == epoch && pawns.TryGetValue(id, out var p)) p.ShowSwing();
        }
    }
}
