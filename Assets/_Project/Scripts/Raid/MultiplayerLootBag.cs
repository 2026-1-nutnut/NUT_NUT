using NutNut.Multiplayer;
using UnityEngine;

// This container accepts only server-spawned scoring items; it never touches the town inventory.
internal sealed class MultiplayerLootBag : IRoundBag
{
    private readonly GridInventory inventory = new GridInventory(8, 3);

    public int PouchValue => inventory.PouchPlacement is InventoryPlacement pocket
        ? pocket.Item.baseValue * pocket.Count : 0;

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

    public bool TryPickup(ScriptableObject asset) =>
        asset is ItemData item && item.baseValue > 0 && inventory.TryAdd(item);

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
