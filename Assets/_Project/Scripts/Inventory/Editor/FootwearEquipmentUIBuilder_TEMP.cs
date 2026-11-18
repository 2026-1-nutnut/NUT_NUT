using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class FootwearEquipmentUIBuilder_TEMP
{
    private static readonly Color Ink = InventoryTheme.Ink;
    private static readonly Color Mint = InventoryTheme.Button;
    private const string PanelName = "FootwearEquipmentPanel";

    // Fallback for workshop scene setup; the prefab normally supplies this slot.
    public static FootwearEquipmentUI Create(Transform parent, ItemEquipment equipment, Font font)
    {
        font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Prefabs/UI/Art/Fonts/NotoSansCJKkr-Regular.otf") ?? font;
        var rounded = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Prefabs/UI/Art/CozyRound_TEMP.png");
        var existing = parent.GetComponentInChildren<FootwearEquipmentUI>(true);
        if (existing != null) { existing.Bind(equipment); return existing; }
        var frame = parent.Find("InventoryFrame_TEMP");
        if (frame != null) parent = frame;
        var card = Rect(PanelName, parent, new Vector2(272,92), new Vector2(112,156));
        Background(card, InventoryTheme.Shoes, rounded);
        TextAt("Heading",card,"착용한 신발",font,18,4,6,104,26);
        var icon = Rect("EquippedIcon",card,new Vector2(32,32),new Vector2(48,48)).gameObject.AddComponent<Image>();
        icon.preserveAspect = true; icon.raycastTarget = false;
        var name = TextAt("EquippedName",card,"미착용",font,18,4,82,104,26);
        var effect = TextAt("Effect",card,"기본 효과",font,16,4,108,104,24);
        var button = ButtonAt("Unequip",card,"벗기",font,36,132,40,24,rounded);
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
        InventoryTheme.ApplyBorder(image);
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
        InventoryTheme.ApplyBorder(button.targetGraphic);
        var text = TextAt("Caption", rect, caption, font, 15, 0, 0, width, height);
        text.alignment = TextAnchor.MiddleCenter;
        return button;
    }
}
