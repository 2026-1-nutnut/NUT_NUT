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
        // TODO: use the shared Inventory InputAction after SM approves its binding.
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (IsVisible && keyboard.escapeKey.wasPressedThisFrame)
        {
            inventoryPanel.SetActive(false);
            return;
        }
        if (keyboard.iKey.wasPressedThisFrame)
            Toggle();
    }

    public void Toggle()
    {
        if (inventoryPanel != null)
            inventoryPanel.SetActive(!inventoryPanel.activeSelf);
    }
}
