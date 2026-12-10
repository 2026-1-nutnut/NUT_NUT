using UnityEngine;
using UnityEngine.UI;

// Interface refinement follows unslop by Damir Sokolovsky (heydamir), CC BY 4.0.
public sealed class TownFishingHud : MonoBehaviour
{
    private static readonly Color Moss = new Color32(132, 160, 106, 255);
    private static readonly Color Danger = new Color32(208, 121, 91, 255);
    private static readonly Color Track = new Color32(44, 33, 29, 255);
    private GameObject canvas;
    private Image panel, distance, tensionNeedle, tensionTrack, safeBand, lineFlash, resultIcon;
    private TownFishingHudEffects accents;
    private Text title, hint, cancel;
    private RectTransform meters;
    private float lastProgress, pulse, flashTime, resultTime;
    private bool meterInitialized;
    private float tensionMaximum = TownFishing.GoodTensionMax;
    private Color flashColor;

    internal void Show(string message, string instruction, bool reeling)
    {
        if (canvas == null) Build();
        canvas.SetActive(true);
        title.text = message;
        bool result = instruction.Length == 0;
        title.rectTransform.sizeDelta = new Vector2(result ? 392 : 288, 28);
        title.rectTransform.anchoredPosition = new Vector2(result ? 0 : -52,-24);
        hint.text = result ? "잠시 후 강가로 돌아갑니다" : instruction;
        hint.rectTransform.sizeDelta = new Vector2(392,24);
        hint.rectTransform.anchoredPosition = new Vector2(0,-52);
        cancel.text = result ? "" : TownFishing.CancelKey + "  취소";
        resultIcon.gameObject.SetActive(false);
        meters.anchoredPosition = new Vector2(0,-100);
        meters.gameObject.SetActive(reeling);
        panel.rectTransform.sizeDelta = new Vector2(424, reeling ? 136 : 76);
        if (!reeling)
        {
            meterInitialized = false;
            pulse = flashTime = resultTime = 0f;
            lineFlash.color = Color.clear;
            accents.ResetEffects();
        }
    }

    internal void Hide()
    {
        if (canvas != null) canvas.SetActive(false);
        meterInitialized = false;
        resultTime = 0f;
        if (accents != null) accents.ResetEffects();
    }

