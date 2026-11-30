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
    public int Count { get; }
    public int RemainingUses { get; }
    internal double ReadyAt { get; }
    internal float CooldownRemaining => Mathf.Max(0f, (float)(ReadyAt - Time.timeAsDouble));
    private readonly Vector3?[] worldSizes;

    internal Vector3? WorldSizeAt(int index) => worldSizes?[index];

    internal InventoryPlacement(long id, ItemData item, Vector2Int position, Vector2Int size, bool isRotated = false,
        int count = 1, int remainingUses = -1, Vector3? worldSize = null, double readyAt = 0)
        : this(id, item, position, size, isRotated, count, remainingUses,
            worldSize.HasValue ? new Vector3?[count] : null, readyAt)
    {
        if (worldSizes != null) worldSizes[0] = worldSize;
    }

    private InventoryPlacement(long id, ItemData item, Vector2Int position, Vector2Int size, bool isRotated,
        int count, int remainingUses, Vector3?[] worldSizes, double readyAt)
    {
        Id = id;
        Item = item;
        Position = position;
        Size = size;
        IsRotated = isRotated;
        Count = count;
        RemainingUses = remainingUses;
        ReadyAt = readyAt;
        this.worldSizes = worldSizes;
    }

    internal InventoryPlacement At(Vector2Int position, Vector2Int size, bool rotated, long? id = null) =>
        new InventoryPlacement(id ?? Id, Item, position, size, rotated, Count, RemainingUses, worldSizes, ReadyAt);

    internal InventoryPlacement AfterUse(double readyAt) =>
        new InventoryPlacement(Id, Item, Position, Size, IsRotated, Count, Math.Max(-1, RemainingUses - 1), worldSizes, readyAt);

    // A stack keeps each unit's dimensions in pickup order. Transfers take
    // units from the end, so the sizes left behind stay in their original order.
    internal InventoryPlacement WithCount(int count, Vector3? addedSize = null, InventoryPlacement? source = null)
    {
        Vector3?[] sizes = null;
        var sourceSizes = source?.worldSizes;
        if (worldSizes != null || addedSize.HasValue || sourceSizes != null)
        {
            sizes = new Vector3?[count];
            if (worldSizes != null) Array.Copy(worldSizes, sizes, Math.Min(count, Count));
            int added = count - Count;
            if (added > 0)
            {
                if (sourceSizes != null) Array.Copy(sourceSizes, sourceSizes.Length - added, sizes, Count, added);
                else sizes[Count] = addedSize;
            }
        }
        return new InventoryPlacement(Id, Item, Position, Size, IsRotated, count, RemainingUses, sizes, ReadyAt);
    }
}

public sealed class GridInventory : IInventory
{
    private readonly List<ItemData> items = new List<ItemData>();
    private readonly List<InventoryPlacement> placements = new List<InventoryPlacement>();
    private readonly IReadOnlyList<ItemData> itemView;
    private ItemData pouch;
    private InventoryPlacement? pouchPlacement;
    private readonly bool practiceRules;
    private long nextPlacementId = 1;

    public int BagWidth { get; private set; }
    public int BagHeight { get; private set; }
    public IReadOnlyList<InventoryPlacement> Placements { get; }
    public int Acorns { get; private set; }
    public InventoryPlacement? PouchPlacement => pouchPlacement;
    public event Action OnInventoryChanged;
    internal event Action<InventoryPlacement> ItemAdded;

    public GridInventory(int bagWidth, int bagHeight, bool practiceRules = false)
    {
        BagWidth = Math.Max(1, bagWidth);
        BagHeight = Math.Max(1, bagHeight);
        itemView = items.AsReadOnly();
        Placements = placements.AsReadOnly();
        this.practiceRules = practiceRules;
    }

    public bool CanResizeBag(int width, int height) => CanFitAfterRemoving(null, width, height);

