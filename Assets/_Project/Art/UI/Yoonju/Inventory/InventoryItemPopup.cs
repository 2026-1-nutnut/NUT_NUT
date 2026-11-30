using UnityEngine;
using UnityEngine.UI;

public sealed class InventoryItemPopup : MonoBehaviour
{
    public enum Action { ToPouch, Equip, BeginPlacement, DiscardStack }
    public Image icon;
    public Text title;
    public Text description;
    public Button[] actions;
    internal Button EquipButtonTemplate => actions != null && actions.Length > (int)Action.Equip
        ? actions[(int)Action.Equip]
        : null;
    private BagSlotUI source;
    private RectTransform Rect => (RectTransform)transform;

    private void Awake()
    {
        if (actions != null)
            foreach (var button in actions)
                if (button != null) button.gameObject.SetActive(false);
        foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;

        title.fontSize = 40;
        title.alignment = TextAnchor.MiddleLeft;
        title.color = new Color32(73, 48, 33, 255);
        description.fontSize = 30;
        description.alignment = TextAnchor.UpperLeft;
        description.color = new Color32(58, 40, 30, 255);
    }

    public void Open(BagSlotUI slot, string useHint)
    {
        if (slot.Item == null) return;
        source = slot;
        icon.sprite = slot.DisplayIcon;
        icon.enabled = icon.sprite != null;
        title.text = BagSlotUI.ItemName(slot.Item);
        if (slot.Item.category == ItemCategory.Interior) title.text += " · 인테리어";
        description.text = string.IsNullOrEmpty(useHint) ? slot.Item.description : slot.Item.description + "\n\n<b>" + useHint + "</b>";
        gameObject.SetActive(true);
        FitToText();
        transform.SetAsLastSibling();
    }

    private void FitToText()
    {
        var frame = (RectTransform)transform.parent;
        var tile = (RectTransform)source.transform;
        float width = Mathf.Min(555f, frame.rect.width);
        float titleLeft = icon.enabled ? 156f : 66f;
        icon.rectTransform.anchoredPosition = new Vector2(58f, -26f);
        icon.rectTransform.sizeDelta = new Vector2(83f, 72f);
        title.rectTransform.anchoredPosition = new Vector2(titleLeft, -24f);
        title.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, width - titleLeft - 32f), 78f);
        description.rectTransform.anchoredPosition = new Vector2(74f, -116f);
        description.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(1f, width - 114f));
        float bodyHeight = Mathf.Min(Mathf.Max(42f, description.preferredHeight), Mathf.Max(42f, frame.rect.height - 145f));
        description.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bodyHeight + 3f);
        Rect.sizeDelta = new Vector2(width, 144f + bodyHeight);

        var right = frame.InverseTransformPoint(tile.TransformPoint(new Vector3(tile.rect.xMax, tile.rect.yMax)));
        var left = frame.InverseTransformPoint(tile.TransformPoint(new Vector3(tile.rect.xMin, tile.rect.yMax)));
        float x = right.x + 8f;
        if (x + width > frame.rect.xMax) x = left.x - width - 8f;
        x = Mathf.Clamp(x - frame.rect.xMin, 0f, Mathf.Max(0f, frame.rect.width - width));
        float y = Mathf.Clamp(frame.rect.yMax - right.y, 0f, Mathf.Max(0f, frame.rect.height - Rect.sizeDelta.y));
        Rect.anchoredPosition = new Vector2(x, -y);
    }

    internal void ShowFeedback(BagSlotUI slot, string message)
    {
        if (slot != source || string.IsNullOrEmpty(message)) return;
        description.text = message;
        FitToText();
    }

    internal void Close(BagSlotUI slot)
    {
        if (source == slot) Close();
    }

    public void Close()
    {
        source = null;
        gameObject.SetActive(false);
    }
}

