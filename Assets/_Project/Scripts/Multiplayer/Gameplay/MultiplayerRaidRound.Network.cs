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
            RefreshHostInventory();
            foreach (var id in net.ConnectedClientsIds)
                if (id != NetworkManager.ServerClientId) SendState(id);
        }

        private void SendState(ulong id)
        {
            using var data = new FastBufferWriter(4096, Allocator.Temp);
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
                for (int i = 0; i < loot.Length; i++)
                {
                    data.WriteValueSafe(loot[i].transform.position);
                    if (drops == null) continue;
                    data.WriteValueSafe(drops[i].Type);
                    data.WriteValueSafe(drops[i].Rotation);
                }
            }
            data.WriteValueSafe((byte)pawns.Count);
            foreach (var p in pawns.Values)
            {
                data.WriteValueSafe(p.Id);
                data.WriteValueSafe(p.Nickname);
                data.WriteValueSafe(p.Skin);
                data.WriteValueSafe((byte)p.Fate);
                data.WriteValueSafe((byte)p.Lives);
                data.WriteValueSafe(id == p.Id ? p.Carried : 0);
                data.WriteValueSafe(id == p.Id ? p.PouchValue : 0);
                data.WriteValueSafe(p.Banked);
                data.WriteValueSafe(p.Root.transform.position);
            }
            WriteInventory(id, data);
            WriteHideBoxes(data);
            Messages.SendNamedMessage(State, id, data, NetworkDelivery.ReliableFragmentedSequenced);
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
                var plan = source == null ? null : new RoundDrop[slots];
                for (int i = 0; i < slots; i++)
                {
                    data.ReadValueSafe(out Vector3 position);
                    if (plan == null)
                    {
                        if (loot != null && i < loot.Length) loot[i].transform.position = position;
                        continue;
                    }
                    plan[i].Position = position;
                    data.ReadValueSafe(out plan[i].Type);
                    data.ReadValueSafe(out plan[i].Rotation);
                }
                if (plan != null) SetDrops(plan);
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
                if ((RaidFate)fate == RaidFate.Expelled) p.Expel(pos, layout.frontDoor, Now);
                else p.SetFate((RaidFate)fate);
            }
            ReadInventory(data);
            ReadHideBoxes(data);
            if (loot != null)
                for (int i = 0; i < loot.Length; i++) loot[i].SetActive((taken & (1u << i)) == 0);
            if (outcome == Outcome.Loading && pawns.ContainsKey(net.LocalClientId))
            {
                using var ack = new FastBufferWriter(4, Allocator.Temp);
                ack.WriteValueSafe(epoch);
                Messages.SendNamedMessage(Applied, NetworkManager.ServerClientId, ack);
            }
        }

        private void SendPoses()
        {
            using var data = new FastBufferWriter(180, Allocator.Temp);
            data.WriteValueSafe(epoch);
            data.WriteValueSafe((byte)pawns.Count);
            foreach (var p in pawns.Values)
            {
                data.WriteValueSafe(p.Id);
                data.WriteValueSafe(p.Root.transform.position);
                data.WriteValueSafe(p.Human ? p.Yaw : p.Root.transform.eulerAngles.y);
                data.WriteValueSafe(p.AirPhase);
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
                data.ReadValueSafe(out float yaw);
                data.ReadValueSafe(out byte airPhase);
                if (!pawns.TryGetValue(id, out var p)) continue;
                p.AirPhase = airPhase;
                p.Animate((position - p.Target).sqrMagnitude > .0001f);
                p.Target = position;
                p.TargetYaw = yaw;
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
                t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0, p.TargetYaw, 0), alpha);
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

        private void ReceiveGrab(ulong sender, FastBufferReader data)
        {
            if (net.IsServer || sender != NetworkManager.ServerClientId) return;
            data.ReadValueSafe(out uint generation);
            data.ReadValueSafe(out ulong id);
            if (generation == epoch && pawns.TryGetValue(id, out var p)) p.ShowGrab();
        }
    }
}