    public bool TryResizeBag(int width, int height)
    {
        if (!CanResizeBag(width, height)) return false;
        BagWidth = width;
        BagHeight = height;
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool CanAdd(ItemData item) => FindOpenStack(item) >= 0 || TryFindPosition(item, out _);

    public bool TryAdd(ItemData item) => TryAdd(item, -1);

    internal bool TryAdd(ItemData item, int remainingUses, Vector3? worldSize = null, double readyAt = 0)
    {
        if (remainingUses == 0) return false;
        int stack = FindOpenStack(item);
        InventoryPlacement added;
        if (stack >= 0)
        {
            added = placements[stack].WithCount(placements[stack].Count + 1, worldSize);
            placements[stack] = added;
        }
        else
        {
            if (!TryFindPosition(item, out Vector2Int position)) return false;
            added = new InventoryPlacement(nextPlacementId++, item, position, ItemSize(item),
                remainingUses: InitialUses(item, remainingUses), worldSize: worldSize, readyAt: readyAt);
            placements.Add(added);
        }
        items.Add(item);
        ItemAdded?.Invoke(added);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool Remove(ItemData item)
    {
        if (item == null)
            return false;

        for (int i = 0; i < placements.Count; i++)
        {
            if (!ReferenceEquals(placements[i].Item, item))
                continue;

            items.Remove(item);
            if (placements[i].Count > 1)
                placements[i] = placements[i].WithCount(placements[i].Count - 1);
            else placements.RemoveAt(i);
            OnInventoryChanged?.Invoke();
            return true;
        }
        return false;
    }

    public bool TryGetPlacement(long placementId, out InventoryPlacement placement)
    {
        foreach (InventoryPlacement candidate in placements)
        {
            if (candidate.Id != placementId) continue;
            placement = candidate;
            return true;
        }
        if (pouchPlacement.HasValue && pouchPlacement.Value.Id == placementId)
        {
            placement = pouchPlacement.Value;
            return true;
        }
        placement = default;
        return false;
    }

    public bool CanRemovePlacement(long placementId, int width, int height) =>
        TryGetPlacement(placementId, out _) && CanFitAfterRemoving(placementId, width, height);

    public bool TryRemovePlacement(long placementId, int width, int height, out InventoryPlacement removed)
    {
        removed = default;
        if (!TryGetPlacement(placementId, out InventoryPlacement selected) ||
            !CanFitAfterRemoving(placementId, width, height))
            return false;

        RemovePlacement(selected);
        BagWidth = width;
        BagHeight = height;
        removed = selected;
        OnInventoryChanged?.Invoke();
        return true;
    }

    internal bool CanExchangeBagItem(long? sourceId, InventoryPlacement? returning, int width, int height,
        bool preferPreviousPosition = false) =>
        TryPlanBagExchange(sourceId, returning, width, height, preferPreviousPosition, out _, out _);

    internal bool TryExchangeBagItem(long? sourceId, InventoryPlacement? returning, int width, int height,
        bool preferPreviousPosition = false)
    {
        if (!TryPlanBagExchange(sourceId, returning, width, height, preferPreviousPosition, out var selected, out var position))
            return false;

        if (selected.HasValue) RemovePlacement(selected.Value);
        if (returning.HasValue)
        {
            var bag = returning.Value;
            long id = bag.Id == 0 ? nextPlacementId++ : bag.Id;
            placements.Add(bag.At(position, bag.Size, bag.IsRotated, id));
            for (int i = 0; i < bag.Count; i++) items.Add(bag.Item);
        }
        BagWidth = width;
        BagHeight = height;
        OnInventoryChanged?.Invoke();
        return true;
    }

    private bool TryPlanBagExchange(long? sourceId, InventoryPlacement? returning, int width, int height,
        bool preferPreviousPosition, out InventoryPlacement? selected, out Vector2Int position)
    {
        selected = null;
        position = default;
        if (sourceId.HasValue)
        {
            if (!TryGetPlacement(sourceId.Value, out var placement)) return false;
            selected = placement;
        }
        if (!CanFitAfterRemoving(sourceId, width, height)) return false;

        if (!returning.HasValue) return true;
        int ignoredIndex = sourceId.HasValue ? placements.FindIndex(p => p.Id == sourceId.Value) : -1;
        var previous = returning.Value;
        var from = previous.Position;
        if (preferPreviousPosition && from.x >= 0 && from.y >= 0 && from.x + previous.Size.x <= width &&
            from.y + previous.Size.y <= height && Fits(from.x, from.y, previous.Size, ignoredIndex))
        {
            position = from;
            return true;
        }
        return TryFindPosition(returning.Value.Size, width, height, ignoredIndex, out position);
    }

    private void RemovePlacement(InventoryPlacement selected)
    {
        if (pouchPlacement.HasValue && pouchPlacement.Value.Id == selected.Id)
        {
            pouch = null;
            pouchPlacement = null;
            return;
        }

        placements.Remove(selected);
        for (int i = 0; i < selected.Count; i++) items.Remove(selected.Item);
    }

    private bool CanFitAfterRemoving(long? placementId, int width, int height)
    {
        if (width < 1 || height < 1) return false;
        foreach (InventoryPlacement placement in placements)
        {
            if (placement.Id == placementId) continue;
            if (placement.Position.x > width - placement.Size.x ||
                placement.Position.y > height - placement.Size.y)
                return false;
        }
        return true;
    }

    public IReadOnlyList<ItemData> GetItems() => itemView;

    private static int StackLimit(ItemData item) => item != null && item.iconSize == Vector2Int.one &&
        (item.id == "cotton" || item.id == "nail" || item.id == "screw") ? 5 : 1;

    private int FindOpenStack(ItemData item)
    {
        if (StackLimit(item) == 1) return -1;
        return placements.FindIndex(p => ReferenceEquals(p.Item, item) && p.Count < StackLimit(item));
    }

    private int MergeTarget(ItemData item, Vector2Int position, int ignoredIndex = -1)
    {
        if (StackLimit(item) == 1) return -1;
        return placements.FindIndex(p => p.Position == position && ReferenceEquals(p.Item, item) &&
            p.Count < StackLimit(item) && (ignoredIndex < 0 || p.Id != placements[ignoredIndex].Id));
    }

    // Placement IDs distinguish separate copies of the same ItemData. Moving
    // never removes/re-adds an item or mutates its shared definition.
    public bool CanMove(long placementId, Vector2Int position, bool rotated)
    {
        int index = placements.FindIndex(p => p.Id == placementId);
        if (index < 0) return false;
        InventoryPlacement placement = placements[index];
        Vector2Int size = rotated == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        if (MergeTarget(placement.Item, position, index) >= 0) return true;
        return position.x >= 0 && position.y >= 0 &&
            position.x <= BagWidth - size.x && position.y <= BagHeight - size.y &&
            Fits(position.x, position.y, size, index);
    }

    public bool TryMove(long placementId, Vector2Int position, bool rotated)
    {
        if (!CanMove(placementId, position, rotated)) return false;
        int index = placements.FindIndex(p => p.Id == placementId);
        InventoryPlacement placement = placements[index];
        int target = MergeTarget(placement.Item, position, index);
        if (target >= 0)
        {
            int moved = Math.Min(placement.Count, StackLimit(placement.Item) - placements[target].Count);
            placements[target] = placements[target].WithCount(placements[target].Count + moved, source: placement);
            if (moved == placement.Count) placements.RemoveAt(index);
            else placements[index] = placement.WithCount(placement.Count - moved);
            OnInventoryChanged?.Invoke();
            return true;
        }
        if (placement.Position == position && placement.IsRotated == rotated) return true;
        Vector2Int size = rotated == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        placements[index] = placement.At(position, size, rotated);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool TrySetPouch(ItemData item)
    {
        if (item == null || !ReferenceEquals(pouch, null))
            return false;

        pouch = item;
        pouchPlacement = new InventoryPlacement(nextPlacementId++, item, Vector2Int.zero, ItemSize(item),
            remainingUses: InitialUses(item, -1));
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

    public bool CanMoveToPouch(long placementId) => ReferenceEquals(pouch, null) &&
        placements.Exists(p => p.Id == placementId);

    public bool TryMoveToPouch(long placementId, bool? rotated = null)
    {
        if (!CanMoveToPouch(placementId)) return false;
        int index = placements.FindIndex(p => p.Id == placementId);
        InventoryPlacement placement = placements[index];
        bool orientation = rotated ?? placement.IsRotated;
        Vector2Int size = orientation == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        pouch = placement.Item;
        pouchPlacement = new InventoryPlacement(placement.Count > 1 ? nextPlacementId++ : placement.Id,
            placement.Item, Vector2Int.zero, size, orientation, remainingUses: placement.RemainingUses,
            worldSize: placement.WorldSizeAt(placement.Count - 1), readyAt: placement.ReadyAt);
        if (placement.Count > 1) placements[index] = placement.WithCount(placement.Count - 1);
        else placements.RemoveAt(index);
        items.Remove(placement.Item);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool CanMoveFromPouch(Vector2Int position, bool rotated)
    {
        if (!pouchPlacement.HasValue) return false;
        InventoryPlacement placement = pouchPlacement.Value;
        Vector2Int size = rotated == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        if (MergeTarget(placement.Item, position) >= 0) return true;
        return size.x > 0 && size.y > 0 && position.x >= 0 && position.y >= 0 &&
            position.x <= BagWidth - size.x && position.y <= BagHeight - size.y && Fits(position.x, position.y, size);
    }

    public bool TryMoveFromPouch(Vector2Int position, bool rotated)
    {
        if (!CanMoveFromPouch(position, rotated)) return false;
        InventoryPlacement placement = pouchPlacement.Value;
        Vector2Int size = rotated == placement.IsRotated ? placement.Size : new Vector2Int(placement.Size.y, placement.Size.x);
        int target = MergeTarget(placement.Item, position);
        if (target >= 0) placements[target] = placements[target].WithCount(placements[target].Count + 1, source: placement);
        else placements.Add(placement.At(position, size, rotated));
        items.Add(placement.Item);
        pouch = null;
        pouchPlacement = null;
        OnInventoryChanged?.Invoke();
        return true;
    }

    internal bool TryUseHideBox(long id)
    {
        if (!TryGetPlacement(id, out var source) || source.RemainingUses == 0 || source.CooldownRemaining > 0f ||
            source.Item is not RaidUtilityItemData { kind: RaidUtilityItemData.UtilityKind.HideBox } box) return false;
        if (source.RemainingUses == 1) return TryRemovePlacement(id, BagWidth, BagHeight, out _);
        var used = source.AfterUse(Time.timeAsDouble + box.reuseCooldown);
        if (pouchPlacement?.Id == id) pouchPlacement = used;
        else placements[placements.FindIndex(p => p.Id == id)] = used;
        OnInventoryChanged?.Invoke();
        return true;
    }

    private Vector2Int ItemSize(ItemData item) => item == null ? Vector2Int.zero :
        practiceRules && item.id == "jack_in_the_box" ? new Vector2Int(2, 3) : item.iconSize;

    private int InitialUses(ItemData item, int remainingUses) =>
        practiceRules && item is RaidUtilityItemData { kind: RaidUtilityItemData.UtilityKind.HideBox }
            ? remainingUses < 0 ? RaidUtilityItemData.HideBoxUses : Mathf.Min(RaidUtilityItemData.HideBoxUses, remainingUses)
            : -1;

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
        return TryFindPosition(ItemSize(item), BagWidth, BagHeight, -1, out position);
    }

    private bool TryFindPosition(Vector2Int size, int width, int height, int ignoredIndex, out Vector2Int position)
    {
        position = default;
        if (size.x < 1 || size.y < 1 || size.x > width || size.y > height)
            return false;

        for (int y = 0; y <= height - size.y; y++)
        {
            for (int x = 0; x <= width - size.x; x++)
            {
                if (!Fits(x, y, size, ignoredIndex))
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
