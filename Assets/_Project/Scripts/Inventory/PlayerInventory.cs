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
    private GridInventory inventory;
    private BagData currentBag;
    private InventoryPlacement? equippedBagPlacement;
    private double hideBoxReadyAt;
    private int quickSlot = -1;
    private InventoryPlacement? heldQuickItem;
    private InventoryPlacement? equippedShoe;

    internal bool IsSessionInventory => sessionInventory;
    internal float HideBoxCooldownRemaining => Mathf.Max(0f, (float)(hideBoxReadyAt - Time.timeAsDouble));
    internal int SelectedQuickSlot =>
        heldQuickItem.HasValue || !TryGetQuickSlotPlacement(quickSlot, out _) ? quickSlot : -1;
    internal ItemData EquippedFootwear => equippedShoe?.Item;
    internal event Action OnFootwearChanged;

    internal void StartHideBoxCooldown(float seconds) => hideBoxReadyAt = Time.timeAsDouble + seconds;

    internal void SelectQuickSlot(int slot)
    {
        if (slot < 0 || slot >= QuickSlotCount || slot >= BagWidth || slot == quickSlot && heldQuickItem.HasValue)
            return;
        InventoryPlacement? selected = TryGetQuickSlotPlacement(slot, out var placement) ? placement : null;
        var previous = heldQuickItem;
        int previousSlot = quickSlot;
        heldQuickItem = selected;
        quickSlot = slot;
        if ((previous.HasValue || selected.HasValue) &&
            !Inventory.TryExchangeBagItem(selected?.Id, previous, BagWidth, BagHeight, preferPreviousPosition: true))
        {
            heldQuickItem = previous;
            quickSlot = previousSlot;
        }
    }

    internal bool TryGetQuickItem(out InventoryPlacement placement)
    {
        placement = heldQuickItem.GetValueOrDefault();
        return heldQuickItem.HasValue;
    }

    internal bool TryGetQuickSlotPlacement(int slot, out InventoryPlacement placement)
    {
        if (slot == quickSlot && TryGetQuickItem(out placement)) return true;
        if (slot >= 0 && slot < QuickSlotCount && slot < BagWidth)
        {
            foreach (var candidate in Placements)
                if (candidate.Position.y == 0 && candidate.Position.x <= slot &&
                    slot < candidate.Position.x + candidate.Size.x)
                {
                    placement = candidate;
                    return true;
                }
        }

        placement = default;
        return false;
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
                    startingBag != null ? startingBag.height : UnequippedBagHeight);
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

    internal bool TryChangeFootwear(ItemData item, long? placementId)
    {
        if (item == EquippedFootwear && !placementId.HasValue) return true;
        var source = item == null ? null : FindStoredItem(item, placementId);
        if (item != null && !source.HasValue) return false;
        var previous = equippedShoe;
        equippedShoe = source;
        if (!Inventory.TryExchangeBagItem(source?.Id, previous, BagWidth, BagHeight, preferPreviousPosition: true))
        {
            equippedShoe = previous;
            return false;
        }
        OnFootwearChanged?.Invoke();
        return true;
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
            // The item room uses a local bag while the town's bag stays in Services.
            if (gameObject.scene.path == GameManager.DebugItemRoomScenePath &&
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
        // Build scenes use one shared model; sandbox scenes provide their own fixtures.
        if (scene.IsValid() && scene.isLoaded && scene.buildIndex >= 0 && !InventoryProvider.HasInventory)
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
    public bool Remove(ItemData item) => Inventory.Remove(item);

    public bool TryGetPlacement(long placementId, out InventoryPlacement placement) =>
        (TryGetQuickItem(out placement) && placement.Id == placementId) ||
        Inventory.TryGetPlacement(placementId, out placement);

    public bool CanDiscardPlacement(long placementId) =>
        heldQuickItem?.Id == placementId || Inventory.CanRemovePlacement(placementId, BagWidth, BagHeight);

    public bool TryDiscardPlacement(long placementId, out InventoryPlacement removed)
    {
        if (!TryGetQuickItem(out removed) || removed.Id != placementId)
            return Inventory.TryRemovePlacement(placementId, BagWidth, BagHeight, out removed);
        heldQuickItem = null;
        return true;
    }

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
