using UnityEngine;
using UnityEngine.UI;

internal sealed class InventoryItemTooltip
{
    private const float Padding = 12f;
    private const float PointerOffset = 14f;
    private const float MaxWidth = 320f;

    private readonly RectTransform host;
    private readonly RectTransform card;
    private readonly Text title;
    private readonly Text attributes;
    private readonly Text description;
    private Camera eventCamera;

    public InventoryItemTooltip(RectTransform host, Font font)
    {
        this.host = host;
        var root = new GameObject("Inventory Item Tooltip", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        card = (RectTransform)root.transform;
        card.SetParent(host, false);
        card.anchorMin = card.anchorMax = host.pivot;
        card.pivot = new Vector2(0f, 1f);

        var background = root.GetComponent<Image>();
        background.color = new Color32(8, 8, 8, 226);
        background.raycastTarget = false;
        root.GetComponent<CanvasGroup>().blocksRaycasts = false;
        title = Label("Item Name", font, 20, new Color32(255, 247, 221, 255));
        attributes = Label("Item Attributes", font, 15, new Color32(214, 207, 190, 255));
        description = Label("Item Description", font, 16, Color.white);
        root.SetActive(false);
    }

    public void Show(ItemData item, int count, Vector2 screenPosition, Camera camera)
    {
        eventCamera = camera;
        title.text = count > 1 ? $"{BagSlotUI.ItemName(item)} ×{count}" : BagSlotUI.ItemName(item);
        attributes.text = $"{item.iconSize.x}×{item.iconSize.y} 칸 · 무게 {item.weight:0.##} · 기준가 {item.baseValue}";
        description.text = item.description;
        description.gameObject.SetActive(!string.IsNullOrWhiteSpace(description.text));

        card.SetAsLastSibling();
        card.gameObject.SetActive(true);
        card.sizeDelta = Vector2.zero;
        Move(screenPosition);
    }

    public void Hide() => card.gameObject.SetActive(false);

    public void Move(Vector2 screenPosition)
    {
        if (!card.gameObject.activeSelf) return;
        var area = Screen.safeArea;
        Vector2 lower = LocalPoint(area.min) + Vector2.one * 6f;
        Vector2 upper = LocalPoint(area.max) - Vector2.one * 6f;
        float width = Mathf.Min(MaxWidth, Mathf.Max(2f * Padding + 1f, upper.x - lower.x));
        if (!Mathf.Approximately(card.rect.width, width) || card.rect.height <= 0f)
            FitContent(width);

        Vector2 size = card.rect.size;
        Vector2 pointer = LocalPoint(screenPosition);
        float x = pointer.x + PointerOffset;
        if (x + size.x > upper.x) x = pointer.x - size.x - PointerOffset;
        float y = pointer.y - PointerOffset;
        if (y - size.y < lower.y) y = pointer.y + size.y + PointerOffset;
        card.anchoredPosition = new Vector2(
            Mathf.Clamp(x, lower.x, Mathf.Max(lower.x, upper.x - size.x)),
            Mathf.Clamp(y, Mathf.Min(upper.y, lower.y + size.y), upper.y));
    }

    private void FitContent(float width)
    {
        float innerWidth = width - 2f * Padding;
        float y = Place(title, innerWidth, Padding);
        y = Place(attributes, innerWidth, y + 4f);
        if (description.gameObject.activeSelf)
            y = Place(description, innerWidth, y + 8f);
        card.sizeDelta = new Vector2(width, y + Padding);
    }

    private Vector2 LocalPoint(Vector2 screenPosition)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(host, screenPosition, eventCamera, out Vector2 point);
        return point;
    }

    private Text Label(string name, Font font, int size, Color color)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(card, false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0f, 1f);
        label.font = font;
        label.fontSize = size;
        label.color = color;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        return label;
    }

    private static float Place(Text label, float width, float y)
    {
        var rect = label.rectTransform;
        rect.anchoredPosition = new Vector2(Padding, -y);
        rect.sizeDelta = new Vector2(width, 0f);
        float height = Mathf.Ceil(label.preferredHeight);
        rect.sizeDelta = new Vector2(width, height);
        return y + height;
    }
}
