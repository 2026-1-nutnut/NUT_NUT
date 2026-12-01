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
    private readonly long[] quickSlotPlacements = new long[QuickSlotCount];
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
        return slot >= 0 && slot < QuickSlotCount && quickSlotPlacements[slot] != 0 &&
            Inventory.TryGetPlacement(quickSlotPlacements[slot], out placement);
    }

    internal bool CanAssignQuickSlot(long placementId, int slot) =>
        slot >= 0 && slot < QuickSlotCount && Inventory.TryGetPlacement(placementId, out _);

    internal bool TryAssignQuickSlot(long placementId, int slot)
    {
        if (!CanAssignQuickSlot(placementId, slot)) return false;

        int previousSlot = Array.IndexOf(quickSlotPlacements, placementId);
        if (previousSlot >= 0) quickSlotPlacements[previousSlot] = quickSlotPlacements[slot];
        quickSlotPlacements[slot] = placementId;
        return true;
    }

    internal void ClearQuickSlot(int slot) => quickSlotPlacements[slot] = 0;

    private void AssignPickedUpUtility(InventoryPlacement placement)
    {
        if (!(placement.Item is RaidUtilityItemData) || Array.IndexOf(quickSlotPlacements, placement.Id) >= 0)
            return;

        int slot = Array.IndexOf(quickSlotPlacements, 0L);
        if (slot >= 0) quickSlotPlacements[slot] = placement.Id;
    }

    private void RemoveMissingQuickSlots()
    {
        for (int i = 0; i < quickSlotPlacements.Length; i++)
            if (quickSlotPlacements[i] != 0 && !inventory.TryGetPlacement(quickSlotPlacements[i], out _))
                ClearQuickSlot(i);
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
                inventory.OnInventoryChanged += RemoveMissingQuickSlots;
                inventory.ItemAdded += AssignPickedUpUtility;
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
