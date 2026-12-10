using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NutNut.Multiplayer
{
    public sealed partial class MultiplayerRaidRound
    {
        private const byte SelectFirst = 8, UseQuick = 13, BindFirst = 16, BindLast = BindFirst + 31;
        private const string ToolEvent = "NutNut.Raid.Tool";
        private bool inventoryOpen;
        private long? heldPlacement;
        private bool rotatePlacement;
        private const string BagMove = "NutNut.Raid.BagMove";

        private void MovePlacement(int cell)
        {
            if (!heldPlacement.HasValue) return;
            using var packet = new FastBufferWriter(20, Allocator.Temp);
            packet.WriteValueSafe(epoch);
            packet.WriteValueSafe(heldPlacement.Value);
            packet.WriteValueSafe((byte)cell);
            packet.WriteValueSafe(rotatePlacement);
            if (net.IsServer) TryMovePlacement(net.LocalClientId, epoch, heldPlacement.Value, cell, rotatePlacement);
            else Messages.SendNamedMessage(BagMove, NetworkManager.ServerClientId, packet);
            heldPlacement = null;
        }

        private void ReceiveMove(ulong sender, FastBufferReader packet)
        {
            if (!net.IsServer || !packet.TryBeginRead(14)) return;
            packet.ReadValueSafe(out uint generation);
            packet.ReadValueSafe(out long id);
            packet.ReadValueSafe(out byte cell);
            packet.ReadValueSafe(out bool rotated);
            TryMovePlacement(sender, generation, id, cell, rotated);
        }

        private void TryMovePlacement(ulong sender, uint generation, long id, int cell, bool rotated)
        {
            if (CanPlay(sender, generation, out var p) && p.IsSquirrelInside && p.Bag != null &&
                p.Bag.Move(id, cell, rotated))
            {
                p.PouchValue = p.Bag.PouchValue;
                PublishState();
            }
        }
        private struct BagCell : INetworkSerializeByMemcpy
        {
            public byte Item, X, Y, Width, Height, Count;
            public bool Pocket, Rotated;
            public long Id;
        }
        private BagCell[] bagCells = Array.Empty<BagCell>();
        private readonly byte[] quickItems = new byte[5];
        private byte selectedSlot;

        private int DropIndex(ScriptableObject asset)
        {
            if (asset == null || drops == null) return -1;
            return Array.FindIndex(drops, d => source.Item(d.Type) == asset);
        }

        private void InventoryAction(RaidParticipant p, byte action)
        {
            if (!p.IsSquirrelInside || p.Bag == null || drops == null) return;
            if (action >= SelectFirst && action < SelectFirst + 5) p.Slot = (byte)(action - SelectFirst);
            else if (action >= BindFirst && action - BindFirst < drops.Length)
                p.Bag.Assign(source.Item(drops[action - BindFirst].Type), p.Slot);
            else if (action == UseQuick)
            {
                int index = DropIndex(p.Bag.QuickItem(p.Slot));
                if (index < 0 || Now < p.NextUse) return;
                var type = drops[index].Type;
                var tool = source.Tool(type);
                if (tool == RaidTool.None) return;
                Vector3 feet = p.Root.transform.position;
                Vector3 forward = Quaternion.Euler(0, p.Yaw, 0) * Vector3.forward;
                Vector3 direction = Quaternion.Euler(p.AimPitch, p.Yaw, 0) * Vector3.forward;
                Vector3 start = feet + Vector3.up * .25f;
                Vector3 point = start + forward * .22f;
                if (tool == RaidTool.HideBox || tool == RaidTool.Jack || tool == RaidTool.Timer)
                {
                    Vector3 probe = feet + forward * .65f + Vector3.up * .55f;
                    if (Physics.Linecast(start, probe, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                        !Physics.Raycast(probe, Vector3.down, out var floor, 1.3f, Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore) || floor.normal.y < .75f) return;
                    point = floor.point + Vector3.up * .02f;
                }
                if (!p.Bag.Consume(source.Item(type))) return;
                if (tool == RaidTool.Acorn && Physics.Raycast(start + direction * .15f, direction, out var hit, 10f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    var human = pawns.Values.FirstOrDefault(actor => actor.Human && actor.Motor == hit.collider);
                    if (human != null) human.StunnedUntil = Math.Max(human.StunnedUntil, Now + 1.5);
                }
                if (tool == RaidTool.Jack)
                    foreach (var actor in pawns.Values)
                        if (actor.Human && (actor.Root.transform.position - point).sqrMagnitude <= 9f)
                            actor.StunnedUntil = Math.Max(actor.StunnedUntil, Now + 3);
                PlayTool(p, type, point, direction);
                using var packet = new FastBufferWriter(64, Allocator.Temp);
                packet.WriteValueSafe(epoch);
                packet.WriteValueSafe(p.Id);
                packet.WriteValueSafe(type);
                packet.WriteValueSafe(point);
                packet.WriteValueSafe(direction);
                Broadcast(ToolEvent, packet);
                p.NextUse = Now + .45;
                p.Carried = p.Bag.Value;
                p.PouchValue = p.Bag.PouchValue;
            }
            else return;
            PublishState();
        }

        private void PlayTool(RaidParticipant pawn, ushort type, Vector3 point, Vector3 direction)
        {
            if (source.Tool(type) == RaidTool.HideBox) { if (net.IsServer) AddHideBox(point, Quaternion.identity); }
            else source.PresentTool(type, pawn.Root.transform, point, direction);
        }

        private void ReceiveTool(ulong sender, FastBufferReader data)
        {
            if (net.IsServer || sender != NetworkManager.ServerClientId) return;
            data.ReadValueSafe(out uint generation);
            data.ReadValueSafe(out ulong user);
            data.ReadValueSafe(out ushort type);
            data.ReadValueSafe(out Vector3 point);
            data.ReadValueSafe(out Vector3 direction);
            if (generation == epoch && pawns.TryGetValue(user, out var p)) PlayTool(p, type, point, direction);
        }

        private byte QuickIndex(RaidParticipant p, int slot) => (byte)(DropIndex(p.Bag?.QuickItem(slot)) + 1);

        private BagCell[] Cells(RaidParticipant p) =>
            p.Bag?.Entries().Select(entry => new BagCell {
                Item = (byte)(DropIndex(entry.Item) + 1), X = entry.X, Y = entry.Y,
                Width = entry.Width, Height = entry.Height, Count = entry.Count, Pocket = entry.Pocket,
                Id = entry.Id, Rotated = entry.Rotated
            }).ToArray() ?? Array.Empty<BagCell>();

        private void RefreshHostInventory()
        {
            if (!pawns.TryGetValue(net.LocalClientId, out var p) || drops == null) return;
            selectedSlot = p.Slot;
            for (int i = 0; i < quickItems.Length; i++) quickItems[i] = QuickIndex(p, i);
            bagCells = Cells(p);
        }

        private void WriteInventory(ulong id, FastBufferWriter data)
        {
            bool present = pawns.TryGetValue(id, out var p) && p.Bag != null && drops != null;
            data.WriteValueSafe(present);
            if (!present) return;
            data.WriteValueSafe(p.Slot);
            for (int i = 0; i < quickItems.Length; i++) data.WriteValueSafe(QuickIndex(p, i));
            var cells = Cells(p);
            data.WriteValueSafe((byte)cells.Length);
            foreach (var cell in cells) data.WriteValueSafe(cell);
        }

        private void ReadInventory(FastBufferReader data)
        {
            data.ReadValueSafe(out bool present);
            if (!present) return;
            data.ReadValueSafe(out selectedSlot);
            for (int i = 0; i < quickItems.Length; i++) data.ReadValueSafe(out quickItems[i]);
            data.ReadValueSafe(out byte count);
            bagCells = new BagCell[count];
            for (int i = 0; i < count; i++) data.ReadValueSafe(out bagCells[i]);
        }

        private void DrawInventory(RaidParticipant local)
        {
            if (drops == null) return;
            float cell = Mathf.Min(66f, Screen.width / 10f);
            float left = (Screen.width - cell * 5) / 2;
            for (int i = 0; i < 5; i++)
            {
                var rect = new Rect(left + i * cell, Screen.height - cell - 12, cell - 2, cell);
                if (DrawItem(rect, quickItems[i], (i + 1).ToString(), selectedSlot == i))
                {
                    SendAction((RaidAction)(SelectFirst + i));
                    var entry = Array.Find(bagCells, e => e.Id == heldPlacement);
                    if (heldPlacement.HasValue && entry.Item != 0)
                        SendAction((RaidAction)(BindFirst + entry.Item - 1));
                    heldPlacement = null;
                }
            }
            if (!inventoryOpen) return;
            var panel = new Rect((Screen.width - 8 * cell) / 2 - 10, (Screen.height - 3 * cell) / 2 - 42,
                8 * cell + 20, 3 * cell + 86);
            GUI.Box(panel, "가방   ·   아이템 선택 후 칸 또는 퀵슬롯 클릭   ·   R 회전");
            float x = panel.x + 10, y = panel.y + 33;
            for (int i = 0; i < 24; i++)
            {
                var tile = new Rect(x + (i % 8) * cell, y + (i / 8) * cell, cell, cell);
                bool occupied = Array.Exists(bagCells, e => !e.Pocket && i % 8 >= e.X && i % 8 < e.X + e.Width &&
                    i / 8 >= e.Y && i / 8 < e.Y + e.Height);
                if (!occupied && GUI.Button(tile, "")) MovePlacement(i);
            }
            var pocket = new Rect(x, y + cell * 3 + 4, panel.width - 20, 32);
            if (!Array.Exists(bagCells, e => e.Pocket) && GUI.Button(pocket, "볼주머니")) MovePlacement(24);
            foreach (var entry in bagCells)
            {
                if (entry.Item == 0) continue;
                var rect = entry.Pocket ? pocket : new Rect(x + cell * entry.X, y + cell * entry.Y,
                    cell * entry.Width, cell * entry.Height);
                if (DrawItem(rect, entry.Item, (entry.Pocket ? "볼 " : "") + "×" + entry.Count, heldPlacement == entry.Id))
                {
                    if (heldPlacement.HasValue)
                        MovePlacement(entry.Pocket ? 24 : entry.Y * 8 + entry.X);
                    else
                    {
                        heldPlacement = entry.Id;
                        rotatePlacement = entry.Rotated;
                    }
                }
            }
        }

        private bool DrawItem(Rect rect, byte item, string hint, bool selected)
        {
            var previous = GUI.backgroundColor;
            if (selected) GUI.backgroundColor = new Color(1f, .79f, .42f);
            bool click = GUI.Button(rect, "");
            GUI.backgroundColor = previous;
            if (item > 0 && item <= drops.Length)
            {
                var type = drops[item - 1].Type;
                var sprite = source.Icon(type);
                if (sprite != null)
                {
                    var uv = sprite.rect;
                    var tex = sprite.texture;
                    GUI.DrawTextureWithTexCoords(new Rect(rect.center.x - 16, rect.y + 4, 32, 32), tex,
                        new Rect(uv.x / tex.width, uv.y / tex.height, uv.width / tex.width, uv.height / tex.height));
                }
                GUI.Label(new Rect(rect.x + 3, rect.yMax - 25, rect.width - 4, 24), source.Label(type));
            }
            GUI.Label(new Rect(rect.x + 3, rect.y + 1, 32, 22), hint);
            return click;
        }
    }
}
