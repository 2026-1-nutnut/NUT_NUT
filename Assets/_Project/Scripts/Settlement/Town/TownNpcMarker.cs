using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TownNpcMarker : MonoBehaviour
{
    internal static readonly Color32 ConversationColor = new Color32(255, 221, 0, 255);
    internal static readonly Color32 FeatureColor = new Color32(93, 194, 255, 255);

    private Transform anchor;
    private Vector3 offset;
    private Func<bool> isAvailable;
    private Canvas canvas;

    internal static void Create(Transform anchor, Color color, Func<bool> isAvailable)
    {
        if (anchor == null) return;

        var bounds = ModelBounds(anchor);
        float glyphHeight = Mathf.Clamp(bounds.size.y * 0.4f, 0.32f, 0.72f);
        Vector3 aboveHead = new Vector3(bounds.center.x, bounds.max.y + glyphHeight * 0.65f, bounds.center.z);
        var mark = CreateCanvas("TownNpcMarker", color, out var text);
        mark.transform.position = aboveHead;
        mark.transform.localScale = Vector3.one * WorldScale(text, glyphHeight);
        mark.transform.SetParent(anchor, true);

        var marker = mark.AddComponent<TownNpcMarker>();
        marker.anchor = anchor;
        marker.offset = aboveHead - anchor.position;
        marker.isAvailable = isAvailable;
        marker.canvas = mark.GetComponent<Canvas>();
        marker.canvas.enabled = false;
    }

    private void LateUpdate()
    {
        Camera camera = Camera.main;
        canvas.enabled = camera != null && !TownInputLock.IsLocked && isAvailable();
        if (!canvas.enabled) return;

        float bob = 0.06f * Mathf.Sin(2.4f * Time.time);
        transform.SetPositionAndRotation(anchor.position + offset + Vector3.up * bob, camera.transform.rotation);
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

    internal static GameObject CreateCanvas(string name, Color color, out Text text)
    {
        var mark = new GameObject(name, typeof(RectTransform), typeof(Canvas));
        mark.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)mark.transform).sizeDelta = new Vector2(100f, 140f);

        var textObject = new GameObject("Mark", typeof(RectTransform), typeof(Text), typeof(Outline));
        textObject.transform.SetParent(mark.transform, false);
        var textRect = (RectTransform)textObject.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;

        text = textObject.GetComponent<Text>();
        GamePanelStyle style = GamePanelStyle.Current;
        text.font = style != null && style.Heading != null ? style.Heading : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 120;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.color = color;
        text.text = "!";
        text.raycastTarget = false;

        var outline = textObject.GetComponent<Outline>();
        outline.effectColor = new Color(0.27f, 0.17f, 0.08f, 1f);
        outline.effectDistance = new Vector2(4f, -4f);
        return mark;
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
