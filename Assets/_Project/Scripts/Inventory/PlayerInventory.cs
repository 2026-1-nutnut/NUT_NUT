using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class PlayerInventory : MonoBehaviour, IInventory
{
    [SerializeField, Min(1)] private int bagHeight = 3;
    [SerializeField] private BagData startingBag;
    private GridInventory inventory;
    private BagData currentBag;

    // Lazy creation also supports another component subscribing before our Awake.
    private GridInventory Inventory
    {
        get
        {
            if (inventory == null)
            {
                currentBag = startingBag;
                inventory = new GridInventory(BagData.ColumnCount,
                    startingBag != null ? startingBag.height : bagHeight);
                if (startingBag != null && startingBag.item != null)
                    inventory.TryAdd(startingBag.item);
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
        if (bag.item == null) return true;
        if (Inventory.GetPouch() == bag.item) return true;
        foreach (var item in Inventory.GetItems())
            if (item == bag.item) return true;
        return false;
    }

    public bool CanEquipBag(BagData bag) => OwnsBag(bag) && Inventory.CanResizeBag(bag.width, bag.height);

    public bool CanUnequipBag => Inventory.CanResizeBag(BagData.ColumnCount, bagHeight);

    public bool TryUnequipBag()
    {
        if (!CanUnequipBag) return false;
        if (CurrentBag == null) return true;
        currentBag = null;
        Inventory.TryResizeBag(BagData.ColumnCount, bagHeight);
        OnBagChanged?.Invoke(null);
        return true;
    }

    public bool TryEquipBag(BagData bag)
    {
        if (!CanEquipBag(bag)) return false;
        // Publish the bag identity before the resize notification so subscribers
        // observe the new bag and dimensions together.
        currentBag = bag;
        Inventory.TryResizeBag(bag.width, bag.height);
        OnBagChanged?.Invoke(bag);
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
    private void OnEnable() => InventoryProvider.Register(this);

    private void Start()
    {
        if (!InventoryProvider.HasInventory) InventoryProvider.Register(this);
    }

    private void OnDisable() => InventoryProvider.Unregister(this);
    private void OnDestroy() => InventoryProvider.Unregister(this);

    private void OnValidate()
    {
        bagHeight = Mathf.Max(1, bagHeight);
    }

    public bool CanAdd(ItemData item) => Inventory.CanAdd(item);
    public bool TryAdd(ItemData item) => Inventory.TryAdd(item);
    public bool Remove(ItemData item) => !IsLastEquippedBag(item) && Inventory.Remove(item);

    public bool TryGetPlacement(long placementId, out InventoryPlacement placement) =>
        Inventory.TryGetPlacement(placementId, out placement);

    public bool CanDiscardPlacement(long placementId)
    {
        if (!Inventory.TryGetPlacement(placementId, out InventoryPlacement placement)) return false;
        bool unequipBag = IsLastEquippedBag(placement.Item, placement.Count);
        int width = unequipBag ? BagData.ColumnCount : BagWidth;
        int height = unequipBag ? bagHeight : BagHeight;
        return Inventory.CanRemovePlacement(placementId, width, height);
    }

    public bool TryDiscardPlacement(long placementId, out InventoryPlacement removed)
    {
        removed = default;
        if (!Inventory.TryGetPlacement(placementId, out InventoryPlacement placement)) return false;
        bool unequipBag = IsLastEquippedBag(placement.Item, placement.Count);
        int width = unequipBag ? BagData.ColumnCount : BagWidth;
        int height = unequipBag ? bagHeight : BagHeight;
        BagData previousBag = currentBag;
        if (unequipBag) currentBag = null;
        if (!Inventory.TryRemovePlacement(placementId, width, height, out removed))
        {
            currentBag = previousBag;
            return false;
        }
        if (unequipBag) OnBagChanged?.Invoke(null);
        return true;
    }

    private bool IsLastEquippedBag(ItemData item, int removingCount = 1)
    {
        if (CurrentBag == null || CurrentBag.item == null || CurrentBag.item != item) return false;
        int copies = Inventory.GetPouch() == item ? 1 : 0;
        foreach (var owned in Inventory.GetItems())
            if (owned == item) copies++;
        return copies <= removingCount;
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
    public void ClearPouch()
    {
        if (!IsLastEquippedBag(Inventory.GetPouch())) Inventory.ClearPouch();
    }
    public void AddAcorns(int amount) => Inventory.AddAcorns(amount);
    public bool SpendAcorns(int amount) => Inventory.SpendAcorns(amount);
}
