using System;
using System.Collections.Generic;
using UnityEngine;

// A placement captures its footprint when added, so later ItemData edits cannot
// silently change occupied cells. The collection and its entries are read-only.
public readonly struct InventoryPlacement
{
    public long Id { get; }
    public ItemData Item { get; }
    public Vector2Int Position { get; }
    public Vector2Int Size { get; }
    public bool IsRotated { get; }

    internal InventoryPlacement(long id, ItemData item, Vector2Int position, Vector2Int size, bool isRotated = false)
    {
        Id = id;
        Item = item;
        Position = position;
        Size = size;
        IsRotated = isRotated;
    }
}

public sealed class GridInventory : IInventory
{
    private readonly List<ItemData> items = new List<ItemData>();
    private readonly List<InventoryPlacement> placements = new List<InventoryPlacement>();
    private readonly IReadOnlyList<ItemData> itemView;
    private ItemData pouch;
    private InventoryPlacement? pouchPlacement;
    private long nextPlacementId = 1;

    public int BagWidth { get; private set; }
    public int BagHeight { get; private set; }
    public IReadOnlyList<InventoryPlacement> Placements { get; }
    public int Acorns { get; private set; }
    public InventoryPlacement? PouchPlacement => pouchPlacement;
    public event Action OnInventoryChanged;

    public GridInventory(int bagWidth, int bagHeight)
    {
        BagWidth = Math.Max(1, bagWidth);
        BagHeight = Math.Max(1, bagHeight);
        itemView = items.AsReadOnly();
        Placements = placements.AsReadOnly();
    }

    public bool CanResizeBag(int width, int height)
    {
        if (width < 1 || height < 1) return false;
        foreach (InventoryPlacement placement in placements)
        {
            if (placement.Position.x > width - placement.Size.x ||
                placement.Position.y > height - placement.Size.y)
                return false;
        }
        return true;
    }

    public bool TryResizeBag(int width, int height)
    {
        if (!CanResizeBag(width, height)) return false;
        BagWidth = width;
        BagHeight = height;
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool CanAdd(ItemData item) => TryFindPosition(item, out _);

    public bool TryAdd(ItemData item)
    {
        if (!TryFindPosition(item, out Vector2Int position))
            return false;

        placements.Add(new InventoryPlacement(nextPlacementId++, item, position, item.iconSize));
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

    // Placement IDs distinguish separate copies of the same ItemData. Moving
    // never removes/re-adds an item or mutates its shared definition.
    public bool CanMove(long placementId, Vector2Int position, bool rotated)
    {
        int index = placements.FindIndex(p => p.Id == placementId);
        if (index < 0) return false;
        InventoryPlacement placement = placements[index];
        Vector2Int size = rotated == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        return position.x >= 0 && position.y >= 0 &&
            position.x <= BagWidth - size.x && position.y <= BagHeight - size.y &&
            Fits(position.x, position.y, size, index);
    }

    public bool TryMove(long placementId, Vector2Int position, bool rotated)
    {
        if (!CanMove(placementId, position, rotated)) return false;
        int index = placements.FindIndex(p => p.Id == placementId);
        InventoryPlacement placement = placements[index];
        if (placement.Position == position && placement.IsRotated == rotated) return true;
        Vector2Int size = rotated == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        placements[index] = new InventoryPlacement(placement.Id, placement.Item, position, size, rotated);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool TrySetPouch(ItemData item)
    {
        if (item == null || !ReferenceEquals(pouch, null))
            return false;

        pouch = item;
        pouchPlacement = new InventoryPlacement(nextPlacementId++, item, Vector2Int.zero, item.iconSize);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public ItemData GetPouch() => pouch;

    public void ClearPouch()
    {
        if (ReferenceEquals(pouch, null))
            return;

        pouch = null;
        pouchPlacement = null;
        OnInventoryChanged?.Invoke();
    }

    public bool CanMoveToPouch(long placementId) => ReferenceEquals(pouch, null) && placements.Exists(p => p.Id == placementId);

    public bool TryMoveToPouch(long placementId, bool? rotated = null)
    {
        if (!CanMoveToPouch(placementId)) return false;
        int index = placements.FindIndex(p => p.Id == placementId);
        InventoryPlacement placement = placements[index];
        bool orientation = rotated ?? placement.IsRotated;
        Vector2Int size = orientation == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        pouch = placement.Item;
        pouchPlacement = new InventoryPlacement(placement.Id, placement.Item, Vector2Int.zero, size, orientation);
        placements.RemoveAt(index);
        items.RemoveAt(index);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool CanMoveFromPouch(Vector2Int position, bool rotated)
    {
        if (!pouchPlacement.HasValue) return false;
        InventoryPlacement placement = pouchPlacement.Value;
        Vector2Int size = rotated == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        return size.x > 0 && size.y > 0 && position.x >= 0 && position.y >= 0 &&
            position.x <= BagWidth - size.x && position.y <= BagHeight - size.y && Fits(position.x, position.y, size);
    }

    public bool TryMoveFromPouch(Vector2Int position, bool rotated)
    {
        if (!CanMoveFromPouch(position, rotated)) return false;
        InventoryPlacement placement = pouchPlacement.Value;
        Vector2Int size = rotated == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        placements.Add(new InventoryPlacement(placement.Id, placement.Item, position, size, rotated));
        items.Add(placement.Item);
        pouch = null;
        pouchPlacement = null;
        OnInventoryChanged?.Invoke();
        return true;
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

    private bool Fits(int x, int y, Vector2Int size, int ignoredIndex = -1)
    {
        for (int i = 0; i < placements.Count; i++)
        {
            if (i == ignoredIndex) continue;
            InventoryPlacement placed = placements[i];
            if (x < placed.Position.x + placed.Size.x && x + size.x > placed.Position.x &&
                y < placed.Position.y + placed.Size.y && y + size.y > placed.Position.y)
                return false;
        }
        return true;
    }
}
