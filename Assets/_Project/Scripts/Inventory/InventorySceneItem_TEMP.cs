using UnityEngine;

// Sandbox-only world representation. Production pickup remains the Raid owner's task.
public sealed class InventorySceneItem_TEMP : MonoBehaviour
{
    [SerializeField] private ItemData item;

    public ItemData Item => item;
    public bool IsCollected { get; private set; }

    public bool TryCollect(PlayerInventory inventory)
    {
        if (IsCollected || !gameObject.activeInHierarchy || inventory == null || item == null || !inventory.TryAdd(item))
            return false;
        IsCollected = true;
        gameObject.SetActive(false);
        return true;
    }

    public void ResetItem()
    {
        IsCollected = false;
        gameObject.SetActive(true);
    }
}