    internal void Meters(float progress, float tension, bool rushing = false, float dt = 0f)
    {
        pulse += dt;
        float delta = meterInitialized ? progress - lastProgress : 0f;
        meterInitialized = true;
        lastProgress = progress;
        distance.rectTransform.sizeDelta = new Vector2(280f * progress, 8);
        distance.color = delta > .0001f ? Color.Lerp(GamePanelStyle.Tan, Moss, .65f) : GamePanelStyle.Tan;
        float wave = .5f + .5f * Mathf.Sin(pulse * 14f);
        tensionTrack.color = rushing ? Color.Lerp(Track, Danger, .22f + .23f * wave) : Track;
        tensionNeedle.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-138, 138, tension), 0);
        tensionNeedle.color = tension > tensionMaximum ? Danger :
            rushing ? Color.Lerp(GamePanelStyle.Cream, Danger, wave * .55f) : GamePanelStyle.Cream;
        if (Mathf.Abs(delta) > .0001f)
        {
            flashTime = .22f;
            flashColor = delta > 0f ? GamePanelStyle.Cream : Danger;
            float left = delta > 0f ? Mathf.Max(0f, progress * 280f - 16f) : progress * 280f;
            float width = delta > 0f ? Mathf.Min(16f, progress * 280f) : Mathf.Min(280f - left, Mathf.Max(8f, -delta * 280f));
            lineFlash.rectTransform.anchoredPosition = new Vector2(left, 0);
            lineFlash.rectTransform.sizeDelta = new Vector2(width, 8);
        }
        FadeFlash(dt);
        accents.Fight(dt, progress, tension, delta, rushing);
    }

    internal void SetTensionBand(float low, float high)
    {
        tensionMaximum = high;
        safeBand.rectTransform.anchoredPosition = new Vector2(((low + high) * .5f - .5f) * 280f, 0f);
        safeBand.rectTransform.sizeDelta = new Vector2((high - low) * 280f, 12f);
    }

    private void FadeFlash(float dt)
    {
        flashTime = Mathf.Max(0f, flashTime - dt);
        Color color = flashColor;
        color.a *= Mathf.Clamp01(flashTime / .22f);
        lineFlash.color = color;
    }

    internal void Result(bool success, Sprite icon)
    {
        resultTime = 1.1f;
        flashColor = success ? Moss : Danger;
        tensionTrack.color = Track;
        distance.color = flashColor;
        lineFlash.rectTransform.anchoredPosition = Vector2.zero;
        lineFlash.rectTransform.sizeDelta = new Vector2(280f, 8);
        var flash = flashColor;
        flash.a = .45f;
        lineFlash.color = flash;
        bool showIcon = success && icon != null;
        if (success) hint.text = "가방에 담음";
        if (showIcon)
        {
            resultIcon.sprite = icon;
            resultIcon.gameObject.SetActive(true);
            resultIcon.rectTransform.localScale = Vector3.one * .65f;
            panel.rectTransform.sizeDelta = new Vector2(424,172);
            meters.anchoredPosition = new Vector2(0,-136);
            title.rectTransform.sizeDelta = new Vector2(288,32);
            title.rectTransform.anchoredPosition = new Vector2(52,-30);
            hint.rectTransform.sizeDelta = new Vector2(288,24);
            hint.rectTransform.anchoredPosition = new Vector2(52,-62);
        }
        accents.BeginResult(success, showIcon);
    }

    internal void AdvanceResult(float dt)
    {
        if (resultTime <= 0f) return;
        resultTime = Mathf.Max(0f, resultTime - dt);
        var color = flashColor;
        color.a *= .45f * resultTime / 1.1f;
        lineFlash.color = color;
        if (resultIcon.gameObject.activeSelf)
        {
            float t = Mathf.Clamp01((1.1f-resultTime)/.25f);
            float scale = Mathf.Lerp(.65f,1f,1f-Mathf.Pow(1f-t,3f));
            resultIcon.rectTransform.localScale = Vector3.one * scale;
        }
        accents.Tick(dt);
    }

    private void Build()
    {
        canvas = new GameObject("낚시", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvas.transform.SetParent(transform, false);
        var overlay = canvas.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 17;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .5f;

        panel = Box(canvas.transform, "Fishing panel", new Vector2(0,-24), new Vector2(424,136), GamePanelStyle.Walnut);
        var rect = panel.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
        rect.pivot = new Vector2(.5f, 1);
        rect.anchoredPosition = new Vector2(0,-24);
        GamePanelStyle.Current.Paint(panel, GamePanelStyle.Walnut);

        title = Label(rect, "Status", new Vector2(-52,-24), new Vector2(288,28), 22, GamePanelStyle.Cream);
        title.font = GamePanelStyle.Current.Heading;
        cancel = Label(rect, "Cancel", new Vector2(140,-24), new Vector2(112,24), 14, GamePanelStyle.Tan);
        cancel.alignment = TextAnchor.MiddleRight;
        hint = Label(rect, "Controls", new Vector2(0,-52), new Vector2(392,24), 16, GamePanelStyle.Tan);
        meters = new GameObject("Reel meters", typeof(RectTransform)).GetComponent<RectTransform>();
        meters.SetParent(rect,false);
        meters.anchorMin = meters.anchorMax = new Vector2(.5f,1);
        meters.sizeDelta = new Vector2(392,52);
        meters.anchoredPosition = new Vector2(0,-100);
        Box(meters, "Divider", new Vector2(0,24), new Vector2(392,1), GamePanelStyle.Leather);

        Label(meters, "감은 줄", new Vector2(-156,10), new Vector2(80,20), 16, GamePanelStyle.Cream);
        var line = Box(meters, "Line track", new Vector2(48,10), new Vector2(280,8), Track);
        distance = Box(line.transform, "Line progress", Vector2.zero, new Vector2(280,8), GamePanelStyle.Tan);
        distance.rectTransform.anchorMin = distance.rectTransform.anchorMax = new Vector2(0,.5f);
        distance.rectTransform.pivot = new Vector2(0,.5f);
        distance.rectTransform.anchoredPosition = Vector2.zero;
        lineFlash = Box(line.transform, "Reel feedback", Vector2.zero, new Vector2(0,8), Color.clear);
        lineFlash.rectTransform.anchorMin = lineFlash.rectTransform.anchorMax = new Vector2(0,.5f);
        lineFlash.rectTransform.pivot = new Vector2(0,.5f);

        Label(meters, "장력", new Vector2(-156,-12), new Vector2(80,20), 16, GamePanelStyle.Cream);
        tensionTrack = Box(meters, "Tension track", new Vector2(48,-12), new Vector2(280,12), Track);
        var track = tensionTrack;
        safeBand = Box(track.transform, "적정 장력", Vector2.zero, new Vector2(0,12), Moss);
        SetTensionBand(TownFishing.GoodTensionMin, TownFishing.GoodTensionMax);
        tensionNeedle = Box(track.transform, "Tension needle", Vector2.zero, new Vector2(4,20), GamePanelStyle.Cream);

        resultIcon = Box(rect, "Caught fish", new Vector2(-160,-48), new Vector2(76,76), Color.white);
        resultIcon.rectTransform.anchorMin = resultIcon.rectTransform.anchorMax = new Vector2(.5f,1);
        resultIcon.rectTransform.anchoredPosition = new Vector2(-160,-48);
        resultIcon.preserveAspect = true;
        resultIcon.gameObject.SetActive(false);

        var accentObject = new GameObject("Fishing meter effects", typeof(RectTransform), typeof(CanvasRenderer), typeof(TownFishingHudEffects));
        accentObject.transform.SetParent(rect,false);
        var accentRect = accentObject.GetComponent<RectTransform>();
        accentRect.anchorMin = Vector2.zero;
        accentRect.anchorMax = Vector2.one;
        accentRect.pivot = new Vector2(.5f,1f);
        accentRect.offsetMin = accentRect.offsetMax = Vector2.zero;
        accents = accentObject.GetComponent<TownFishingHudEffects>();
        accents.raycastTarget = false;
    }

    private static Text Label(RectTransform parent, string text, Vector2 position, Vector2 size, int pixels, Color color)
    {
        var label = new GameObject(text, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent,false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, parent.pivot.y);
        label.rectTransform.sizeDelta = size;
        label.rectTransform.anchoredPosition = position;
        label.font = GamePanelStyle.Current.Body;
        label.fontSize = pixels;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = color;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    private static Image Box(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var box = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        box.transform.SetParent(parent,false);
        box.rectTransform.sizeDelta = size;
        box.rectTransform.anchoredPosition = position;
        box.color = color;
        box.raycastTarget = false;
        return box;
    }
}
