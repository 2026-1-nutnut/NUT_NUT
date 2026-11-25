using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class InventoryItemPopup : MonoBehaviour
{
    public enum Action { ToPouch, Equip, BeginPlacement, DiscardStack }
    public Image icon;
    public Text title;
    public Text description;
    public Button[] actions;
    private BagGridUI grid;
    private BagSlotUI source;
    private float lastInside;
    private RectTransform Rect => (RectTransform)transform;

    private void Awake()
    {
        for (int i = 0; i < actions.Length; i++)
        {
            int action = i;
            actions[i].onClick.AddListener(() => Choose(action));
        }
    }

    public void Open(BagGridUI owner, BagSlotUI slot)
    {
        if (slot.Item == null) return;
        grid = owner;
        source = slot;
        var frame = (RectTransform)transform.parent;
        var tile = (RectTransform)slot.transform;
        var point = frame.InverseTransformPoint(tile.TransformPoint(new Vector3(tile.rect.xMax, tile.rect.yMax)));
        float x = Mathf.Clamp(point.x - frame.rect.xMin - 9f, 0f, frame.rect.width - Rect.sizeDelta.x);
        // Frame 2 places the arrow beside a 164px-high (two-cell) item.
        float arrowOffset = 36f + (tile.rect.height - 164f) * .5f;
        float y = Mathf.Clamp(frame.rect.yMax - point.y + arrowOffset, 0f, frame.rect.height - Rect.sizeDelta.y);
        Rect.anchoredPosition = new Vector2(x, -y);
        icon.sprite = slot.DisplayIcon;
        icon.enabled = icon.sprite != null;
        title.text = BagSlotUI.ItemName(slot.Item);
        description.text = slot.Item.description;
        lastInside = Time.unscaledTime;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    private void Update()
    {
        if (source == null || !source.isActiveAndEnabled || grid.IsDragging || Mouse.current == null) { Close(); return; }
        var point = Mouse.current.position.ReadValue();
        if (RectTransformUtility.RectangleContainsScreenPoint(Rect, point) ||
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)source.transform, point))
            lastInside = Time.unscaledTime;
        else if (Time.unscaledTime - lastInside > .22f) Close();
    }

    private void Choose(int action)
    {
        var target = source;
        var owner = grid;
        if (target == null || owner == null) { Close(); return; }
        string failure = owner.UsePopupAction(target, (Action)action);
        if (failure == null) Close();
        else description.text = failure;
    }

    public void Close()
    {
        source = null;
        gameObject.SetActive(false);
    }
}

