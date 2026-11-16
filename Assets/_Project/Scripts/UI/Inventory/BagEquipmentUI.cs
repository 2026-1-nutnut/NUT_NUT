using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class BagEquipmentUI : MonoBehaviour
{
    [Serializable]
    private sealed class BagOption
    {
        public BagData bag;
        public Button button;
        public Text caption;
    }

    [SerializeField] private Image equippedIcon;
    [SerializeField] private Text equippedName;
    [SerializeField] private Text capacity;
    [SerializeField] private Text status;
    [SerializeField] private Button unequip;
    [SerializeField] private BagOption[] options;
    private PlayerInventory inventory;
    private bool bound;

    public PlayerInventory Inventory => inventory;

    private void OnEnable()
    {
        if (!bound)
        {
            foreach (var option in options)
            {
                var row = option;
                row.button.onClick.AddListener(() => Equip(row.bag));
            }
            unequip.onClick.AddListener(Unequip);
            bound = true;
        }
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
        if (inventory != null)
        {
            inventory.OnInventoryChanged += Refresh;
            inventory.OnBagChanged += BagChanged;
        }
        Refresh();
    }

    private void BagChanged(BagData bag) => Refresh();

    public bool Equip(BagData bag)
    {
        bool success = inventory != null && inventory.TryEquipBag(bag);
        Refresh();
        status.text = success ? "가방을 착용했어요." :
            inventory != null && inventory.OwnsBag(bag) ? "새 가방 밖의 물건을 먼저 옮겨 주세요." : "보유한 가방을 선택해 주세요.";
        return success;
    }

    private void Unequip()
    {
        bool success = inventory != null && inventory.TryUnequipBag();
        Refresh();
        status.text = success ? "가방을 벗었어요." : "기본 수납 밖의 물건을 먼저 옮겨 주세요.";
    }

    public void Refresh()
    {
        var bag = inventory != null ? inventory.CurrentBag : null;
        equippedIcon.sprite = bag != null ? bag.icon : null;
        equippedIcon.enabled = equippedIcon.sprite != null;
        equippedName.text = bag != null ? bag.displayName : "가방 미착용";
        capacity.text = inventory != null ? $"{inventory.BagWidth} × {inventory.BagHeight}   ·   {inventory.BagWidth * inventory.BagHeight}칸" : "";
        unequip.interactable = bag != null;
        foreach (var option in options)
        {
            bool owned = inventory != null && inventory.OwnsBag(option.bag);
            bool worn = bag == option.bag;
            option.button.interactable = owned && !worn;
            option.caption.text = worn ? "착용 중" : owned ? "착용" : "미보유";
        }
    }
}
