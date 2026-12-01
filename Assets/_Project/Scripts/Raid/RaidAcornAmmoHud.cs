using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class RaidAcornAmmoHud
{
    private readonly Canvas canvas;
    private readonly RectTransform tray;
    private readonly Image icon;
    private readonly Text label;
    private Vector2 lastAnchor = new Vector2(-1f, -1f);

    internal RaidAcornAmmoHud(Scene scene)
    {
        var root = new GameObject("Acorn Ammo HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(root, scene);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 12;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;

        var plate = new GameObject("Ammo Plate", typeof(RectTransform), typeof(Image));
        tray = plate.GetComponent<RectTransform>();
        tray.SetParent(root.transform, false);
        tray.pivot = new Vector2(1f, 0f);
        tray.anchoredPosition = new Vector2(-20f, 20f);
        tray.sizeDelta = new Vector2(115f, 46f);
        var background = plate.GetComponent<Image>();
        background.raycastTarget = false;
        background.color = new Color32(31, 22, 16, 225);

        var iconObject = new GameObject("Acorn Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(tray, false);
        icon = iconObject.GetComponent<Image>();
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        Place(icon.rectTransform, 24f, 30f, 32f);

        var countObject = new GameObject("Acorn Count", typeof(RectTransform), typeof(Text));
        countObject.transform.SetParent(tray, false);
        label = countObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 26;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = new Color32(255, 219, 154, 255);
        label.raycastTarget = false;
        Place(label.rectTransform, 77f, 67f, 38f);
        canvas.enabled = false;
    }

    internal void Show(Sprite sprite, int count)
    {
        if (canvas == null) return;
        canvas.enabled = count > 0;
        if (!canvas.enabled) return;
        icon.sprite = sprite;
        label.text = $"× {count}";
        UpdateSafeArea();
    }

    internal void UpdateSafeArea()
    {
        if (canvas == null || !canvas.enabled || Screen.width <= 0 || Screen.height <= 0) return;
        Rect safe = Screen.safeArea;
        var anchor = new Vector2(safe.xMax / Screen.width, safe.yMin / Screen.height);
        if (anchor == lastAnchor) return;
        tray.anchorMin = tray.anchorMax = lastAnchor = anchor;
        tray.anchoredPosition = new Vector2(-20f, 20f);
    }

    private static void Place(RectTransform rect, float x, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, 0f);
    }

    internal void Dispose()
    {
        if (canvas != null) Object.Destroy(canvas.gameObject);
    }
}
