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

        title.fontSize = 28;
        title.alignment = TextAnchor.UpperCenter;
        title.color = new Color32(127, 85, 69, 255);
        description.fontSize = 16;
        description.alignment = TextAnchor.UpperCenter;
        description.color = new Color32(78, 53, 46, 255);
        foreach (var label in new[] { title, description })
            if (label.font.lineHeight > 0) label.lineSpacing = 1.4f * label.font.fontSize / label.font.lineHeight;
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
        float width = Mathf.Min(455f, frame.rect.width);
        float center = width * (242f / 455f);
        icon.rectTransform.anchoredPosition = new Vector2(center - 72f, -34f);
        icon.rectTransform.sizeDelta = new Vector2(151f, 123f);
        float textWidth = Mathf.Min(158f, width - 42f);
        title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);
        description.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);
        float titleHeight = Mathf.Max(39.2f, title.preferredHeight);
        float titleTop = icon.enabled ? 183f : 34f;
        float bodyTop = titleTop + titleHeight + 12f;
        if (bodyTop + description.preferredHeight + 46f > 324f)
            description.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - 108f);
        float bodyHeight = Mathf.Max(22.4f, description.preferredHeight);
        title.rectTransform.anchoredPosition = new Vector2(center - textWidth / 2f, -titleTop);
        title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, titleHeight);
        description.rectTransform.anchoredPosition = new Vector2(center - description.rectTransform.rect.width / 2f, -bodyTop);
        description.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bodyHeight + 2f);
        Rect.sizeDelta = new Vector2(width, Mathf.Max(324f, bodyTop + bodyHeight + 46f));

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

