using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class FootwearEquipmentUI : MonoBehaviour
{
    [Serializable]
    private sealed class FootwearOption
    {
        public GameObject root;
        public ItemEquipmentProfile profile;
        public Text nameLabel;
        public Text effectLabel;
        public Button equipButton;
        public Text buttonLabel;
    }

    [SerializeField] private ItemEquipment equipment;
    [SerializeField] private Image equippedIcon;
    [SerializeField] private Text equippedName;
    [SerializeField] private Text equippedEffect;
    [SerializeField] private Button unequipButton;
    [SerializeField] private Text emptyLabel;
    [SerializeField] private Text statusLabel;
    [SerializeField] private FootwearOption[] options;
    private IInventory inventory;
    private ItemEquipment subscribedEquipment;
    private bool buttonsBound;

    public ItemEquipment Equipment => equipment;

    private void OnEnable()
    {
        BindButtons();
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
        inventory = current;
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

    private void BindButtons()
    {
        if (buttonsBound) return;
        if (unequipButton != null) unequipButton.onClick.AddListener(Unequip);
        if (options != null)
        {
            foreach (var option in options)
            {
                var row = option;
                if (row?.equipButton != null)
                    row.equipButton.onClick.AddListener(() => TryEquip(row.profile != null ? row.profile.item : null));
            }
        }
        buttonsBound = true;
    }

    private bool Owns(ItemData item)
    {
        if (inventory == null || item == null) return false;
        if (inventory.GetPouch() == item) return true;
        foreach (var owned in inventory.GetItems())
            if (owned == item) return true;
        return false;
    }

    private bool Supports(ItemEquipmentProfile profile)
    {
        if (equipment == null || profile == null || profile.item == null) return false;
        foreach (var available in equipment.Profiles)
            if (available != null && available.item == profile.item) return true;
        return false;
    }

    public bool TryEquip(ItemData item)
    {
        bool success = equipment != null && equipment.TryEquip(item);
        Refresh();
        if (statusLabel != null)
            statusLabel.text = success ? "신발을 착용했어요." : "가방이나 볼주머니의 신발을 선택해 주세요.";
        return success;
    }

    public void Unequip()
    {
        if (equipment != null) equipment.Unequip();
        Refresh();
        if (statusLabel != null) statusLabel.text = "신발을 벗었어요.";
    }

    public void Refresh()
    {
        var current = equipment != null ? equipment.Equipped : null;
        var item = current != null ? current.item : null;
        if (equippedName != null) equippedName.text = item != null ? item.displayName : "맨발";
        if (equippedEffect != null) equippedEffect.text = current != null ? EffectText(current) : "이동속도와 발소리가 기본 상태예요.";
        if (equippedIcon != null)
        {
            equippedIcon.sprite = item != null ? item.icon : null;
            equippedIcon.enabled = equippedIcon.sprite != null;
        }
        if (unequipButton != null) unequipButton.interactable = current != null;
        int ownedCount = 0;
        if (options != null)
        {
            foreach (var option in options)
            {
                if (option == null) continue;
                var profile = option.profile;
                bool owned = Supports(profile) && Owns(profile.item);
                if (option.root != null) option.root.SetActive(owned);
                if (!owned) continue;
                ownedCount++;
                bool worn = item == profile.item;
                if (option.nameLabel != null) option.nameLabel.text = profile.item.displayName;
                if (option.effectLabel != null) option.effectLabel.text = EffectText(profile);
                if (option.equipButton != null) option.equipButton.interactable = !worn;
                if (option.buttonLabel != null) option.buttonLabel.text = worn ? "착용 중" : "착용";
            }
        }
        if (emptyLabel != null) emptyLabel.gameObject.SetActive(ownedCount == 0);
        if (statusLabel != null)
            statusLabel.text = equipment != null ? "가방 속 신발을 착용해요." : "장비 연결을 기다리고 있어요.";
    }

    private static string EffectText(ItemEquipmentProfile profile)
    {
        if (profile.footstepClip != null) return "걸을 때마다 삑삑 소리";
        if (profile.movementNoiseMultiplier < 1f)
            return $"이동 소음 {Mathf.RoundToInt((1f - profile.movementNoiseMultiplier) * 100f)}% 감소";
        if (profile.speedMultiplier > 1f)
            return $"이동속도 {Mathf.RoundToInt((profile.speedMultiplier - 1f) * 100f)}% 증가";
        return "기본 이동속도와 발소리";
    }
}
