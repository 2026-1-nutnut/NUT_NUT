using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TownNpcMarker : MonoBehaviour
{
    private const float NameplateScale = 0.0055f;
    private static readonly Vector2 NameplateSize = new Vector2(300f, 92f);

    private Transform anchor;
    private Vector3 offset;
    private Func<bool> isAvailable;
    private Canvas canvas;

    internal static void Create(Transform anchor, string displayName, string activity, Func<bool> isAvailable)
    {
        if (anchor == null || string.IsNullOrWhiteSpace(displayName)) return;

        var bounds = ModelBounds(anchor);
        float height = bounds.max.y + 0.14f + NameplateSize.y * NameplateScale * 0.5f;
        Vector3 aboveHead = new Vector3(bounds.center.x, height, bounds.center.z);
        var nameplate = CreateNameplate(displayName, activity);
        nameplate.transform.position = aboveHead;
        nameplate.transform.localScale = Vector3.one * NameplateScale;
        nameplate.transform.SetParent(anchor, true);

        var marker = nameplate.AddComponent<TownNpcMarker>();
        marker.anchor = anchor;
        marker.offset = aboveHead - anchor.position;
        marker.isAvailable = isAvailable;
        marker.canvas = nameplate.GetComponent<Canvas>();
        marker.canvas.enabled = false;
    }

    private void LateUpdate()
    {
        Camera camera = Camera.main;
        canvas.enabled = camera != null && !TownTutorialDay1.InProgress &&
            !TownInputLock.IsLocked && isAvailable();
        if (!canvas.enabled) return;

        transform.SetPositionAndRotation(anchor.position + offset, camera.transform.rotation);
    }

    internal static Bounds ModelBounds(Transform anchor)
    {
        var bounds = new Bounds(anchor.position + Vector3.up * 0.9f, Vector3.up * 1.8f);
        bool measured = false;
        foreach (var renderer in anchor.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
            if (measured) bounds.Encapsulate(renderer.bounds);
            else bounds = renderer.bounds;
            measured = true;
        }
        return bounds;
    }

    private static GameObject CreateNameplate(string displayName, string activity)
    {
        var plate = CreateWorldCanvas("TownNpcNameplate", NameplateSize);
        GamePanelStyle style = GamePanelStyle.Current;
        var border = AddPanel(plate.transform, "Border", style, GamePanelStyle.Walnut, 0f);
        var face = AddPanel(border, "Background", style, GamePanelStyle.Cream, 3f);

        var name = AddText(face, "Name", displayName, style != null ? style.Heading : null, 32, GamePanelStyle.Ink);
        name.rectTransform.offsetMin = new Vector2(12f, 40f);
        name.rectTransform.offsetMax = new Vector2(-12f, -3f);

        var activityLabel = AddText(face, "Activity", activity, style != null ? style.Body : null, 24, GamePanelStyle.Leather);
        activityLabel.rectTransform.offsetMin = new Vector2(12f, 5f);
        activityLabel.rectTransform.offsetMax = new Vector2(-12f, -42f);
        return plate;
    }

    private static RectTransform AddPanel(Transform parent, string objectName, GamePanelStyle style, Color color, float inset)
    {
        var panel = new GameObject(objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        StretchToParent(panel.rectTransform, parent, inset);
        panel.raycastTarget = false;
        if (style != null && style.Surface != null) style.Paint(panel, color);
        else panel.color = color;
        return panel.rectTransform;
    }

    internal static GameObject CreateTutorialMark(Color color, out Text text)
    {
        var mark = CreateWorldCanvas("TutorialLandlordMark", new Vector2(100f, 140f));
        GamePanelStyle style = GamePanelStyle.Current;
        text = AddText(mark.transform, "Mark", "!", style != null ? style.Heading : null, 120, color);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        var outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.27f, 0.17f, 0.08f, 1f);
        outline.effectDistance = new Vector2(4f, -4f);
        return mark;
    }

    private static GameObject CreateWorldCanvas(string objectName, Vector2 size)
    {
        var root = new GameObject(objectName, typeof(RectTransform), typeof(Canvas));
        root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)root.transform).sizeDelta = size;
        return root;
    }

    private static Text AddText(Transform parent, string objectName, string content, Font font, int size, Color color)
    {
        var text = new GameObject(objectName, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        StretchToParent(text.rectTransform, parent, 0f);
        text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.text = content;
        text.raycastTarget = false;
        return text;
    }

    private static void StretchToParent(RectTransform rect, Transform parent, float inset)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = -rect.offsetMin;
    }

    internal static float WorldScale(Text text, float worldHeight)
    {
        float glyphHeight = text.fontSize * 0.75f;
        Font font = text.font;
        if (font != null)
        {
            font.RequestCharactersInTexture("!", text.fontSize, FontStyle.Normal);
            if (font.GetCharacterInfo('!', out CharacterInfo info, text.fontSize, FontStyle.Normal) && info.glyphHeight > 0)
                glyphHeight = info.glyphHeight;
        }
        return worldHeight / glyphHeight;
    }
}
