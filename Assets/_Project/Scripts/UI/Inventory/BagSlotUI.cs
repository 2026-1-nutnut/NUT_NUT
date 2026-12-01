using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class BagSlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler,
    IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private Image background;
    [SerializeField] private Text itemLabel;
    [SerializeField] private Image itemIcon;
    [SerializeField] private Text footprintLabel;
    [SerializeField] private GameObject cellFrame;
    [SerializeField] private Color emptyColor = new Color(1f, 1f, 1f, 0f);

    public ItemData Item { get; private set; }
    public string DisplayedName => itemLabel != null ? itemLabel.text : string.Empty;
    public long PlacementId { get; private set; }
    private BagGridUI owner;
    private CanvasGroup canvasGroup;
    private Canvas floatingCanvas;
    private GraphicRaycaster floatingRaycaster;
    private Text stackLabel;
    private Text remainingUsesLabel;
    private RectTransform stackBadge;
    private InventoryCooldownRing cooldownRing;
    private Material regularIconMaterial;
    private bool showingCooldown;
    private static Material grayscaleIconMaterial;
    internal static Material GrayscaleIconMaterial
    {
        get
        {
            if (grayscaleIconMaterial == null)
            {
                var shader = Resources.Load<Shader>("NutNutInventoryGrayscale");
                if (shader != null) grayscaleIconMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            return grayscaleIconMaterial;
        }
    }
    [SerializeField] private Sprite designBagIcon;
    public Sprite DisplayIcon => itemIcon != null ? itemIcon.sprite : null;
    public int DisplayedStackCount { get; private set; } = 1;

    private void Update()
    {
        if (PlacementId <= 0 || owner == null || Item is not RaidUtilityItemData
                { kind: RaidUtilityItemData.UtilityKind.HideBox } box || box.reuseCooldown <= 0f)
            return;

        float remaining = owner.CooldownRemaining(PlacementId);
        SetCooldownVisible(remaining > 0f);
        if (showingCooldown) cooldownRing.SetProgress(remaining / box.reuseCooldown);
    }

    private void SetCooldownVisible(bool visible)
    {
        if (visible == showingCooldown || itemIcon == null) return;
        showingCooldown = visible;
        if (visible)
        {
            regularIconMaterial = itemIcon.material;
            itemIcon.material = GrayscaleIconMaterial != null ? GrayscaleIconMaterial : regularIconMaterial;
            if (cooldownRing == null)
            {
                var ring = new GameObject("Box cooldown", typeof(RectTransform), typeof(InventoryCooldownRing));
                ring.transform.SetParent(transform, false);
                cooldownRing = ring.GetComponent<InventoryCooldownRing>();
                cooldownRing.raycastTarget = false;
                var rect = cooldownRing.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(54f, 54f);
            }
        }
        else
        {
            itemIcon.material = regularIconMaterial;
        }
        cooldownRing.gameObject.SetActive(visible);
    }

    public void OnPointerEnter(PointerEventData pointer)
    {
        if (owner == null) return;
        owner.HoverItem(this);
        owner.ShowItemDetails(Item);
        if (!owner.IsDragging) SetHover(true);
    }
    public void OnPointerExit(PointerEventData pointer)
    {
        if (owner == null) return;
        owner.UnhoverItem(this);
        owner.ShowItemDetails(null);
        if (!owner.IsDragging) SetHover(false);
    }

    private void SetHover(bool hover)
    {
        if (designBagIcon != null) return;
        InventoryTheme.ApplyBorder(background);
        if (background != null && Item != null)
            background.color = hover ? InventoryTheme.ValidFill : InventoryTheme.Item;
    }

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

    public void OnPointerClick(PointerEventData pointer)
    {
        if (pointer.button == PointerEventData.InputButton.Right && owner != null)
            owner.OpenEquipmentMenu(PlacementId, pointer);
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
        SetCooldownVisible(false);
        ShowRemainingUses(-1);
        Item = item;
        SetHover(false);
        if (cellFrame != null) cellFrame.SetActive(false);
        if (background != null)
            background.color = designBagIcon != null ? Color.clear : item != null ? InventoryTheme.Item : emptyColor;
        if (itemLabel != null)
        {
            itemLabel.text = ItemName(item);
            itemLabel.enabled = item != null;
        }
        if (itemIcon != null)
        {
            itemIcon.sprite = item != null ? item.icon : null;
            if (designBagIcon != null && item != null && item.id == "bag_ordinary")
                itemIcon.sprite = designBagIcon;
            itemIcon.enabled = itemIcon.sprite != null;
        }
        if (footprintLabel != null)
        {
            footprintLabel.text = item != null ? $"{item.iconSize.x}x{item.iconSize.y}" : string.Empty;
            footprintLabel.enabled = item != null;
        }
        ShowStackCount(1);
    }

    internal void ShowRemainingUses(int remaining) => remainingUsesLabel = UpdateUsesBadge(remainingUsesLabel,
        transform, itemLabel != null ? itemLabel.font : null, remaining);

    internal static Text UpdateUsesBadge(Text label, Transform parent, Font font, int remaining)
    {
        if (label == null && remaining > 0)
        {
            label = new GameObject("Remaining Uses", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.sizeDelta = new Vector2(24f, 26f);
            rect.anchoredPosition = new Vector2(-4f, -3f);
            label.alignment = TextAnchor.MiddleRight;
            label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 17;
            label.fontStyle = FontStyle.Bold;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = Color.white;
            label.raycastTarget = false;
            var outline = label.GetComponent<Outline>();
            outline.effectColor = InventoryTheme.Ink;
            outline.effectDistance = new Vector2(1f, -1f);
        }
        if (label != null)
        {
            label.gameObject.SetActive(remaining > 0);
            label.text = remaining > 0 ? remaining.ToString() : string.Empty;
            label.transform.SetAsLastSibling();
        }
        return label;
    }

    internal void ShowQuickSelection(bool isSelected)
    {
        if (background == null) return;
        background.color = isSelected ? new Color32(255, 207, 97, 255) : InventoryTheme.Card;
        InventoryTheme.ApplyBorder(background);
        if (Item != null && DisplayIcon == null && itemLabel != null) itemLabel.enabled = true;
    }

    public void ShowStackCount(int count)
    {
        DisplayedStackCount = count;
        if (count > 1 && stackLabel == null)
        {
            var badge = new GameObject("StackCount", typeof(RectTransform));
            badge.transform.SetParent(transform, false);
            stackBadge = (RectTransform)badge.transform;
            stackBadge.anchorMin = stackBadge.anchorMax = stackBadge.pivot = new Vector2(1, 0);
            stackBadge.anchoredPosition = new Vector2(-2, 2);
            stackBadge.sizeDelta = new Vector2(12f, 14.4f);
            var label = new GameObject("Count", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(badge.transform, false);
            stackLabel = label.GetComponent<Text>();
            stackLabel.font = itemLabel != null ? itemLabel.font : footprintLabel.font;
            stackLabel.fontSize = 10;
            stackLabel.fontStyle = FontStyle.Bold;
            stackLabel.color = InventoryTheme.Ink;
            stackLabel.alignment = TextAnchor.MiddleCenter;
            stackLabel.verticalOverflow = VerticalWrapMode.Overflow;
            stackLabel.raycastTarget = false;
            var rect = stackLabel.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        if (stackLabel != null)
        {
            stackLabel.text = count.ToString();
            stackBadge.gameObject.SetActive(count > 1);
            stackBadge.SetAsLastSibling();
        }
        if (count > 1 && footprintLabel != null) footprintLabel.enabled = false;
    }

    // Cells retain occupancy data for queries; only the placement overlay draws
    // the item's name and icon, once across its complete rectangular footprint.
    public void ShowCell(ItemData item)
    {
        Show(item);
        if (background != null) background.color = designBagIcon == null ? InventoryTheme.Cell :
            item == null ? new Color32(154,113,91,255) : new Color32(246,180,56,255);
        if (cellFrame != null) cellFrame.SetActive(false);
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
        if (itemLabel != null) itemLabel.enabled = false;
        if (footprintLabel != null) footprintLabel.enabled = false;
        Vector2 available = new Vector2(Mathf.Max(1, rect.rect.width - 4),
            Mathf.Max(1, rect.rect.height - 4));
        if (designBagIcon != null && itemIcon.sprite == designBagIcon)
        {
            float fit = Mathf.Min(1f, available.x / 151f, available.y / 123f);
            available = new Vector2(151f, 123f) * fit;
        }
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(.5f, .5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = rotated ? new Vector2(available.y, available.x) : available;
        iconRect.localRotation = Quaternion.Euler(0, 0, rotated ? -90 : 0);
    }

    public void ShowDragPreview(bool valid)
    {
        if (background != null)
            background.color = designBagIcon != null ? Color.clear : valid ? InventoryTheme.ValidFill : InventoryTheme.InvalidFill;
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.alpha = 1f;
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
