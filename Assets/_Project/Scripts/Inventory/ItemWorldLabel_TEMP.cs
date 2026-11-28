using UnityEngine;

[RequireComponent(typeof(WorldItem))]
public sealed class ItemWorldLabel_TEMP : MonoBehaviour
{
    [SerializeField] private Font font;
    [SerializeField] private Vector3 offset = new Vector3(0f, 1.65f, 0f);
    private WorldItem worldItem;
    private InventoryToggle inventoryToggle;
    private GUIStyle style;

    private void Awake()
    {
        worldItem = GetComponent<WorldItem>();
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
    }

    private void OnGUI()
    {
        if (TitleMenu_TEMP.IsVisible || SettingsController.IsOpen) return;
        var camera = Camera.main;
        if (camera == null || worldItem == null || worldItem.Item == null) return;
        if (inventoryToggle != null && inventoryToggle.IsVisible) return;
        var pile = GetComponentInParent<ItemPickupPile_TEMP>();
        var droppedStack = GetComponentInParent<DroppedItemStack>();
        string quantity = string.Empty;
        if (droppedStack != null) quantity = $" × {droppedStack.Remaining}";
        else if (pile != null) quantity = $" × {pile.Remaining}";
        Draw(camera, transform.position + offset, worldItem.Item.displayName + quantity, font, ref style);
    }

    internal static void Draw(Camera camera, Vector3 anchor, string label, Font font, ref GUIStyle style)
    {
        var point = camera.WorldToScreenPoint(anchor);
        if (point.z <= 0f) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.font = font;
            style.fontSize = 16;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = new Color(0.23f, 0.19f, 0.14f);
        }
        var content = new GUIContent(label);
        var size = style.CalcSize(content) + new Vector2(16f, 8f);
        var area = new Rect(point.x - size.x * 0.5f, Screen.height - point.y - size.y, size.x, size.y);
        if (area.xMin < 6f || area.xMax > Screen.width - 6f || area.yMin < 6f || area.yMax > Screen.height - 6f) return;
        var previousColor = GUI.color;
        GUI.color = new Color(1f, 0.97f, 0.87f, 0.94f);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = previousColor;
        GUI.Label(area, content, style);
    }
}
