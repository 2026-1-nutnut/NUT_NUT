using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class FootwearEquipmentUIBuilder_TEMP
{
    private static readonly Color Ink = new Color(0.28f, 0.29f, 0.21f);
    private static readonly Color Mint = new Color(0.75f, 0.86f, 0.72f);
    private const string PanelName = "FootwearEquipmentPanel";

    // Parent is the full-screen InventoryUI visual object hidden by InventoryToggle.
    public static FootwearEquipmentUI Create(Transform parent, ItemEquipment equipment, Font font)
    {
        var existing = parent.Find(PanelName);
        if (existing != null)
        {
            var existingUI = existing.GetComponent<FootwearEquipmentUI>();
            existingUI.Bind(equipment);
            return existingUI;
        }
        ShiftMainFrame(parent, "InventoryFrame_TEMP");
        ShiftMainFrame(parent, "CozyShadow_TEMP");
        var rounded = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Prefabs/UI/Art/CozyRound_TEMP.png");
        var card = Rect(PanelName, parent, Vector2.zero, new Vector2(260, 584));
        card.anchorMin = card.anchorMax = card.pivot = Vector2.one * 0.5f;
        card.anchoredPosition = new Vector2(479, 0);
        card.gameObject.SetActive(false);
        Background(card, new Color(1f, 0.98f, 0.89f), rounded);
        TextAt("Heading", card, "신발 장비", font, 25, 20, 24, 220, 34);
        TextAt("Slot heading", card, "착용 슬롯", font, 16, 20, 65, 220, 24);

        var slot = Rect("Footwear Slot", card, new Vector2(18, 97), new Vector2(224, 146));
        Background(slot, Mint, rounded);
        var icon = Rect("Equipped Icon", slot, new Vector2(14, 16), new Vector2(42, 42)).gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var equippedName = TextAt("Equipped Name", slot, "맨발", font, 21, 66, 13, 148, 30);
        var effect = TextAt("Equipped Effect", slot, "이동속도와 발소리가 기본 상태예요.", font, 15, 14, 58, 196, 43);
        var unequip = ButtonAt("Unequip", slot, "신발 벗기", font, 14, 105, 196, 30, rounded);

        TextAt("Owned heading", card, "보유한 신발", font, 19, 20, 263, 220, 28);
        var optionsRoot = Rect("Owned Footwear", card, new Vector2(18, 303), new Vector2(224, 234));
        var layout = optionsRoot.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        var empty = TextAt("Empty State", card, "신발을 주우면\n여기서 착용할 수 있어요.", font, 17, 22, 327, 216, 80);
        empty.alignment = TextAnchor.MiddleCenter;
        var status = TextAt("Status", card, "가방 속 신발을 착용해요.", font, 14, 20, 549, 220, 24);
        var ui = card.gameObject.AddComponent<FootwearEquipmentUI>();
        var serialized = new SerializedObject(ui);
        serialized.FindProperty("equipment").objectReferenceValue = equipment;
        serialized.FindProperty("equippedIcon").objectReferenceValue = icon;
        serialized.FindProperty("equippedName").objectReferenceValue = equippedName;
        serialized.FindProperty("equippedEffect").objectReferenceValue = effect;
        serialized.FindProperty("unequipButton").objectReferenceValue = unequip;
        serialized.FindProperty("emptyLabel").objectReferenceValue = empty;
        serialized.FindProperty("statusLabel").objectReferenceValue = status;
        var profiles = AssetDatabase.FindAssets("t:ItemEquipmentProfile")
            .Select(guid => AssetDatabase.LoadAssetAtPath<ItemEquipmentProfile>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(profile => profile != null && profile.item != null && profile.item.category == ItemCategory.Gear)
            .GroupBy(profile => profile.item).Select(group => group.First()).OrderBy(profile => profile.item.id).ToArray();
        var options = serialized.FindProperty("options");
        options.arraySize = profiles.Length;
        for (int index = 0; index < profiles.Length; index++)
        {
            var profile = profiles[index];
            var row = Rect("Option " + profile.item.id, optionsRoot, Vector2.zero, new Vector2(224, 72));
            Background(row, new Color(0.94f, 0.91f, 0.79f), rounded);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 72;
            var name = TextAt("Name", row, profile.item.displayName, font, 17, 10, 7, 144, 24);
            var detail = TextAt("Effect", row, "", font, 14, 10, 33, 144, 32);
            var button = ButtonAt("Equip", row, "착용", font, 164, 21, 52, 31, rounded);
            var option = options.GetArrayElementAtIndex(index);
            option.FindPropertyRelative("root").objectReferenceValue = row.gameObject;
            option.FindPropertyRelative("profile").objectReferenceValue = profile;
            option.FindPropertyRelative("nameLabel").objectReferenceValue = name;
            option.FindPropertyRelative("effectLabel").objectReferenceValue = detail;
            option.FindPropertyRelative("equipButton").objectReferenceValue = button;
            option.FindPropertyRelative("buttonLabel").objectReferenceValue = button.GetComponentInChildren<Text>();
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        card.gameObject.SetActive(true);
        return ui;
    }

    private static void ShiftMainFrame(Transform parent, string name)
    {
        var child = parent.Find(name) as RectTransform;
        if (child == null) return;
        child.anchoredPosition = new Vector2(-139, child.anchoredPosition.y);
        PrefabUtility.RecordPrefabInstancePropertyModifications(child);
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
