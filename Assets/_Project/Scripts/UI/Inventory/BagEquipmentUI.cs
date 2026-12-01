using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class BagEquipmentUI : MonoBehaviour, IPointerClickHandler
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
    private Sprite emptySlotIcon;
    private Color equippedIconColor;
    public PlayerInventory Inventory => inventory;
    internal Button UnequipButton => unequip;

    private void Awake()
    {
        equippedIconColor = equippedIcon.color;
        emptySlotIcon = equippedIcon.sprite;
        if (emptySlotIcon == null && definitions != null)
        {
            foreach (var bag in definitions)
            {
                if (bag == null || bag.icon == null) continue;
                emptySlotIcon = bag.icon;
                break;
            }
        }

        var colors = unequip.colors;
        colors.disabledColor = colors.normalColor;
        unequip.colors = colors;
    }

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
    internal bool IsBag(ItemData item) => Definition(item) != null;
    public bool CanEquip(ItemData item, long placementId) =>
        inventory != null && inventory.CanEquipBag(Definition(item), placementId);

    public string DropMessage(ItemData item, bool canEquip)
    {
        var bag = Definition(item);
        if (bag == null) return "가방 아이템만 놓을 수 있어요";
        if (inventory == null || !inventory.OwnsBag(bag)) return "가지고 있는 가방만 착용할 수 있어요";
        return canEquip ? "놓으면 가방을 착용해요" : "가방을 교체할 공간이 부족해요";
    }
    public bool EquipItem(ItemData item, long placementId)
    {
        bool success = inventory != null && inventory.TryEquipBag(Definition(item), placementId);
        Refresh();
        if (status != null) status.text = success ? "가방을 착용했어요" : DropMessage(item, false);
        return success;
    }
    private void Unequip()
    {
        bool success = inventory != null && inventory.TryUnequipBag();
        Refresh();
        if (status != null) status.text = success ? "가방을 벗었어요" : "가방을 내려놓을 공간이 부족해요";
    }
    public void OnPointerClick(PointerEventData pointer)
    {
        if ((pointer.button == PointerEventData.InputButton.Right ||
             (pointer.button == PointerEventData.InputButton.Left && pointer.clickCount == 2)) &&
            inventory != null && inventory.CurrentBag != null)
            Unequip();
    }

    public void PreviewDrop(bool hover, bool valid)
    {
        if (dropArea == null) return;
        var surface = dropArea.GetComponent<Image>();
        if (designCard) return;
        InventoryTheme.ApplyBorder(surface);
        if (surface != null) surface.color = hover ?
            (valid ? InventoryTheme.ValidFill : InventoryTheme.InvalidFill) : InventoryTheme.Bag;
    }
    public void Refresh()
    {
        var bag = inventory != null ? inventory.CurrentBag : null;
        equippedIcon.sprite = bag != null ? bag.icon : emptySlotIcon;
        equippedIcon.enabled = equippedIcon.sprite != null;
        var iconColor = equippedIconColor;
        if (bag == null) iconColor.a *= 0.35f;
        equippedIcon.color = iconColor;
        equippedName.text = bag != null ? bag.displayName : "미착용";
        capacity.text = inventory != null ? $"{inventory.BagWidth} × {inventory.BagHeight} · {inventory.BagWidth * inventory.BagHeight}칸" : "";
        unequip.interactable = bag != null;
        if (designCard)
        {
            capacity.text = inventory == null ? "" : $"{inventory.BagWidth}×{inventory.BagHeight}·{inventory.BagWidth * inventory.BagHeight}";
            return;
        }
        if (unequip.targetGraphic != null) unequip.targetGraphic.color = InventoryTheme.Button;
    }
}
