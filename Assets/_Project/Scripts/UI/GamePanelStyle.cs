using UnityEngine;
using UnityEngine.UI;

// Shared artwork from the shop and inventory, used by the other in-game panels.
public sealed class GamePanelStyle : ScriptableObject
{
    [SerializeField] private Font body;
    [SerializeField] private Font heading;
    [SerializeField] private Sprite surface;
    [SerializeField] private Texture2D closeIcon;
    private static GamePanelStyle current;
    public static GamePanelStyle Current => current != null ? current : current = Resources.Load<GamePanelStyle>("GamePanelStyle");
    public Font Body => body;
    public Font Heading => heading;
    public Sprite Surface => surface;
    [SerializeField] private Sprite inventoryCell;
    [SerializeField] private Sprite inventoryCard;
    public Sprite InventoryCell => inventoryCell;
    public Sprite InventoryCard => inventoryCard;
    public static readonly Color Cream = new Color32(244, 223, 194, 255);
    public static readonly Color Tan = new Color32(218, 189, 161, 255);
    public static readonly Color Leather = new Color32(127, 85, 69, 255);
    public static readonly Color Walnut = new Color32(70, 51, 45, 255);
    public static readonly Color Ink = new Color32(78, 53, 46, 255);

    public void Paint(Image image, Color color)
    {
        image.sprite = surface;
        image.type = Image.Type.Sliced;
        image.color = color;
    }

    public void SetCloseIcon(Button button)
    {
        var hit = button.GetComponent<Image>();
        hit.color = Color.clear;
        foreach (var label in button.GetComponentsInChildren<Text>(true)) label.enabled = false;
        var icon = new GameObject("Close Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        icon.transform.SetParent(button.transform, false);
        icon.texture = closeIcon;
        icon.raycastTarget = false;
        icon.rectTransform.anchorMin = Vector2.zero;
        icon.rectTransform.anchorMax = Vector2.one;
        icon.rectTransform.offsetMin = icon.rectTransform.offsetMax = Vector2.zero;
        button.targetGraphic = icon;
    }
}
