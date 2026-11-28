using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class PlayerInventory : MonoBehaviour, IInventory
{
    private const int MaxUnequippedBagHeight = 2;
    [SerializeField, Range(1, MaxUnequippedBagHeight)] private int bagHeight = MaxUnequippedBagHeight;
    [SerializeField] private BagData startingBag;
    [SerializeField] private bool sessionInventory;
    private GridInventory inventory;
    private BagData currentBag;
    private InventoryPlacement? equippedBagPlacement;

    internal bool IsSessionInventory => sessionInventory;
    internal ItemData EquippedFootwear { get; private set; }
    internal event Action OnFootwearChanged;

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
                if (sessionInventory)
                    inventory.OnInventoryChanged += ValidateFootwear;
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

    internal void SetEquippedFootwear(ItemData item)
    {
        if (EquippedFootwear == item) return;
        EquippedFootwear = item;
        OnFootwearChanged?.Invoke();
    }

    private void ValidateFootwear()
    {
        if (EquippedFootwear != null && !ContainsItem(EquippedFootwear))
            SetEquippedFootwear(null);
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
        Inventory.TryGetPlacement(placementId, out placement);

    public bool CanDiscardPlacement(long placementId) => Inventory.CanRemovePlacement(placementId, BagWidth, BagHeight);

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
