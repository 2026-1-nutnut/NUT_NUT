using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PlayerInventory : MonoBehaviour, IInventory
{
    internal const int QuickSlotCount = 5;
    private const int MaxUnequippedBagHeight = 2;
    [SerializeField, Range(1, MaxUnequippedBagHeight)] private int bagHeight = MaxUnequippedBagHeight;
    [SerializeField] private BagData startingBag;
    [SerializeField] private bool sessionInventory;
    [SerializeField] private bool practiceInventory;
    private GridInventory inventory;
    private BagData currentBag;
    private InventoryPlacement? equippedBagPlacement;
    private readonly (long Id, ItemData Item)[] quickSlotPlacements = new (long, ItemData)[QuickSlotCount];
    private int quickSlot = -1;
    private InventoryPlacement? equippedShoe;

    internal bool IsSessionInventory => sessionInventory;
    internal int SelectedQuickSlot => quickSlot;
    internal ItemData EquippedFootwear => equippedShoe?.Item;
    internal ItemEquipmentProfile EquippedFootwearProfile { get; private set; }
    internal event Action OnFootwearChanged;

    internal void SelectQuickSlot(int slot)
    {
        if (slot >= 0 && slot < QuickSlotCount) quickSlot = slot;
    }

    internal bool TryGetQuickItem(out InventoryPlacement placement) => TryGetQuickSlotPlacement(quickSlot, out placement);

    internal bool TryGetQuickSlotPlacement(int slot, out InventoryPlacement placement)
    {
        placement = default;
        if (slot < 0 || slot >= QuickSlotCount) return false;
        var shortcut = quickSlotPlacements[slot];
        if (shortcut.Item == null) return false;
        if (Inventory.TryGetPlacement(shortcut.Id, out placement) && placement.Item == shortcut.Item) return true;

        // Keep a shortcut when its original copy was used, moved into a stack, or discarded.
        foreach (var candidate in Inventory.Placements)
        {
            if (candidate.Item != shortcut.Item) continue;
            placement = candidate;
            return true;
        }
        if (Inventory.PouchPlacement is { } pouch && pouch.Item == shortcut.Item)
        {
            placement = pouch;
            return true;
        }
        placement = default;
        return false;
    }

    internal int CountQuickSlotItems(ItemData item)
    {
        int count = 0;
        foreach (var placement in Inventory.Placements)
            if (placement.Item == item) count += placement.Count;
        if (Inventory.PouchPlacement is { } pouch && pouch.Item == item) count += pouch.Count;
        return count;
    }

    internal bool CanAssignQuickSlot(long placementId, int slot) =>
        slot >= 0 && slot < QuickSlotCount && Inventory.TryGetPlacement(placementId, out _);

    internal bool TryAssignQuickSlot(long placementId, int slot)
    {
        if (slot < 0 || slot >= QuickSlotCount || !Inventory.TryGetPlacement(placementId, out var placement))
            return false;

        int previousSlot = FindQuickSlot(placement.Item);
        if (previousSlot >= 0) quickSlotPlacements[previousSlot] = quickSlotPlacements[slot];
        quickSlotPlacements[slot] = (placementId, placement.Item);
        return true;
    }

    internal void ClearQuickSlot(int slot) => quickSlotPlacements[slot] = default;

    private int FindQuickSlot(ItemData item) => Array.FindIndex(quickSlotPlacements, shortcut => shortcut.Item == item);

    private void AssignPickedUpQuickItem(InventoryPlacement placement)
    {
        if (!(placement.Item is RaidUtilityItemData || RaidAcornSling.IsAcorn(placement.Item)) ||
            FindQuickSlot(placement.Item) >= 0)
            return;

        int slot = Array.FindIndex(quickSlotPlacements, shortcut => shortcut.Item == null);
        if (slot >= 0) quickSlotPlacements[slot] = (placement.Id, placement.Item);
    }

    private void RefreshQuickSlots()
    {
        for (int i = 0; i < quickSlotPlacements.Length; i++)
        {
            if (quickSlotPlacements[i].Item == null) continue;
            quickSlotPlacements[i] = TryGetQuickSlotPlacement(i, out var placement)
                ? (placement.Id, placement.Item) : default;
        }
    }
    // Older scenes and prefabs serialized a three-row fallback.
    private int UnequippedBagHeight => Mathf.Clamp(bagHeight, 1, MaxUnequippedBagHeight);

    // Lazy creation also supports another component subscribing before our Awake.
    private GridInventory Inventory
    {
        get
        {
            if (inventory == null)
            {
                currentBag = startingBag;
                inventory = new GridInventory(BagData.ColumnCount,
                    startingBag != null ? startingBag.height : UnequippedBagHeight, practiceInventory);
                inventory.OnInventoryChanged += RefreshQuickSlots;
                inventory.ItemAdded += AssignPickedUpQuickItem;
                if (startingBag != null && startingBag.item != null)
                    equippedBagPlacement = new InventoryPlacement(0, startingBag.item, Vector2Int.zero, startingBag.item.iconSize);
            }
            return inventory;
        }
    }

    public BagData CurrentBag
    {
        get { _ = Inventory; return currentBag; }
    }

    public event Action<BagData> OnBagChanged;

    public bool OwnsBag(BagData bag)
    {
        if (bag == null) return false;
        // Unlinked definitions retain the original resize-only API behavior.
        return bag.item == null || CurrentBag == bag || ContainsItem(bag.item);
    }

    private bool ContainsItem(ItemData item)
    {
        if (Inventory.GetPouch() == item) return true;
        foreach (var owned in Inventory.GetItems())
            if (owned == item) return true;
        return false;
    }

    internal bool CanChangeFootwear(ItemData item, long? placementId)
    {
        if (item == EquippedFootwear && !placementId.HasValue) return true;
        var source = item == null ? null : FindStoredItem(item, placementId);
        return (item == null || source.HasValue) && Inventory.CanExchangeBagItem(source?.Id, equippedShoe, BagWidth, BagHeight);
    }

    internal bool TryChangeFootwear(ItemEquipmentProfile profile, long? placementId)
    {
        var item = profile != null ? profile.item : null;
        if (item == EquippedFootwear && !placementId.HasValue) return true;
        var source = item == null ? null : FindStoredItem(item, placementId);
        if (item != null && !source.HasValue) return false;
        var previous = equippedShoe;
        var previousProfile = EquippedFootwearProfile;
        EquippedFootwearProfile = profile;
        equippedShoe = source;
        if (!Inventory.TryExchangeBagItem(source?.Id, previous, BagWidth, BagHeight, preferPreviousPosition: true))
        {
            EquippedFootwearProfile = previousProfile;
            equippedShoe = previous;
            return false;
        }
        OnFootwearChanged?.Invoke();
        return true;
    }

    internal void DiscardItemsOnExpulsion()
    {
        var grid = Inventory;
        currentBag = null;
        equippedBagPlacement = null;
        equippedShoe = null;
        EquippedFootwearProfile = null;
        grid.ClearBagContents(BagData.ColumnCount, UnequippedBagHeight);
        OnFootwearChanged?.Invoke();
        OnBagChanged?.Invoke(null);
    }

    private InventoryPlacement? FindStoredItem(ItemData item, long? id)
    {
        if (id.HasValue)
            return Inventory.TryGetPlacement(id.Value, out var source) && source.Item == item && source.Count == 1
                ? source : null;
        foreach (var source in Inventory.Placements)
            if (source.Item == item && source.Count == 1) return source;
        var pouch = Inventory.PouchPlacement;
        return pouch?.Item == item ? pouch : null;
    }

    public bool CanEquipBag(BagData bag) => CanEquipBagFrom(bag, FindBagSource(bag));
    public bool CanEquipBag(BagData bag, long sourcePlacementId) => CanEquipBagFrom(bag, sourcePlacementId);
    public bool TryEquipBag(BagData bag) => TryEquipBagFrom(bag, FindBagSource(bag));
    public bool TryEquipBag(BagData bag, long sourcePlacementId) => TryEquipBagFrom(bag, sourcePlacementId);

    public bool CanUnequipBag => Inventory.CanExchangeBagItem(null, equippedBagPlacement, BagData.ColumnCount, UnequippedBagHeight);

    public bool TryUnequipBag()
    {
        if (CurrentBag == null) return true;
        return TryChangeBag(null, null);
    }

    private long? FindBagSource(BagData bag)
    {
        if (bag == null || bag.item == null || bag == CurrentBag) return null;
        foreach (var placement in Inventory.Placements)
            if (placement.Item == bag.item) return placement.Id;
        var pouch = Inventory.PouchPlacement;
        return pouch.HasValue && pouch.Value.Item == bag.item ? pouch.Value.Id : (long?)null;
    }

    private bool CanEquipBagFrom(BagData bag, long? sourceId)
    {
        if (!TryGetBagSource(bag, sourceId, out var source)) return false;
        var previous = bag == CurrentBag && !source.HasValue ? null : equippedBagPlacement;
        return Inventory.CanExchangeBagItem(sourceId, previous, bag.width, bag.height);
    }

    private bool TryEquipBagFrom(BagData bag, long? sourceId) =>
        TryGetBagSource(bag, sourceId, out var source) && TryChangeBag(bag, source);

    private bool TryGetBagSource(BagData bag, long? sourceId, out InventoryPlacement? source)
    {
        source = null;
        if (bag == null) return false;
        if (!sourceId.HasValue) return bag.item == null || bag == CurrentBag;
        if (bag.item == null || !Inventory.TryGetPlacement(sourceId.Value, out var placement) ||
            placement.Item != bag.item || placement.Count != 1)
            return false;

        source = placement;
        return true;
    }

    private bool TryChangeBag(BagData nextBag, InventoryPlacement? source)
    {
        var previousBag = CurrentBag;
        var previousPlacement = equippedBagPlacement;
        bool retainEquipped = nextBag == previousBag && !source.HasValue;
        int width = nextBag != null ? nextBag.width : BagData.ColumnCount;
        int height = nextBag != null ? nextBag.height : UnequippedBagHeight;

        // The grid publishes one change after committing its new dimensions and items.
        // Set both equipment fields first so observers see the complete exchange.
        currentBag = nextBag;
        equippedBagPlacement = retainEquipped ? previousPlacement : source;
        if (!Inventory.TryExchangeBagItem(source?.Id, retainEquipped ? null : previousPlacement, width, height))
        {
            currentBag = previousBag;
            equippedBagPlacement = previousPlacement;
            return false;
        }
        OnBagChanged?.Invoke(nextBag);
        return true;
    }

    public int BagWidth => Inventory.BagWidth;
    internal void WriteCheckpoint(TownCheckpoint s, SaveCatalog assets)
    {
        s.acorns = Acorns;
        s.bag = assets.Key(CurrentBag);
        s.wornBag = SavedStack.Capture(equippedBagPlacement, assets);
        s.shoes = SavedStack.Capture(equippedShoe, assets);
        s.pouch = SavedStack.Capture(PouchPlacement, assets);
        s.items = new SavedStack[Placements.Count];
        for (int i = 0; i < Placements.Count; i++) s.items[i] = SavedStack.Capture(Placements[i], assets);
        s.shortcuts = new long[QuickSlotCount];
        for (int i = 0; i < QuickSlotCount; i++) s.shortcuts[i] = quickSlotPlacements[i].Id;
        s.selectedSlot = quickSlot;
    }

    internal Action PrepareCheckpoint(TownCheckpoint s, SaveCatalog assets)
    {
        var bag = string.IsNullOrEmpty(s.bag) ? null : assets.Resolve<BagData>(s.bag);
        int width = BagData.ColumnCount, height = bag != null ? bag.height : UnequippedBagHeight;
        var contents = new List<InventoryPlacement>();
        var occupied = new HashSet<Vector2Int>();
        var ids = new HashSet<long>();
        long nextId = 1;
        InventoryPlacement? Decode(SavedStack stack)
        {
            var value = stack?.Read(assets);
            if (value is InventoryPlacement p)
            {
                if (!ids.Add(p.Id)) throw new FormatException("가방 ID 중복");
                nextId = Math.Max(nextId, p.Id + 1);
            }
            return value;
        }
        var wornBag = Decode(s.wornBag);
        var shoe = Decode(s.shoes);
        var pocket = Decode(s.pouch);
        foreach (var stack in s.items)
        {
            var p = Decode(stack) ?? throw new FormatException("가방 항목 오류");
            if (p.Position.x < 0 || p.Position.y < 0 || p.Size.x > width || p.Size.y > height ||
                p.Position.x > width - p.Size.x || p.Position.y > height - p.Size.y)
                throw new FormatException("가방 위치 오류");
            for (int y = 0; y < p.Size.y; y++)
                for (int x = 0; x < p.Size.x; x++)
                    if (!occupied.Add(p.Position + new Vector2Int(x,y))) throw new FormatException("가방 칸 중복");
            contents.Add(p);
        }
        return () => {
            var grid = Inventory;
            currentBag = bag;
            equippedBagPlacement = wornBag;
            equippedShoe = shoe;
            RestoreQuickSlots(s, contents, pocket);
            grid.Restore(width, height, s.acorns, contents, pocket, nextId);
            OnBagChanged?.Invoke(bag);
            OnFootwearChanged?.Invoke();
        };
    }

    private void RestoreQuickSlots(TownCheckpoint checkpoint, List<InventoryPlacement> contents, InventoryPlacement? pocket)
    {
        Array.Clear(quickSlotPlacements, 0, QuickSlotCount);
        quickSlot = Mathf.Clamp(checkpoint.selectedSlot, -1, QuickSlotCount - 1);
        for (int i = 0; i < QuickSlotCount; i++)
        {
            long id = checkpoint.shortcuts[i];
            if (id == 0) continue;
            var placement = pocket is { } held && held.Id == id ? held : contents.Find(item => item.Id == id);
            if (placement.Item == null) continue;

            int existing = FindQuickSlot(placement.Item);
            if (existing < 0) quickSlotPlacements[i] = (id, placement.Item);
            else if (quickSlot == i) quickSlot = existing;
        }
    }

    public int BagHeight => Inventory.BagHeight;
    public IReadOnlyList<InventoryPlacement> Placements => Inventory.Placements;
    public int Acorns => Inventory.Acorns;
    public InventoryPlacement? PouchPlacement => Inventory.PouchPlacement;

    public event Action OnInventoryChanged
    {
        add => Inventory.OnInventoryChanged += value;
        remove
        {
            if (inventory != null)
                inventory.OnInventoryChanged -= value;
        }
    }

    private void Awake()
    {
        _ = Inventory;
    }

    // OnEnable runs again after a script reload; Awake alone leaves the shared
    // provider empty when its static state is recreated during Play mode.
    private void OnEnable()
    {
        if (sessionInventory)
        {
            SceneManager.sceneLoaded += RegisterForLoadedScene;
            RegisterSessionInventory(SceneManager.GetActiveScene());
        }
        else
        {
#if UNITY_EDITOR
            if (practiceInventory &&
                InventoryProvider.Current is PlayerInventory { IsSessionInventory: true } session)
                InventoryProvider.Unregister(session);
#endif
            InventoryProvider.Register(this);
        }
    }

    private void Start()
    {
        if (sessionInventory) RegisterSessionInventory(SceneManager.GetActiveScene());
        else if (!InventoryProvider.HasInventory) InventoryProvider.Register(this);
    }

    private void RegisterForLoadedScene(Scene scene, LoadSceneMode _) => RegisterSessionInventory(scene);

    private void RegisterSessionInventory(Scene scene)
    {
        bool usesSession = scene.buildIndex >= 0;
#if UNITY_EDITOR
        usesSession |= scene.path == GameManager.DebugItemRoomScenePath;
#endif
        if (scene.IsValid() && scene.isLoaded && usesSession && !InventoryProvider.HasInventory)
            InventoryProvider.Register(this);
    }

    private void OnDisable()
    {
        if (sessionInventory) SceneManager.sceneLoaded -= RegisterForLoadedScene;
        InventoryProvider.Unregister(this);
    }
    private void OnDestroy() => InventoryProvider.Unregister(this);

    private void OnValidate()
    {
        bagHeight = Mathf.Max(1, bagHeight);
    }

    public bool CanAdd(ItemData item) => Inventory.CanAdd(item);
    public bool TryAdd(ItemData item) => Inventory.TryAdd(item);
    internal bool TryAdd(ItemData item, int remainingUses, Vector3? worldSize = null, double readyAt = 0) =>
        Inventory.TryAdd(item, remainingUses, worldSize, readyAt);
    public bool Remove(ItemData item) => Inventory.Remove(item);

    public bool TryGetPlacement(long placementId, out InventoryPlacement placement) =>
        Inventory.TryGetPlacement(placementId, out placement);

    public bool CanDiscardPlacement(long placementId) =>
        Inventory.CanRemovePlacement(placementId, BagWidth, BagHeight);

    public bool TryDiscardPlacement(long placementId, out InventoryPlacement removed) =>
        Inventory.TryRemovePlacement(placementId, BagWidth, BagHeight, out removed);

    public bool CanMove(long placementId, Vector2Int position, bool rotated) => Inventory.CanMove(placementId, position, rotated);
    public bool TryMove(long placementId, Vector2Int position, bool rotated) => Inventory.TryMove(placementId, position, rotated);
    public bool CanMoveToPouch(long placementId) => Inventory.CanMoveToPouch(placementId);
    public bool TryMoveToPouch(long placementId, bool? rotated = null) => Inventory.TryMoveToPouch(placementId, rotated);
    public bool CanMoveFromPouch(Vector2Int position, bool rotated) => Inventory.CanMoveFromPouch(position, rotated);
    public bool TryMoveFromPouch(Vector2Int position, bool rotated) => Inventory.TryMoveFromPouch(position, rotated);
    public IReadOnlyList<ItemData> GetItems() => Inventory.GetItems();
    public bool TrySetPouch(ItemData item) => Inventory.TrySetPouch(item);
    public ItemData GetPouch() => Inventory.GetPouch();
    public void ClearPouch() => Inventory.ClearPouch();
    public void AddAcorns(int amount) => Inventory.AddAcorns(amount);
    public bool SpendAcorns(int amount) => Inventory.SpendAcorns(amount);
}
