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
        if (Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame)
            Toggle();
    }

    public void Toggle()
    {
        if (inventoryPanel != null)
            inventoryPanel.SetActive(!inventoryPanel.activeSelf);
    }
}
