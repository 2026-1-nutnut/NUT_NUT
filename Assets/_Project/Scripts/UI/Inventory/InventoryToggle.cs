using UnityEngine;
using UnityEngine.InputSystem;

// Keep this controller active; only the referenced visual panel is hidden.
public sealed class InventoryToggle : MonoBehaviour
{
    [SerializeField] private GameObject inventoryPanel;
    public bool IsVisible => inventoryPanel != null && inventoryPanel.activeSelf;

    private void Awake()
    {
        if (inventoryPanel != null)
            inventoryPanel.SetActive(false);
    }

    private void Update()
    {
        if (TitleMenu_TEMP.IsVisible || SettingsController.IsOpen || TitleScreenFade.IsActive) return;

        // TODO: use the shared Inventory InputAction after SM approves its binding.
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (IsVisible && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (!DebugPanel_TEMP.BlocksEscape) Close();
            return;
        }
        if (keyboard.iKey.wasPressedThisFrame)
            Toggle();
    }

    public void Toggle()
    {
        if (IsVisible) Close();
        else if (inventoryPanel != null) inventoryPanel.SetActive(true);
    }

    public void Close()
    {
        if (inventoryPanel == null) return;
        // Cancel while the panel is active so the view returns to its source
        // before OnDisable hides it. The placement itself is never moved.
        foreach (var grid in inventoryPanel.GetComponentsInChildren<BagGridUI>(true))
            grid.CancelDrag();
        inventoryPanel.SetActive(false);
    }
}
