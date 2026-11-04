using UnityEngine;

public sealed class InventoryUI : MonoBehaviour
{
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private BagGridUI bagGrid;
    [SerializeField] private PouchSlotUI pouchSlot;
    [SerializeField] private AcornDisplayUI acornDisplay;
    private PlayerInventory subscribedInventory;

    public PlayerInventory Inventory => playerInventory;

    private void OnEnable()
    {
        subscribedInventory = playerInventory;
        if (subscribedInventory != null)
            subscribedInventory.OnInventoryChanged += Refresh;
        Refresh();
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
