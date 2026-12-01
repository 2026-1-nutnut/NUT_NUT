using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class FootwearEquipmentUI : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private ItemEquipment equipment;
    [SerializeField] private RectTransform dropArea;
    [SerializeField] private Image equippedIcon;
    [SerializeField] private Text equippedName;
    [SerializeField] private Text equippedEffect;
    [SerializeField] private Button unequipButton;
    [SerializeField] private Text statusLabel;
    private IInventory inventory;
    private ItemEquipment subscribedEquipment;
    private bool buttonsBound;
    [SerializeField] private bool designCard;
    public ItemEquipment Equipment => equipment;
    internal Button UnequipButton => unequipButton;
    private void OnEnable()
    {
        if (!buttonsBound) { unequipButton.onClick.AddListener(Unequip); buttonsBound = true; }
        InventoryProvider.OnCurrentChanged += BindInventory;
        BindInventory(InventoryProvider.Current);
    }
    private void OnDisable()
    {
        InventoryProvider.OnCurrentChanged -= BindInventory;
        if (inventory != null) inventory.OnInventoryChanged -= Refresh;
        inventory = null;
        if (subscribedEquipment != null) subscribedEquipment.OnEquipmentChanged -= Refresh;
        subscribedEquipment = null;
    }
    public void Bind(ItemEquipment target)
    {
        equipment = target;
        if (isActiveAndEnabled) BindEquipment();
        Refresh();
    }
    private void BindInventory(IInventory current)
    {
        if (inventory != null) inventory.OnInventoryChanged -= Refresh;
        var source = GetComponentInParent<InventoryUI>();
        inventory = source != null && source.Inventory != null ? source.Inventory : current;
        if (inventory != null) inventory.OnInventoryChanged += Refresh;
        BindEquipment();
        Refresh();
    }
    private void BindEquipment()
    {
        if (equipment == null) equipment = FindFirstObjectByType<ItemEquipment>();
        if (subscribedEquipment == equipment) return;
        if (subscribedEquipment != null) subscribedEquipment.OnEquipmentChanged -= Refresh;
        subscribedEquipment = equipment;
        if (subscribedEquipment != null) subscribedEquipment.OnEquipmentChanged += Refresh;
    }
    public bool Contains(Vector2 point, Camera camera) => isActiveAndEnabled && dropArea != null &&
        RectTransformUtility.RectangleContainsScreenPoint(dropArea, point, camera);
    internal bool IsFootwear(ItemData item)
    {
        if (equipment == null || item == null) return false;
        foreach (var profile in equipment.Profiles)
            if (profile != null && profile.item == item) return true;
        return false;
    }
    public bool CanEquip(ItemData item) => equipment != null && equipment.CanEquip(item);
    public string DropMessage(ItemData item)
    {
        if (equipment == null) return "지금은 신발을 착용할 수 없어요";
        if (!IsFootwear(item)) return "신발 아이템만 놓을 수 있어요";
        return CanEquip(item) ? "놓으면 신발 착용 · 효과 즉시 적용" : "신발을 교체할 공간이 부족해요";
    }
    public bool TryEquip(ItemData item, long? placementId = null)
    {
        bool success = equipment != null && equipment.TryEquip(item, placementId);
        Refresh();
        if (statusLabel != null) statusLabel.text = success ? "신발을 착용했어요" : DropMessage(item);
        return success;
    }
    public void Unequip()
    {
        if (equipment != null) equipment.Unequip();
        Refresh();
        if (statusLabel != null) statusLabel.text = equipment != null && equipment.Equipped != null
            ? "신발을 넣을 공간이 부족해요" : "신발을 벗었어요";
    }
    public void OnPointerClick(PointerEventData pointer)
    {
        if ((pointer.button == PointerEventData.InputButton.Right ||
             (pointer.button == PointerEventData.InputButton.Left && pointer.clickCount == 2)) &&
            equipment != null && equipment.Equipped != null)
            Unequip();
    }

    public void PreviewDrop(bool hover, ItemData item)
    {
        if (dropArea == null) return;
        var surface = dropArea.GetComponent<Image>();
        if (designCard) return;
        InventoryTheme.ApplyBorder(surface);
        if (surface != null) surface.color = hover ?
            (CanEquip(item) ? InventoryTheme.ValidFill : InventoryTheme.InvalidFill) : InventoryTheme.Shoes;
    }
    public void Refresh()
    {
        var current = equipment != null ? equipment.Equipped : null;
        var item = current != null ? current.item : null;
        if (equippedName != null) equippedName.text = item != null ? item.displayName : "미착용";
        if (equippedEffect != null) equippedEffect.text = current != null ? EffectText(current) : "기본 효과";
        if (equippedIcon != null) { equippedIcon.sprite = item != null ? item.icon : null; equippedIcon.enabled = equippedIcon.sprite != null; }
        if (unequipButton != null) unequipButton.interactable = equipment != null && equipment.CanUnequip;
        if (designCard) return;
        if (unequipButton != null && unequipButton.targetGraphic != null) unequipButton.targetGraphic.color =
            unequipButton.interactable ? InventoryTheme.Button : InventoryTheme.Card;
    }
    private static string EffectText(ItemEquipmentProfile profile)
    {
        if (profile.footstepClip != null && profile.speedMultiplier > 1f)
            return $"삑삑 소리\n속도 +{Mathf.RoundToInt((profile.speedMultiplier - 1f) * 100f)}%";
        if (profile.footstepClip != null) return "삑삑 소리";
        if (profile.movementNoiseMultiplier < 1f) return $"소음 −{Mathf.RoundToInt((1f-profile.movementNoiseMultiplier)*100f)}%";
        if (profile.speedMultiplier > 1f) return $"속도 +{Mathf.RoundToInt((profile.speedMultiplier-1f)*100f)}%";
        return "기본 효과";
    }
}
