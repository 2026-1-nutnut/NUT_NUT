using UnityEngine;

public sealed class InventoryUI : MonoBehaviour
{
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private BagGridUI bagGrid;
    [SerializeField] private PouchSlotUI pouchSlot;
    [SerializeField] private AcornDisplayUI acornDisplay;
    [SerializeField] private Vector2 preferredPanelSize = new Vector2(1550f, 616f);
    private PlayerInventory subscribedInventory;

    public PlayerInventory Inventory => playerInventory;

    private void OnEnable()
    {
        FitToScreen();
        subscribedInventory = playerInventory;
        if (subscribedInventory != null)
            subscribedInventory.OnInventoryChanged += Refresh;
        Refresh();
    }

    private void OnRectTransformDimensionsChange() => FitToScreen();

    private void FitToScreen()
    {
        var available = transform.parent as RectTransform;
        if (available == null) return;
        // Keep the ten-column grid and equipment card inside smaller game views.
        float scale = Mathf.Min(1f, available.rect.width / Mathf.Max(1f, preferredPanelSize.x),
            available.rect.height / Mathf.Max(1f, preferredPanelSize.y));
        transform.localScale = Vector3.one * scale;
    }

    private void OnDisable()
    {
        if (subscribedInventory != null)
            subscribedInventory.OnInventoryChanged -= Refresh;
        subscribedInventory = null;
    }

    public void Refresh()
    {
        if (bagGrid != null)
            bagGrid.Refresh(playerInventory);
        if (pouchSlot != null)
            pouchSlot.Refresh(playerInventory);
        if (acornDisplay != null)
            acornDisplay.Refresh(playerInventory);
    }
}
