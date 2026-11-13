using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public sealed class ItemWorkshopCamera_TEMP : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private float minZoom = 2.5f;
    [SerializeField] private float maxZoom = 7f;
    private Camera view;
    private Vector3 overviewPosition;
    private InventoryToggle inventoryToggle;

    private void Awake()
    {
        view = GetComponent<Camera>();
        overviewPosition = transform.position;
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
    }

    private void LateUpdate()
    {
        if (Mouse.current == null || player == null) return;
        if (inventoryToggle != null && inventoryToggle.IsVisible) return;
        var pointer = Mouse.current.position.ReadValue();
        var hud = new Rect(16, 16, 260, Mathf.Min(Screen.height - 32, 340));
        if (hud.Contains(new Vector2(pointer.x, Screen.height - pointer.y))) return;
        float scroll = Mouse.current.scroll.ReadValue().y;
        view.orthographicSize = Mathf.Clamp(view.orthographicSize - scroll * 0.004f, minZoom, maxZoom);
        float closeUp = Mathf.InverseLerp(maxZoom, minZoom, view.orthographicSize);
        var playerView = player.position - transform.forward * 16f;
        transform.position = Vector3.Lerp(overviewPosition, playerView, closeUp);
    }
}
