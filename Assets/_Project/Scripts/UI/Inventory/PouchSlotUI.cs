using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class PouchSlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    [SerializeField] private Image background;
    [SerializeField] private Text itemLabel;
    [SerializeField] private Image itemIcon;
    [SerializeField] private Text statusLabel;
    [SerializeField] private RectTransform dropArea;
    [SerializeField] private Color emptyColor = new Color(1f, .97f, .87f);
    [SerializeField] private Color occupiedColor = new Color(.91f, .95f, .79f);

    public ItemData DisplayedItem { get; private set; }
    public string DisplayedName => itemLabel != null ? itemLabel.text : string.Empty;
    private BagGridUI owner;
    private CanvasGroup canvasGroup;
    private Text remainingUses;
    [SerializeField] private bool designCard;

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
        if (!designCard) InventoryTheme.ApplyBorder(background);
        if (background != null) background.color = hovering ?
            (designCard ? (valid ? occupiedColor : emptyColor) : valid ? InventoryTheme.ValidFill : InventoryTheme.InvalidFill) :
            (DisplayedItem != null ? occupiedColor : emptyColor);
        if (canvasGroup != null) canvasGroup.alpha = 1f;
        if (itemIcon != null) itemIcon.color = new Color(1, 1, 1, draggingOut ? .35f : 1f);
    }

    public void OnPointerClick(PointerEventData pointer)
    {
        if (pointer.button == PointerEventData.InputButton.Right && owner != null)
            owner.OpenPouchEquipmentMenu(pointer);
        else if (pointer.button == PointerEventData.InputButton.Left && pointer.clickCount == 2)
            owner?.EquipPouchItem();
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
            itemLabel.text = DisplayedItem != null ? BagSlotUI.ItemName(DisplayedItem) : "비어 있어요";
        if (itemIcon != null)
        {
            itemIcon.sprite = DisplayedItem != null ? DisplayedItem.icon : null;
            itemIcon.enabled = itemIcon.sprite != null;
            var rect = itemIcon.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0, -56);
            bool rotated = inventory != null && inventory.PouchPlacement.HasValue && inventory.PouchPlacement.Value.IsRotated;
            rect.sizeDelta = new Vector2(38, 38);
            if (designCard)
            {
                rect.anchoredPosition = new Vector2(0, -40);
                rect.sizeDelta = new Vector2(72, 72);
            }
            rect.localRotation = Quaternion.Euler(0, 0, rotated ? -90 : 0);
        }
        remainingUses = BagSlotUI.UpdateUsesBadge(remainingUses, transform, itemLabel != null ? itemLabel.font : null,
            inventory?.PouchPlacement?.RemainingUses ?? -1);
        if (remainingUses != null && itemIcon != null)
        {
            var rect = remainingUses.rectTransform;
            rect.anchorMin = rect.anchorMax = itemIcon.rectTransform.anchorMax;
            rect.anchoredPosition = itemIcon.rectTransform.anchoredPosition + itemIcon.rectTransform.sizeDelta * .5f;
        }
        if (statusLabel != null) statusLabel.text = DisplayedItem != null ? "1 / 1" : "0 / 1";
        if (designCard && statusLabel != null) statusLabel.text = DisplayedItem != null ? "1/1" : "0/1";
        PreviewDrop(false, false, false);
    }
}
