using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TownNpcMarker : MonoBehaviour
{
    private const float NameplateScale = 0.0055f;
    private static readonly Vector2 NameplateSize = new Vector2(300f, 92f);
    private static readonly Color32 NameplateYellow = new Color32(255, 221, 0, 255);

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

        var name = AddText(plate.transform, "Name", displayName, style != null ? style.Heading : null,
            32, NameplateYellow, 2.5f);
        name.rectTransform.offsetMin = new Vector2(12f, 40f);
        name.rectTransform.offsetMax = new Vector2(-12f, -3f);

        var activityLabel = AddText(plate.transform, "Activity", $"[{activity}]", style != null ? style.Body : null,
            24, NameplateYellow, 2.5f);
        activityLabel.rectTransform.offsetMin = new Vector2(12f, 5f);
        activityLabel.rectTransform.offsetMax = new Vector2(-12f, -42f);
        return plate;
    }

    internal static GameObject CreateTutorialMark(Color color, out Text text)
    {
        var mark = CreateWorldCanvas("TutorialLandlordMark", new Vector2(100f, 140f));
        GamePanelStyle style = GamePanelStyle.Current;
        text = AddText(mark.transform, "Mark", "!", style != null ? style.Heading : null, 120, color, 4f);
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return mark;
    }

    private static GameObject CreateWorldCanvas(string objectName, Vector2 size)
    {
        var root = new GameObject(objectName, typeof(RectTransform), typeof(Canvas));
        root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)root.transform).sizeDelta = size;
        return root;
    }

    private static Text AddText(Transform parent, string objectName, string content, Font font, int size,
        Color color, float outlineWidth)
    {
        var text = new GameObject(objectName, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        var rect = text.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.text = content;
        text.raycastTarget = false;

        var outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.27f, 0.17f, 0.08f, 1f);
        outline.effectDistance = new Vector2(outlineWidth, -outlineWidth);
        return text;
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
