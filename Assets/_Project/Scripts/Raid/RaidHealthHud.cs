using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class RaidHealthHud
{
    private readonly Canvas canvas;
    private readonly RectTransform row;
    private readonly Image[] hearts;
    private static readonly Color EmptyColor = new Color32(75, 65, 70, 175);

    internal RaidHealthHud(Scene scene, int capacity)
    {
        var root = new GameObject("Raid Health HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(root, scene);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 12;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;

        row = (RectTransform)new GameObject("Hearts", typeof(RectTransform)).transform;
        row.SetParent(root.transform, false);
        row.pivot = new Vector2(1f, 0f);
        // The ammo plate occupies the first 66 units above the safe-area edge.
        row.anchoredPosition = new Vector2(-20f, 72f);
        const float size = 48f;
        row.sizeDelta = new Vector2(size * capacity, size);
        var sprite = Resources.Load<Sprite>("RaidHealthHeart");
        hearts = new Image[capacity];
        for (int i = 0; i < capacity; i++)
        {
            var heart = new GameObject($"Heart {i + 1}", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = heart.rectTransform;
            rect.SetParent(row, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(i * size, 0f);
            heart.sprite = sprite;
            heart.preserveAspect = true;
            heart.raycastTarget = false;
            hearts[i] = heart;
        }
    }

    internal void Show(int remaining)
    {
        canvas.enabled = true;
        for (int i = 0; i < hearts.Length; i++)
            hearts[i].color = i < remaining ? Color.white : EmptyColor;
        UpdateSafeArea();
    }

    internal void UpdateSafeArea()
    {
        if (Screen.width <= 0 || Screen.height <= 0) return;
        var safe = Screen.safeArea;
        var anchor = new Vector2(safe.xMax / Screen.width, safe.yMin / Screen.height);
        if (row.anchorMin != anchor || row.anchorMax != anchor)
            row.anchorMin = row.anchorMax = anchor;
    }

    internal void Hide()
    {
        if (canvas != null) canvas.enabled = false;
    }
    internal void Dispose()
    {
        if (canvas != null) Object.Destroy(canvas.gameObject);
    }
}
