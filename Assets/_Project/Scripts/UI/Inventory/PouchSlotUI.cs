using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class PouchSlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private Image background;
    [SerializeField] private Text itemLabel;
    [SerializeField] private Image itemIcon;
    [SerializeField] private Text statusLabel;
    [SerializeField] private RectTransform dropArea;
    [SerializeField] private Color emptyColor = new Color(0.055f, 0.055f, 0.052f);
    [SerializeField] private Color occupiedColor = new Color(0.19f, 0.13f, 0.12f);

    public ItemData DisplayedItem { get; private set; }
    public string DisplayedName => itemLabel != null ? itemLabel.text : string.Empty;
    private BagGridUI owner;
    private CanvasGroup canvasGroup;

    public void BindDrag(BagGridUI grid)
    {
        owner = grid;
        if (background != null) background.raycastTarget = true;
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    public bool Contains(Vector2 screenPoint, Camera camera) => RectTransformUtility.RectangleContainsScreenPoint(
        dropArea != null ? dropArea : (RectTransform)transform, screenPoint, camera);

    public Vector2 GrabFraction(Vector2 screenPoint, Camera camera)
    {
        var rect = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, camera, out Vector2 local);
        return new Vector2(Mathf.Clamp01((local.x - rect.rect.xMin) / rect.rect.width),
            Mathf.Clamp01((rect.rect.yMax - local.y) / rect.rect.height));
    }

    public void PreviewDrop(bool hovering, bool valid, bool draggingOut)
    {
        if (background != null) background.color = hovering ?
            (valid ? new Color(.18f, .29f, .18f) : new Color(.38f, .12f, .10f)) :
            (DisplayedItem != null ? occupiedColor : emptyColor);
        if (canvasGroup != null) canvasGroup.alpha = draggingOut ? .35f : 1f;
    }

    public void OnBeginDrag(PointerEventData pointer)
    {
        if (pointer.button == PointerEventData.InputButton.Left && DisplayedItem != null && owner != null)
            owner.BeginPouchDrag(pointer);
    }

    public void OnDrag(PointerEventData pointer)
    {
        if (pointer.button == PointerEventData.InputButton.Left && owner != null) owner.DragItem(pointer);
    }

    public void OnEndDrag(PointerEventData pointer)
    {
        if (pointer.button == PointerEventData.InputButton.Left && owner != null) owner.EndItemDrag(pointer);
    }

    public void Refresh(PlayerInventory inventory)
    {
        DisplayedItem = inventory != null ? inventory.GetPouch() : null;
        if (background != null)
            background.color = DisplayedItem != null ? occupiedColor : emptyColor;
        if (itemLabel != null)
            itemLabel.text = DisplayedItem != null ? BagSlotUI.ItemName(DisplayedItem) : "EMPTY";
        if (itemIcon != null)
        {
            itemIcon.sprite = DisplayedItem != null ? DisplayedItem.icon : null;
            itemIcon.enabled = itemIcon.sprite != null;
            var rect = itemIcon.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0, 10);
            bool rotated = inventory != null && inventory.PouchPlacement.HasValue && inventory.PouchPlacement.Value.IsRotated;
            rect.sizeDelta = rotated ? new Vector2(90, 110) : new Vector2(110, 90);
            rect.localRotation = Quaternion.Euler(0, 0, rotated ? -90 : 0);
        }
        if (statusLabel != null) statusLabel.text = DisplayedItem != null ? "1 / 1" : "0 / 1";
        PreviewDrop(false, false, false);
    }
}
