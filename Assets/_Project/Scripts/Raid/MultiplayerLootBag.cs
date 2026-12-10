using System;
using System.Linq;
using NutNut.Multiplayer;
using UnityEngine;

// Each participant owns a separate raid inventory on the host.
internal sealed class MultiplayerLootBag : IRoundBag
{
    private readonly GridInventory inventory = new GridInventory(8, 3);

    public int PouchValue => inventory.PouchPlacement is InventoryPlacement pocket
        ? pocket.Item.baseValue * pocket.Count : 0;

    public float Load => CarriedWeightEffects.LoadFor(inventory);

    public int Value
    {
        get
        {
            int value = PouchValue;
            foreach (var entry in inventory.Placements)
                value += entry.Item.baseValue * entry.Count;
            return value;
        }
    }

    private readonly ItemData[] quick = new ItemData[5];

    public bool TryPickup(ScriptableObject asset)
    {
        if (!(asset is ItemData item) || !inventory.TryAdd(item)) return false;
        if (item is RaidUtilityItemData || RaidAcornSling.IsAcorn(item) || item.id == "jack_in_the_box")
        {
            int free = Array.IndexOf(quick, null);
            if (free >= 0 && Array.IndexOf(quick, item) < 0) quick[free] = item;
        }
        return true;
    }

    public RoundBagEntry[] Entries()
    {
        var result = inventory.Placements.Select(p => Entry(p, false)).ToList();
        if (inventory.PouchPlacement is InventoryPlacement pocket) result.Add(Entry(pocket, true));
        return result.ToArray();
    }

    private static RoundBagEntry Entry(InventoryPlacement p, bool pocket) => new RoundBagEntry {
        Item = p.Item, Count = (byte)p.Count, X = (byte)p.Position.x, Y = (byte)p.Position.y,
        Width = (byte)p.Size.x, Height = (byte)p.Size.y, Pocket = pocket, Rotated = p.IsRotated, Id = p.Id
    };

    public ScriptableObject QuickItem(int slot) => quick[slot];

    public void Assign(ScriptableObject asset, int slot)
    {
        if (!(asset is ItemData item) || !Entries().Any(e => e.Item == asset)) return;
        int previous = Array.IndexOf(quick, item);
        if (previous >= 0) quick[previous] = quick[slot];
        quick[slot] = item;
    }

    public bool Consume(ScriptableObject asset)
    {
        if (!(asset is ItemData item)) return false;
        if (!inventory.Remove(item))
        {
            if (inventory.GetPouch() != item) return false;
            inventory.ClearPouch();
        }
        if (!Entries().Any(e => e.Item == asset))
            for (int i = 0; i < quick.Length; i++) if (quick[i] == item) quick[i] = null;
        return true;
    }

    public bool Move(long id, int cell, bool rotate)
    {
        if (!inventory.TryGetPlacement(id, out var entry)) return false;
        if (cell == 24) return inventory.TryMoveToPouch(id);
        if (cell < 0 || cell >= 24) return false;
        var target = new Vector2Int(cell % 8, cell / 8);
        return inventory.PouchPlacement?.Id == id ? inventory.TryMoveFromPouch(target, rotate)
            : inventory.TryMove(entry.Id, target, rotate);
    }

    public bool TogglePouch()
    {
        if (!inventory.PouchPlacement.HasValue)
        {
            var items = inventory.Placements;
            return items.Count > 0 && inventory.TryMoveToPouch(items[items.Count - 1].Id);
        }
        for (int y = 0; y < inventory.BagHeight; y++)
        for (int x = 0; x < inventory.BagWidth; x++)
        {
            var position = new Vector2Int(x, y);
            if (inventory.TryMoveFromPouch(position, false) || inventory.TryMoveFromPouch(position, true))
                return true;
        }
        return false;
    }
}
