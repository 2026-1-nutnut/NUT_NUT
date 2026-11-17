using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class BagSlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private Image background;
    [SerializeField] private Text itemLabel;
    [SerializeField] private Image itemIcon;
    [SerializeField] private Text footprintLabel;
    [SerializeField] private GameObject cellFrame;
    [SerializeField] private Color emptyColor = new Color(1f, 1f, 1f, 0f);
    [SerializeField] private Color occupiedColor = new Color(.83f, .93f, .84f);

    public ItemData Item { get; private set; }
    public string DisplayedName => itemLabel != null ? itemLabel.text : string.Empty;
    public long PlacementId { get; private set; }
    private BagGridUI owner;
    private CanvasGroup canvasGroup;
    private Canvas floatingCanvas;
    private GraphicRaycaster floatingRaycaster;
    private Text stackLabel;
    public int DisplayedStackCount { get; private set; } = 1;

    public void BindPlacement(BagGridUI grid, long placementId)
    {
        owner = grid;
        PlacementId = placementId;
        if (background != null) background.raycastTarget = grid != null;
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.blocksRaycasts = true;
        canvasGroup.alpha = 1;
        SetFloating(false);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && owner != null)
            owner.BeginItemDrag(this, eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && owner != null) owner.DragItem(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && owner != null) owner.EndItemDrag(eventData);
    }

    public void Show(ItemData item)
    {
        Item = item;
        if (cellFrame != null) cellFrame.SetActive(false);
        if (background != null)
            background.color = item != null ? occupiedColor : emptyColor;
        if (itemLabel != null)
        {
            itemLabel.text = ItemName(item);
            itemLabel.enabled = item != null;
        }
        if (itemIcon != null)
        {
            itemIcon.sprite = item != null ? item.icon : null;
            itemIcon.enabled = itemIcon.sprite != null;
        }
        if (footprintLabel != null)
        {
            footprintLabel.text = item != null ? $"{item.iconSize.x}x{item.iconSize.y}" : string.Empty;
            footprintLabel.enabled = item != null;
        }
        ShowStackCount(1);
    }

    public void ShowStackCount(int count)
    {
        DisplayedStackCount = count;
        if (count > 1 && stackLabel == null)
        {
            var label = new GameObject("StackCount", typeof(RectTransform), typeof(Text), typeof(Outline));
            label.transform.SetParent(transform, false);
            stackLabel = label.GetComponent<Text>();
            stackLabel.font = itemLabel != null ? itemLabel.font : footprintLabel.font;
            stackLabel.fontSize = 12;
            stackLabel.fontStyle = FontStyle.Bold;
            stackLabel.color = Color.white;
            stackLabel.alignment = TextAnchor.LowerRight;
            stackLabel.raycastTarget = false;
            var rect = stackLabel.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-3, 2);
            rect.sizeDelta = new Vector2(24, 16);
            label.GetComponent<Outline>().effectColor = new Color(0.15f, 0.22f, 0.12f, 1);
        }
        if (stackLabel != null)
        {
            stackLabel.text = count.ToString();
            stackLabel.gameObject.SetActive(count > 1);
            stackLabel.transform.SetAsLastSibling();
        }
        if (count > 1 && footprintLabel != null) footprintLabel.enabled = false;
    }

    // Cells retain occupancy data for queries; only the placement overlay draws
    // the item's name and icon, once across its complete rectangular footprint.
    public void ShowCell(ItemData item)
    {
        Show(item);
        if (background != null) background.color = emptyColor;
        if (cellFrame != null) cellFrame.SetActive(true);
        if (itemLabel != null) itemLabel.enabled = false;
        if (itemIcon != null) itemIcon.enabled = false;
        if (footprintLabel != null) footprintLabel.enabled = false;
    }

    public void ShowFootprint(Vector2Int size)
    {
        if (footprintLabel != null) footprintLabel.text = $"{size.x}x{size.y}";
    }

    public void ShowOrientation(bool rotated)
    {
        if (itemIcon == null) return;
        var rect = (RectTransform)transform;
        var iconRect = itemIcon.rectTransform;
        float compactScale = Mathf.Clamp01(Mathf.Min(rect.rect.width, rect.rect.height) / 84f);
        if (compactScale < 1f)
        {
            FitCompactLabel(itemLabel, true, 18f * compactScale, compactScale);
            FitCompactLabel(footprintLabel, false, 14f * compactScale, compactScale);
        }
        Vector2 available = new Vector2(Mathf.Max(1, rect.rect.width - 12 * compactScale),
            Mathf.Max(1, rect.rect.height - 42 * compactScale));
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(.5f, .5f);
        iconRect.anchoredPosition = new Vector2(0, -3 * compactScale);
        iconRect.sizeDelta = rotated ? new Vector2(available.y, available.x) : available;
        iconRect.localRotation = Quaternion.Euler(0, 0, rotated ? -90 : 0);
    }

    private static void FitCompactLabel(Text label, bool top, float height, float scale)
    {
        if (label == null) return;
        var rect = label.rectTransform;
        rect.anchorMin = new Vector2(0, top ? 1 : 0);
        rect.anchorMax = new Vector2(1, top ? 1 : 0);
        rect.pivot = new Vector2(.5f, top ? 1 : 0);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(-4 * scale, height);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 6;
        label.resizeTextMaxSize = Mathf.Max(6, Mathf.RoundToInt(14 * scale));
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
    }

    public void ShowDragPreview(bool valid)
    {
        if (background != null) background.color = valid ? occupiedColor : new Color(1f, .78f, .73f);
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.alpha = .94f;
        }
    }

    public void SetFloating(bool floating)
    {
        if (floating)
        {
            var parentCanvas = transform.parent.GetComponentInParent<Canvas>();
            if (floatingCanvas == null) floatingCanvas = gameObject.AddComponent<Canvas>();
            if (floatingRaycaster == null) floatingRaycaster = gameObject.AddComponent<GraphicRaycaster>();
            floatingCanvas.enabled = true;
            floatingCanvas.overrideSorting = true;
            floatingCanvas.sortingOrder = parentCanvas != null ? parentCanvas.rootCanvas.sortingOrder + 10 : 60;
            floatingRaycaster.enabled = false;
        }
        else if (floatingCanvas != null)
        {
            // A disabled nested Canvas leaves its graphics at depth -1 and
            // unclickable. Keep it rendered and restore its own raycaster.
            floatingCanvas.overrideSorting = false;
            floatingCanvas.enabled = true;
            if (floatingRaycaster != null) floatingRaycaster.enabled = true;
        }
    }

    public static string ItemName(ItemData item) => item == null ? string.Empty :
        string.IsNullOrWhiteSpace(item.displayName) ? item.name : item.displayName;
}
