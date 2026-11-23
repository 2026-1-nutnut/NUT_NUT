using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class RaidCountdownHud : MonoBehaviour
{
    private const int DurationSeconds = 5 * 60;
    private const int WarningSeconds = 30;
    private static readonly Color WarningColor = new Color(1f, 0.78f, 0.44f);

    private Canvas canvas;
    private Text clock;
    private RectTransform panel;
    private double deadline;
    private bool running;
    private int displayedSeconds = -1;
    private float topInset = -1f;

    private void Awake()
    {
        var hud = new GameObject("Raid Countdown Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        hud.transform.SetParent(transform, false);
        canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvas.enabled = false;

        var scaler = hud.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var background = new GameObject("Timer Plate", typeof(RectTransform), typeof(Image));
        panel = background.GetComponent<RectTransform>();
        panel.SetParent(hud.transform, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 1f);
        panel.sizeDelta = new Vector2(132f, 46f);
        var image = background.GetComponent<Image>();
        image.color = new Color(0.09f, 0.075f, 0.06f, 0.9f);
        image.raycastTarget = false;

        var label = new GameObject("Remaining Time", typeof(RectTransform), typeof(Text));
        var labelRect = label.GetComponent<RectTransform>();
        labelRect.SetParent(panel, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        clock = label.GetComponent<Text>();
        clock.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        clock.fontSize = 32;
        clock.fontStyle = FontStyle.Bold;
        clock.alignment = TextAnchor.MiddleCenter;
        clock.raycastTarget = false;
    }

    private void Update()
    {
        var manager = GameManager.Instance;
        if (manager == null || manager.CurrentPhase != DayPhase.NightRaid)
        {
            canvas.enabled = false;
            running = false;
            return;
        }

        double now = Time.timeAsDouble;
        if (!running)
        {
            running = true;
            deadline = now + DurationSeconds;
            canvas.enabled = true;
        }

        float inset = (Screen.height - Screen.safeArea.yMax) / Mathf.Max(canvas.scaleFactor, 0.01f);
        if (!Mathf.Approximately(inset, topInset))
        {
            topInset = inset;
            panel.anchoredPosition = Vector2.down * (16f + inset);
        }

        int remaining = (int)System.Math.Ceiling(System.Math.Max(0d, deadline - now));
        if (remaining == displayedSeconds) return;

        displayedSeconds = remaining;
        clock.text = $"{remaining / 60:00}:{remaining % 60:00}";
        clock.color = remaining <= WarningSeconds ? WarningColor : Color.white;
    }
}
