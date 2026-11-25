using UnityEngine;
using UnityEngine.UI;

public sealed class BagEquipmentUI : MonoBehaviour
{
    [SerializeField] private BagData[] definitions;
    [SerializeField] private RectTransform dropArea;
    [SerializeField] private Image equippedIcon;
    [SerializeField] private Text equippedName;
    [SerializeField] private Text capacity;
    [SerializeField] private Text status;
    [SerializeField] private Button unequip;
    private PlayerInventory inventory;
    private bool bound;
    [SerializeField] private bool designCard;
    public PlayerInventory Inventory => inventory;
    private void OnEnable()
    {
        if (!bound) { unequip.onClick.AddListener(Unequip); bound = true; }
        InventoryProvider.OnCurrentChanged += Bind;
        Bind(InventoryProvider.Current);
    }
    private void OnDisable()
    {
        InventoryProvider.OnCurrentChanged -= Bind;
        Unsubscribe();
    }
    private void Unsubscribe()
    {
        if (inventory == null) return;
        inventory.OnInventoryChanged -= Refresh;
        inventory.OnBagChanged -= BagChanged;
        inventory = null;
    }
    private void Bind(IInventory current)
    {
        Unsubscribe();
        var source = GetComponentInParent<InventoryUI>();
        inventory = source != null && source.Inventory != null ? source.Inventory : current as PlayerInventory;
        if (inventory != null) { inventory.OnInventoryChanged += Refresh; inventory.OnBagChanged += BagChanged; }
        Refresh();
    }
    private void BagChanged(BagData bag) => Refresh();
    private BagData Definition(ItemData item)
    {
        if (item != null && definitions != null)
            foreach (var bag in definitions) if (bag != null && bag.item == item) return bag;
        return null;
    }
    public bool Contains(Vector2 point, Camera camera) => isActiveAndEnabled && dropArea != null &&
        RectTransformUtility.RectangleContainsScreenPoint(dropArea, point, camera);
    public bool CanEquip(ItemData item) => inventory != null && inventory.CanEquipBag(Definition(item));
    public string DropMessage(ItemData item)
    {
        var bag = Definition(item);
        if (bag == null) return "가방 아이템만 놓을 수 있어요";
        if (inventory == null || !inventory.OwnsBag(bag)) return "가지고 있는 가방만 착용할 수 있어요";
        return CanEquip(item) ? "놓으면 가방 착용 · 물건 배치 유지" : "작은 가방 밖의 물건을 먼저 옮겨 주세요";
    }
    public bool EquipItem(ItemData item) => Equip(Definition(item));
    public bool Equip(BagData bag)
    {
        bool success = inventory != null && inventory.TryEquipBag(bag);
        Refresh();
        if (status != null) status.text = success ? "가방을 착용했어요" : DropMessage(bag != null ? bag.item : null);
        return success;
    }
    private void Unequip()
    {
        bool success = inventory != null && inventory.TryUnequipBag();
        Refresh();
        if (status != null) status.text = success ? "가방을 벗었어요" : "기본 수납 밖의 물건을 먼저 옮겨 주세요";
    }
    public void PreviewDrop(bool hover, ItemData item)
    {
        if (dropArea == null) return;
        var surface = dropArea.GetComponent<Image>();
        if (designCard) return;
        InventoryTheme.ApplyBorder(surface);
        if (surface != null) surface.color = hover ?
            (CanEquip(item) ? InventoryTheme.ValidFill : InventoryTheme.InvalidFill) : InventoryTheme.Bag;
    }
    public void Refresh()
    {
        var bag = inventory != null ? inventory.CurrentBag : null;
        equippedIcon.sprite = bag != null ? bag.icon : null;
        equippedIcon.enabled = equippedIcon.sprite != null;
        equippedName.text = bag != null ? bag.displayName : "미착용";
        capacity.text = inventory != null ? $"{inventory.BagWidth} × {inventory.BagHeight} · {inventory.BagWidth * inventory.BagHeight}칸" : "";
        unequip.interactable = bag != null;
        if (designCard)
        {
            capacity.text = inventory == null ? "" : $"{inventory.BagWidth}×{inventory.BagHeight}·{inventory.BagWidth * inventory.BagHeight}";
            return;
        }
        if (unequip.targetGraphic != null) unequip.targetGraphic.color =
            unequip.interactable ? InventoryTheme.Button : InventoryTheme.Card;
    }
}
