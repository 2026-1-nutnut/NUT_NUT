using UnityEngine;
using UnityEngine.UI;

// Vector geometry keeps the aperture round and the marks sharp at any Game view size.
internal sealed class RaidAcornScope : MaskableGraphic
{
    private static readonly Color32 Darkness = new Color32(12, 10, 8, 250);
    private static readonly Color32 Bronze = new Color32(169, 107, 60, 255);
    private static readonly Color32 Amber = new Color32(255, 209, 132, 247);
    private static readonly Color32 Ink = new Color32(28, 18, 13, 235);
    private const int Segments = 96;
    private CanvasGroup visibility;
    private GameObject scopeLabels;
    private Text ammo;
    private Image ammoIcon;
    private float hitUntil;
    private float hitOpacity;
    private int displayedAmmo = -1;
    private bool letterbox;

    internal static RaidAcornScope Create(Transform parent)
    {
        var overlay = new GameObject("Acorn Scope Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(CanvasGroup));
        overlay.transform.SetParent(parent, false);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Keep the raid clock and equipped slots readable over the dark outer mask.
        canvas.sortingOrder = 5;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = new GameObject("Lens and Reticle", typeof(RectTransform), typeof(CanvasRenderer), typeof(RaidAcornScope));
        root.transform.SetParent(overlay.transform, false);
        var scope = root.GetComponent<RaidAcornScope>();
        scope.rectTransform.anchorMin = Vector2.zero;
        scope.rectTransform.anchorMax = Vector2.one;
        scope.rectTransform.offsetMin = scope.rectTransform.offsetMax = Vector2.zero;
        scope.raycastTarget = false;
        scope.visibility = overlay.GetComponent<CanvasGroup>();
        scope.visibility.blocksRaycasts = false;
        scope.visibility.interactable = false;
        scope.visibility.alpha = 0f;

        scope.scopeLabels = new GameObject("Scope Labels", typeof(RectTransform));
        var labels = (RectTransform)scope.scopeLabels.transform;
        labels.SetParent(root.transform, false);
        labels.anchorMin = Vector2.zero;
        labels.anchorMax = Vector2.one;
        labels.offsetMin = labels.offsetMax = Vector2.zero;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var count = AddText(labels, "Ammo Count", font, 29, TextAnchor.MiddleRight);
        Anchor(count.rectTransform, Vector2.one, new Vector2(-43f, -43f), new Vector2(60f, 44f));
        count.fontStyle = FontStyle.Bold;
        scope.ammo = count;
        var icon = new GameObject("Acorn Icon", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(labels, false);
        scope.ammoIcon = icon.GetComponent<Image>();
        scope.ammoIcon.preserveAspect = true;
        scope.ammoIcon.raycastTarget = false;
        Anchor(scope.ammoIcon.rectTransform, Vector2.one, new Vector2(-98f, -43f), new Vector2(34f, 34f));

        Text hint = AddText(labels, "Aim Controls", font, 16, TextAnchor.MiddleCenter);
        hint.text = "좌클릭  발사     ·     우클릭  유지";
        Anchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(360f, 24f));
        overlay.SetActive(false);
        return scope;
    }

    private static Text AddText(Transform parent, string label, Font font, int size, TextAnchor alignment)
    {
        var node = new GameObject(label, typeof(RectTransform), typeof(Text));
        node.transform.SetParent(parent, false);
        var text = node.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Amber;
        text.raycastTarget = false;
        return text;
    }

    private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    internal void SetIcon(Sprite icon) => ammoIcon.sprite = icon;
    internal void ConfirmHit() => hitUntil = Time.unscaledTime + 0.27f;

    internal void Show(float opacity, int remaining, bool cinematic = false)
    {
        if (letterbox != cinematic)
        {
            letterbox = cinematic;
            scopeLabels.SetActive(!cinematic);
            SetVerticesDirty();
        }
        bool shown = cinematic || opacity > 0.01f;
        if (visibility.gameObject.activeSelf != shown) visibility.gameObject.SetActive(shown);
        if (!shown) return;
        visibility.alpha = cinematic ? 1f : Mathf.SmoothStep(0f, 1f, opacity);
        if (cinematic) return;
        if (displayedAmmo != remaining)
        {
            displayedAmmo = remaining;
            ammo.text = remaining.ToString("00");
            ammo.color = remaining > 0 ? Amber : new Color32(230, 135, 91, 255);
        }
        float hit = Mathf.Clamp01((hitUntil - Time.unscaledTime) * 6f);
        if (Mathf.Approximately(hit, hitOpacity)) return;
        hitOpacity = hit;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        Vector2 extent = rect.size * 0.5f;
        if (letterbox)
        {
            float edgeHeight = extent.y * 0.86f;
            var black = new Color32(8, 6, 5, 255);
            Block(mesh, rect.center, -extent.x, -extent.y, extent.x, -edgeHeight, black);
            Block(mesh, rect.center, -extent.x, edgeHeight, extent.x, extent.y, black);
            return;
        }
        float half = Mathf.Min(extent.x, extent.y);
        if (half <= 0f) return;
        Vector2 center = rect.center;
        float radius = half * 0.86f;
        float pixel = Mathf.Max(1f, half * 0.003f);

        Block(mesh, center, -extent.x, -extent.y, -half, extent.y, Darkness);
        Block(mesh, center, half, -extent.y, extent.x, extent.y, Darkness);
        Block(mesh, center, -half, -extent.y, half, -half, Darkness);
        Block(mesh, center, -half, half, half, extent.y, Darkness);
        Color32 clear = new Color32(42, 27, 19, 0);
        Color32 edge = new Color32(28, 17, 11, 103);
        for (int i = 0; i < Segments; i++)
        {
            Vector2 a = Direction(i * Mathf.PI * 2f / Segments);
            Vector2 b = Direction((i + 1) * Mathf.PI * 2f / Segments);
            Band(mesh, center, a, b, radius * 0.77f, radius, clear, edge);
            Band(mesh, center, a, b, radius, radius + 1.4f * pixel, edge, Bronze);
            Band(mesh, center, a, b, radius + 1.4f * pixel, radius + 5f * pixel, Bronze, Ink);
            Band(mesh, center, a, b, radius + 5f * pixel, radius + 7f * pixel, Ink, Bronze);
            Quad(mesh, center + a * (radius + 7f * pixel), center + b * (radius + 7f * pixel),
                center + b * SquareRadius(b, half), center + a * SquareRadius(a, half), Darkness, Darkness);
        }

        for (int i = 0; i < 4; i++)
        {
            Vector2 axis = Direction(i * Mathf.PI * 0.5f);
            Vector2 side = new Vector2(-axis.y, axis.x);
            Vector2 start = center + axis * (radius * 0.066f);
            Vector2 end = center + axis * (radius * 0.26f);
            Stroke(mesh, start, end, 3.4f * pixel, Ink);
            Stroke(mesh, start, end, 1.15f * pixel, Amber);
            for (int tick = 1; tick <= 3; tick++)
            {
                Vector2 mark = Vector2.Lerp(start, end, tick * 0.25f);
                float tickWidth = radius * (tick == 2 ? 0.024f : 0.014f);
                Stroke(mesh, mark - side * tickWidth, mark + side * tickWidth, 1.1f * pixel, Amber);
            }
        }
        Block(mesh, center, -2.2f * pixel, -2.2f * pixel, 2.2f * pixel, 2.2f * pixel, Ink);
        Block(mesh, center, -pixel, -pixel, pixel, pixel, Amber);

        if (hitOpacity <= 0f) return;
        var hitColor = new Color32(255, 237, 174, (byte)(255f * hitOpacity));
        for (int i = 0; i < 4; i++)
        {
            Vector2 diagonal = Direction(Mathf.PI * (0.25f + i * 0.5f));
            Stroke(mesh, center + diagonal * (radius * 0.036f), center + diagonal * (radius * 0.11f),
                pixel * 2.4f, hitColor);
        }
    }

    private static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    private static float SquareRadius(Vector2 direction, float half) =>
        half / Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));

    private static void Band(VertexHelper mesh, Vector2 center, Vector2 a, Vector2 b,
        float inner, float outer, Color32 inside, Color32 outside) =>
        Quad(mesh, center + a * inner, center + b * inner, center + b * outer,
            center + a * outer, inside, outside);

    private static void Stroke(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color32 color)
    {
        Vector2 direction = (end - start).normalized;
        Vector2 side = new Vector2(-direction.y, direction.x) * (width * 0.5f);
        Quad(mesh, start - side, start + side, end + side, end - side, color, color);
    }

    private static void Block(VertexHelper mesh, Vector2 center, float left, float bottom,
        float right, float top, Color32 color)
    {
        if (right <= left || top <= bottom) return;
        Quad(mesh, center + new Vector2(left, bottom), center + new Vector2(left, top),
            center + new Vector2(right, top), center + new Vector2(right, bottom), color, color);
    }

    private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Color32 first, Color32 second)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(a, first, Vector2.zero);
        mesh.AddVert(b, first, Vector2.zero);
        mesh.AddVert(c, second, Vector2.zero);
        mesh.AddVert(d, second, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
}
