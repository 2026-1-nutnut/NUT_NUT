using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public sealed class ItemWorkshopCamera_TEMP : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private float minZoom = 2.5f;
    [SerializeField] private float maxZoom = 7f;
    [SerializeField] private float perspectiveDistance = 8.5f;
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
        if (player == null) return;
        if (TitleMenu_TEMP.IsVisible || SettingsController.IsOpen) return;
        if (inventoryToggle != null && inventoryToggle.IsVisible) return;
        var pointer = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        var hud = new Rect(16, 16, 260, Mathf.Min(Screen.height - 32, 340));
        bool overHud = hud.Contains(new Vector2(pointer.x, Screen.height - pointer.y));
        float scroll = Mouse.current != null && !overHud ? Mouse.current.scroll.ReadValue().y * GameSettings.MouseSensitivity : 0f;
        if (view.orthographic)
        {
            view.orthographicSize = Mathf.Clamp(view.orthographicSize - scroll * 0.004f, minZoom, maxZoom);
            float closeUp = Mathf.InverseLerp(maxZoom, minZoom, view.orthographicSize);
            var playerView = player.position - transform.forward * 16f;
            transform.position = Vector3.Lerp(overviewPosition, playerView, closeUp);
            return;
        }

        perspectiveDistance = Mathf.Clamp(perspectiveDistance - scroll * 0.012f, minZoom, maxZoom);
        var focus = player.position + new Vector3(1.2f, 0.65f, 1.6f);
        var destination = focus - transform.forward * perspectiveDistance;
        transform.position = Vector3.Lerp(transform.position, destination, 1f - Mathf.Exp(-8f * Time.deltaTime));
    }
}
