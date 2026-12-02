using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// A minimal click-to-collect driver for the inventory sandbox, without a player
// controller or a dependency on another owner's unfinished pickup system.
public sealed class InventoryLoadTest_TEMP : MonoBehaviour
{
    [SerializeField] private Camera sceneCamera;
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private InventoryToggle inventoryToggle;
    [SerializeField] private InventorySceneItem_TEMP[] items;
    [SerializeField] private Text statusLabel;
    [SerializeField] private Canvas testHud;
    [SerializeField] private BagData starterBag;
    [SerializeField] private BagData mediumBag;
    [SerializeField] private BagData largeBag;

    public bool LastBagChangeSucceeded { get; private set; }
    public BagData LastRequestedBag { get; private set; }

    public PlayerInventory Inventory => inventory;
    public string Status => statusLabel != null ? statusLabel.text : string.Empty;

    private void Start() => SetStatus("클릭으로 담기   ·   I 가방   ·   1/2/3 가방 교체   ·   R 처음부터");

    private void Update()
    {
        if (SettingsController.IsOpen) return;
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.digit1Key.wasPressedThisFrame) EquipBag(starterBag);
            if (keyboard.digit2Key.wasPressedThisFrame) EquipBag(mediumBag);
            if (keyboard.digit3Key.wasPressedThisFrame) EquipBag(largeBag);
        }
        if (testHud != null) testHud.enabled = inventoryToggle == null || !inventoryToggle.IsVisible;
        if ((inventoryToggle == null || !inventoryToggle.IsVisible) &&
            Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            ResetItems();
        if (inventoryToggle != null && inventoryToggle.IsVisible)
            return;
        if (sceneCamera == null || Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;
        Ray ray = sceneCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            var item = hit.collider.GetComponentInParent<InventorySceneItem_TEMP>();
            if (item != null) TryCollect(item);
        }
    }

    private void EquipBag(BagData bag)
    {
        LastRequestedBag = bag;
        LastBagChangeSucceeded = inventory != null && inventory.TryEquipBag(bag);
        string result = LastBagChangeSucceeded ? $"{bag.displayName} ({inventory.BagWidth}×{inventory.BagHeight})" : "교체 거부 · 새 가방 밖에 물건이 있어요";
        SetStatus($"{result}   ·   1/2/3 가방 교체   ·   I 가방");
        Debug.Log($"[InventoryLoadTest_TEMP] BAG {(LastBagChangeSucceeded ? "EQUIPPED" : "REJECTED")} {bag?.id}", this);
    }

    public bool TryCollect(InventorySceneItem_TEMP item)
    {
        // Only the explicitly placed samples belong to this driver.
        if (items == null || System.Array.IndexOf(items, item) < 0 || item == null || item.IsCollected)
            return false;
        bool success = item.TryCollect(inventory);
        string name = BagSlotUI.ItemName(item.Item);
        SetStatus(success ? $"{name}을(를) 담았어요!   [ I ] 가방   ·   [ R ] 처음부터" :
            "가방이 꽉 찼어요. 자리를 비워 주세요!   [ I ] 가방");
        Debug.Log($"[InventoryLoadTest_TEMP] {(success ? "LOADED" : "REJECTED")} {item.name}: {name}", this);
        return success;
    }

    [ContextMenu("TEMP/Reset Placed Items")]
    public void ResetItems()
    {
        if (!Application.isPlaying || items == null) return;
        bool keptEquippedBag = false;
        foreach (InventorySceneItem_TEMP item in items)
        {
            if (item == null) continue;
            if (item.IsCollected && inventory != null && !inventory.Remove(item.Item))
            {
                if (ReferenceEquals(inventory.GetPouch(), item.Item)) inventory.ClearPouch();
                if (inventory.CurrentBag != null && inventory.CurrentBag.item == item.Item)
                {
                    keptEquippedBag = true;
                    continue;
                }
            }
            item.ResetItem();
        }
        SetStatus(keptEquippedBag ? "착용 중인 가방은 유지했어요.   [ I ] 가방" :
            "다시 모아 볼까요? 물건을 클릭해 주세요.   [ I ] 가방");
    }

    private void SetStatus(string text)
    {
        if (statusLabel != null) statusLabel.text = text;
    }
}
