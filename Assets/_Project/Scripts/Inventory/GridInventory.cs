using System;
using System.Collections.Generic;
using UnityEngine;

// A placement captures its footprint when added, so later ItemData edits cannot
// silently change occupied cells. The collection and its entries are read-only.
public readonly struct InventoryPlacement
{
    public ItemData Item { get; }
    public Vector2Int Position { get; }
    public Vector2Int Size { get; }

    internal InventoryPlacement(ItemData item, Vector2Int position, Vector2Int size)
    {
        Item = item;
        Position = position;
        Size = size;
    }
}

public sealed class GridInventory : IInventory
{
    private readonly List<ItemData> items = new List<ItemData>();
    private readonly List<InventoryPlacement> placements = new List<InventoryPlacement>();
    private readonly IReadOnlyList<ItemData> itemView;
    private ItemData pouch;

    public int BagWidth { get; }
    public int BagHeight { get; }
    public IReadOnlyList<InventoryPlacement> Placements { get; }
    public int Acorns { get; private set; }
    public event Action OnInventoryChanged;

    public GridInventory(int bagWidth, int bagHeight)
    {
        BagWidth = Math.Max(1, bagWidth);
        BagHeight = Math.Max(1, bagHeight);
        itemView = items.AsReadOnly();
        Placements = placements.AsReadOnly();
    }

    public bool CanAdd(ItemData item) => TryFindPosition(item, out _);

    public bool TryAdd(ItemData item)
    {
        if (!TryFindPosition(item, out Vector2Int position))
            return false;

        placements.Add(new InventoryPlacement(item, position, item.iconSize));
        items.Add(item);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool Remove(ItemData item)
    {
        if (item == null)
            return false;

        for (int i = 0; i < items.Count; i++)
        {
            if (!ReferenceEquals(items[i], item))
                continue;

            items.RemoveAt(i);
            placements.RemoveAt(i);
            OnInventoryChanged?.Invoke();
            return true;
        }
        return false;
    }

    public IReadOnlyList<ItemData> GetItems() => itemView;

    public bool TrySetPouch(ItemData item)
    {
        if (item == null || !ReferenceEquals(pouch, null))
            return false;

        pouch = item;
        OnInventoryChanged?.Invoke();
        return true;
    }

    public ItemData GetPouch() => pouch;

    public void ClearPouch()
    {
        if (ReferenceEquals(pouch, null))
            return;

        pouch = null;
        OnInventoryChanged?.Invoke();
    }

    public void AddAcorns(int amount)
    {
        if (amount <= 0)
            return;

        // Saturate instead of overflowing into a negative balance.
        int next = (int)Math.Min(int.MaxValue, (long)Acorns + amount);
        if (next == Acorns)
            return;

        Acorns = next;
        OnInventoryChanged?.Invoke();
    }

    public bool SpendAcorns(int amount)
    {
        if (amount < 0 || amount > Acorns)
            return false;
        if (amount == 0)
            return true;

        Acorns -= amount;
        OnInventoryChanged?.Invoke();
        return true;
    }

    private bool TryFindPosition(ItemData item, out Vector2Int position)
    {
        position = default;
        if (item == null)
            return false;

        Vector2Int size = item.iconSize;
        if (size.x < 1 || size.y < 1 || size.x > BagWidth || size.y > BagHeight)
            return false;

        for (int y = 0; y <= BagHeight - size.y; y++)
        {
            for (int x = 0; x <= BagWidth - size.x; x++)
            {
                if (!Fits(x, y, size))
                    continue;

                position = new Vector2Int(x, y);
                return true;
            }
        }
        return false;
    }

    private bool Fits(int x, int y, Vector2Int size)
    {
        foreach (InventoryPlacement placed in placements)
        {
            if (x < placed.Position.x + placed.Size.x && x + size.x > placed.Position.x &&
                y < placed.Position.y + placed.Size.y && y + size.y > placed.Position.y)
                return false;
        }
        return true;
    }
}
