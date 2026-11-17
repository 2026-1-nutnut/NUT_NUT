using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class FootwearEquipmentUIBuilder_TEMP
{
    private static readonly Color Ink = new Color(0.28f, 0.29f, 0.21f);
    private static readonly Color Mint = new Color(0.75f, 0.86f, 0.72f);
    private const string PanelName = "FootwearEquipmentPanel";

    // Fallback for workshop scene setup; the prefab normally supplies this slot.
    public static FootwearEquipmentUI Create(Transform parent, ItemEquipment equipment, Font font)
    {
        var existing = parent.GetComponentInChildren<FootwearEquipmentUI>(true);
        if (existing != null) { existing.Bind(equipment); return existing; }
        var frame = parent.Find("InventoryFrame_TEMP");
        if (frame != null) parent = frame;
        var card = Rect(PanelName, parent, new Vector2(272,92), new Vector2(112,156));
        Background(card, new Color(.105f,.13f,.14f), null);
        card.gameObject.AddComponent<Outline>().effectColor = new Color(.27f,.32f,.32f);
        TextAt("Heading",card,"착용한 신발",font,12,4,10,104,18);
        var icon = Rect("EquippedIcon",card,new Vector2(30,34),new Vector2(52,52)).gameObject.AddComponent<Image>();
        icon.preserveAspect = true; icon.raycastTarget = false;
        var name = TextAt("EquippedName",card,"미착용",font,11,4,93,104,18);
        var effect = TextAt("Effect",card,"기본 이동 효과",font,9,4,113,104,20);
        var button = ButtonAt("Unequip",card,"벗기",font,36,136,40,18,null);
        var ui = card.gameObject.AddComponent<FootwearEquipmentUI>();
        var settings = new SerializedObject(ui);
        settings.FindProperty("equipment").objectReferenceValue = equipment;
        settings.FindProperty("dropArea").objectReferenceValue = card;
        settings.FindProperty("equippedIcon").objectReferenceValue = icon;
        settings.FindProperty("equippedName").objectReferenceValue = name;
        settings.FindProperty("equippedEffect").objectReferenceValue = effect;
        settings.FindProperty("unequipButton").objectReferenceValue = button;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return ui;
    }

    internal static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(position.x, -position.y);
        rect.sizeDelta = size;
        return rect;
    }

    internal static void Background(RectTransform rect, Color color, Sprite rounded)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.sprite = rounded;
        image.type = Image.Type.Sliced;
    }

    internal static Text TextAt(string name, Transform parent, string value, Font font, int size, float x, float y, float width, float height)
    {
        var label = Rect(name, parent, new Vector2(x, y), new Vector2(width, height)).gameObject.AddComponent<Text>();
        label.text = value;
        label.font = font;
        label.fontSize = size;
        label.color = Ink;
        label.alignment = TextAnchor.UpperLeft;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    internal static Button ButtonAt(string name, Transform parent, string caption, Font font, float x, float y, float width, float height, Sprite rounded)
    {
        var rect = Rect(name, parent, new Vector2(x, y), new Vector2(width, height));
        Background(rect, Mint, rounded);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        var text = TextAt("Caption", rect, caption, font, 15, 0, 0, width, height);
        text.alignment = TextAnchor.MiddleCenter;
        return button;
    }
}
