using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class RaidCountdownHud : MonoBehaviour
{
    private const int DurationSeconds = 10 * 60;
    private const int WarningSeconds = 30;
    private static readonly Color WarningColor = new Color(1f, 0.78f, 0.44f);

    private Canvas canvas;
    private Text clock;
    private RectTransform panel;
    private RaidExtraction extraction;
    private double deadline;
    private bool running;
    private bool warningPlayed;
    private int displayedSeconds = -1;
    private float topInset = -1f;

    private void Awake()
    {
        var hud = new GameObject("Raid Countdown Canvas", typeof(RectTransform), typeof(Canvas));
        hud.transform.SetParent(transform, false);
        canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        canvas.enabled = false;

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
            if (extraction == null) extraction = FindFirstObjectByType<RaidExtraction>();
            if (extraction == null || (extraction.HasFrontDoor && !extraction.EnteredHouse)) return;
            running = true;
            warningPlayed = false;
            deadline = (extraction.HasFrontDoor ? extraction.EntryTime : now) + DurationSeconds;
            canvas.enabled = true;
        }

        // Keep the digits legible in a small docked Game view as well as in a full-size window.
        float scale = Mathf.Max(0.67f, Mathf.Sqrt(Screen.width / 1920f * (Screen.height / 1080f)));
        if (!Mathf.Approximately(scale, canvas.scaleFactor))
            canvas.scaleFactor = scale;
        float inset = 16f + (Screen.height - Screen.safeArea.yMax) / scale;
        if (!Mathf.Approximately(inset, topInset))
        {
            topInset = inset;
            panel.anchoredPosition = Vector2.down * inset;
        }

        int remaining = (int)System.Math.Ceiling(System.Math.Max(0d, deadline - now));
        if (!warningPlayed && remaining <= WarningSeconds)
        {
            warningPlayed = true;
            RaidSfx.PlayWarning();
        }
        if (remaining != displayedSeconds)
        {
            displayedSeconds = remaining;
            clock.text = $"{remaining / 60:00}:{remaining % 60:00}";
            clock.color = remaining <= WarningSeconds ? WarningColor : Color.white;
        }

        if (remaining != 0 || !GameManager.IsRaidScene(gameObject.scene.name)) return;

        if (extraction == null) extraction = FindFirstObjectByType<RaidExtraction>();
        if (extraction != null) extraction.TryReturnToTown(RaidEndReason.Fainted);
    }
}
