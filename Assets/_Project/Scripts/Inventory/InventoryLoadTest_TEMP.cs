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

    public PlayerInventory Inventory => inventory;
    public string Status => statusLabel != null ? statusLabel.text : string.Empty;

    private void Start() => SetStatus("물건을 클릭하면 가방에 쏙!   [ I ] 가방   ·   [ R ] 처음부터");

    private void Update()
    {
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
        foreach (InventorySceneItem_TEMP item in items)
        {
            if (item == null) continue;
            if (item.IsCollected && inventory != null && !inventory.Remove(item.Item) &&
                ReferenceEquals(inventory.GetPouch(), item.Item)) inventory.ClearPouch();
            item.ResetItem();
        }
        SetStatus("다시 모아 볼까요? 물건을 클릭해 주세요.   [ I ] 가방");
    }

    private void SetStatus(string text)
    {
        if (statusLabel != null) statusLabel.text = text;
    }
}
