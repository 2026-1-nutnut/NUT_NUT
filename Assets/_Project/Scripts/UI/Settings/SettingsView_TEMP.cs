using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

// TEMP view only. Persistence, applying values and Escape ownership belong to the controller.
public sealed class SettingsView_TEMP : MonoBehaviour, ISettingsView
{
    private static readonly Color Paper = new Color(0.98f, 0.96f, 0.87f);
    private static readonly Color Ink = new Color(0.22f, 0.29f, 0.23f);
    private static readonly Color Mint = new Color(0.66f, 0.81f, 0.67f);
    private static readonly Color Track = new Color(0.82f, 0.84f, 0.75f);
    private static readonly FullScreenMode[] ScreenModes =
    {
        FullScreenMode.ExclusiveFullScreen,
        FullScreenMode.FullScreenWindow,
        FullScreenMode.Windowed
    };

    private GameObject overlay;
    private Font font;
    private bool ownsFont;
    private Slider masterSlider;
    private Slider bgmSlider;
    private Slider sfxSlider;
    private Slider sensitivitySlider;
    private Text masterValue;
    private Text bgmValue;
    private Text sfxValue;
    private Text sensitivityValue;
    private Dropdown screenModeDropdown;
    private Dropdown resolutionDropdown;
    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();

    public event Action<float> MasterVolumeChanged;
    public event Action<float> BgmVolumeChanged;
    public event Action<float> SfxVolumeChanged;
    public event Action<float> MouseSensitivityChanged;
    public event Action<FullScreenMode> ScreenModeChanged;
    public event Action<Vector2Int> ResolutionChanged;
    public event Action ResetRequested;
    public event Action CloseRequested;

    public void Show()
    {
        EnsureBuilt();
        overlay.SetActive(true);
    }

    public void Hide()
    {
        if (overlay == null) return;
        screenModeDropdown.Hide();
        resolutionDropdown.Hide();
        // Dropdown.OnDisable immediately removes its popup and blocker, including while paused.
        overlay.SetActive(false);
    }

    private void OnDisable() => Hide();

    private void OnDestroy()
    {
        if (ownsFont && font != null) Destroy(font);
    }

    public void Refresh(float master, float bgm, float sfx, float sensitivity, FullScreenMode mode, Vector2Int resolution)
    {
        EnsureBuilt();
        masterSlider.SetValueWithoutNotify(master);
        bgmSlider.SetValueWithoutNotify(bgm);
        sfxSlider.SetValueWithoutNotify(sfx);
        sensitivitySlider.SetValueWithoutNotify(sensitivity);
        masterValue.text = Percent(masterSlider.value);
        bgmValue.text = Percent(bgmSlider.value);
        sfxValue.text = Percent(sfxSlider.value);
        sensitivityValue.text = Sensitivity(sensitivitySlider.value);
        int modeIndex = Array.IndexOf(ScreenModes, mode);
        if (mode == FullScreenMode.MaximizedWindow) modeIndex = 1;
        screenModeDropdown.SetValueWithoutNotify(modeIndex >= 0 ? modeIndex : 2);
        var current = CurrentResolution();
        if (!resolutions.Contains(current))
        {
            resolutions.Add(current);
            UpdateResolutionOptions();
        }
        int resolutionIndex = resolutions.IndexOf(resolution);
        if (resolutionIndex < 0) resolutionIndex = resolutions.IndexOf(current);
        resolutionDropdown.SetValueWithoutNotify(resolutionIndex);
        screenModeDropdown.RefreshShownValue();
        resolutionDropdown.RefreshShownValue();
    }

    private void EnsureBuilt()
    {
        if (overlay != null) return;
        font = ResolveFont();
        overlay = new GameObject("SettingsCanvas_TEMP", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        overlay.transform.SetParent(transform, false);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20000;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 800);
        scaler.matchWidthOrHeight = 0.5f;
        var shade = Rect("Shade_TEMP", overlay.transform, Vector2.zero, Vector2.zero);
        Stretch(shade);
        Image(shade, new Color(0.035f, 0.065f, 0.05f, 0.83f));
        var card = Rect("SettingsPanel_TEMP", shade, Vector2.zero, new Vector2(760, 650));
        card.anchorMin = card.anchorMax = card.pivot = Vector2.one * 0.5f;
        card.anchoredPosition = Vector2.zero;
        Image(card, Paper);
        var shadow = card.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
        shadow.effectDistance = new Vector2(0f, -5f);
        Label("Title", card, "설정", 32, 32, 24, 500, 45);
        var escapeHint = Label("Escape hint", card, "Esc로 닫기", 17, 552, 37, 176, 28);
        escapeHint.alignment = TextAnchor.MiddleRight;
        Label("Audio heading", card, "소리", 18, 32, 91, 696, 28);
        masterSlider = SliderRow(card, "Master", "마스터 볼륨", 131, 0f, 1f, out masterValue);
        bgmSlider = SliderRow(card, "Bgm", "BGM 볼륨", 186, 0f, 1f, out bgmValue);
        sfxSlider = SliderRow(card, "Sfx", "효과음 볼륨", 241, 0f, 1f, out sfxValue);
        Label("Input heading", card, "조작", 18, 32, 297, 696, 28);
        sensitivitySlider = SliderRow(card, "Mouse sensitivity", "마우스 감도", 337, 0.25f, 2f, out sensitivityValue);
        Label("Screen heading", card, "화면", 18, 32, 393, 696, 28);
        Label("Screen mode label", card, "화면 모드", 21, 32, 435, 170, 32);
        screenModeDropdown = DropdownAt(card, "Screen Mode", 215, 428, 513, 40);
        screenModeDropdown.AddOptions(new List<string> { "전체화면", "테두리 없는 창", "창 모드" });
        Label("Resolution label", card, "해상도", 21, 32, 489, 170, 32);
        resolutionDropdown = DropdownAt(card, "Resolution", 215, 482, 513, 40);
        resolutions.AddRange(Screen.resolutions.Select(value => new Vector2Int(value.width, value.height))
            .Where(value => value.x > 0 && value.y > 0).Distinct());
        if (!resolutions.Contains(CurrentResolution())) resolutions.Add(CurrentResolution());
        UpdateResolutionOptions();
        var reset = ButtonAt(card, "Reset", "기본값", 32, 579, 184, 44);
        var close = ButtonAt(card, "Close", "닫기", 552, 579, 176, 44);
        reset.onClick.AddListener(() => ResetRequested?.Invoke());
        close.onClick.AddListener(() => CloseRequested?.Invoke());
        masterSlider.onValueChanged.AddListener(value => { masterValue.text = Percent(value); MasterVolumeChanged?.Invoke(value); });
        bgmSlider.onValueChanged.AddListener(value => { bgmValue.text = Percent(value); BgmVolumeChanged?.Invoke(value); });
        sfxSlider.onValueChanged.AddListener(value => { sfxValue.text = Percent(value); SfxVolumeChanged?.Invoke(value); });
        sensitivitySlider.onValueChanged.AddListener(value => { sensitivityValue.text = Sensitivity(value); MouseSensitivityChanged?.Invoke(value); });
        screenModeDropdown.onValueChanged.AddListener(index => ScreenModeChanged?.Invoke(ScreenModes[index]));
        resolutionDropdown.onValueChanged.AddListener(index =>
        {
            if (index >= 0 && index < resolutions.Count) ResolutionChanged?.Invoke(resolutions[index]);
        });
        overlay.SetActive(false);
    }

    private void UpdateResolutionOptions()
    {
        resolutions.Sort((left, right) =>
        {
            int area = ((long)right.x * right.y).CompareTo((long)left.x * left.y);
            if (area != 0) return area;
            int width = right.x.CompareTo(left.x);
            return width != 0 ? width : right.y.CompareTo(left.y);
        });
        resolutionDropdown.ClearOptions();
        resolutionDropdown.AddOptions(resolutions.Select(value => $"{value.x} × {value.y}").ToList());
    }

    private static Vector2Int CurrentResolution()
        => new Vector2Int(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));

    private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";
    private static string Sensitivity(float value) => $"{value:F2}배";

    private Font ResolveFont()
    {
        var style = Resources.Load<PickupFeedbackStyle>("NutNutPickupFeedbackStyle");
        if (style != null && HasKorean(style.Font)) return style.Font;
        var fallback = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Apple SD Gothic Neo", "Arial Unicode MS" }, 22);
        if (HasKorean(fallback))
        {
            ownsFont = true;
            return fallback;
        }
        if (fallback != null) Destroy(fallback);
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static bool HasKorean(Font candidate)
        => candidate != null && candidate.HasCharacter('설') && candidate.HasCharacter('정') && candidate.HasCharacter('효');

    private Slider SliderRow(Transform parent, string name, string caption, float y, float min, float max, out Text valueLabel)
    {
        Label(name + " label", parent, caption, 21, 32, y + 3, 178, 32);
        var root = Rect(name + " Slider", parent, new Vector2(215, y), new Vector2(413, 38));
        Image(root, new Color(1f, 1f, 1f, 0.01f));
        var rail = Rect("Rail", root, Vector2.zero, Vector2.zero);
        rail.anchorMin = new Vector2(0f, 0.5f);
        rail.anchorMax = new Vector2(1f, 0.5f);
        rail.pivot = Vector2.one * 0.5f;
        rail.sizeDelta = new Vector2(0f, 8f);
        Image(rail, Track);
        var fill = Rect("Fill", rail, Vector2.zero, Vector2.zero);
        Stretch(fill);
        Image(fill, new Color(0.35f, 0.57f, 0.40f));
        var handleArea = Rect("Handle Area", root, Vector2.zero, Vector2.zero);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);
        var handle = Rect("Handle", handleArea, Vector2.zero, new Vector2(24, 24));
        handle.anchorMin = handle.anchorMax = handle.pivot = Vector2.one * 0.5f;
        handle.anchoredPosition = Vector2.zero;
        var graphic = Image(handle, Mint);
        var slider = root.gameObject.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = graphic;
        valueLabel = Label(name + " value", parent, "", 20, 643, y + 3, 85, 32);
        valueLabel.alignment = TextAnchor.MiddleRight;
        return slider;
    }

    private Dropdown DropdownAt(Transform parent, string name, float x, float y, float width, float height)
    {
        var root = Rect(name + " Dropdown", parent, new Vector2(x, y), new Vector2(width, height));
        var background = Image(root, new Color(0.88f, 0.90f, 0.81f));
        var caption = Label("Caption", root, "", 21, 14, 4, width - 60, height - 8);
        caption.alignment = TextAnchor.MiddleLeft;
        var arrow = Label("Arrow", root, "▼", 16, width - 36, 0, 28, height);
        arrow.alignment = TextAnchor.MiddleCenter;
        var template = Rect("Template", root, Vector2.zero, new Vector2(0, 168));
        template.anchorMin = Vector2.zero;
        template.anchorMax = new Vector2(1f, 0f);
        template.pivot = new Vector2(0.5f, 1f);
        template.anchoredPosition = new Vector2(0f, -4f);
        Image(template, Paper);
        var viewport = Rect("Viewport", template, Vector2.zero, Vector2.zero);
        Stretch(viewport);
        Image(viewport, Paper);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect("Content", viewport, Vector2.zero, new Vector2(0, 38));
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        var item = Rect("Item", content, Vector2.zero, new Vector2(0, 38));
        item.anchorMin = new Vector2(0f, 1f);
        item.anchorMax = Vector2.one;
        item.pivot = new Vector2(0.5f, 0.5f);
        item.anchoredPosition = new Vector2(0f, -19f);
        var itemBackground = Image(item, Paper);
        var check = Label("Checkmark", item, "•", 21, 9, 0, 24, 38);
        check.alignment = TextAnchor.MiddleCenter;
        var itemText = Label("Item Label", item, "", 20, 35, 0, width - 49, 38);
        itemText.alignment = TextAnchor.MiddleLeft;
        var toggle = item.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = itemBackground;
        toggle.graphic = check;
        var colors = toggle.colors;
        colors.highlightedColor = Mint;
        colors.selectedColor = Mint;
        toggle.colors = colors;
        var scroll = template.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        var dropdown = root.gameObject.AddComponent<Dropdown>();
        dropdown.targetGraphic = background;
        dropdown.template = template;
        dropdown.captionText = caption;
        dropdown.itemText = itemText;
        dropdown.alphaFadeSpeed = 0f;
        template.gameObject.SetActive(false);
        return dropdown;
    }

    private Button ButtonAt(Transform parent, string name, string caption, float x, float y, float width, float height)
    {
        var root = Rect(name + " Button", parent, new Vector2(x, y), new Vector2(width, height));
        var background = Image(root, Mint);
        var text = Label("Caption", root, caption, 21, 0, 0, width, height);
        text.alignment = TextAnchor.MiddleCenter;
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        return button;
    }

    private Text Label(string name, Transform parent, string value, int size, float x, float y, float width, float height)
    {
        var rect = Rect(name, parent, new Vector2(x, y), new Vector2(width, height));
        var text = rect.gameObject.AddComponent<Text>();
        text.text = value;
        text.font = font;
        text.fontSize = size;
        text.color = Ink;
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static Image Image(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(position.x, -position.y);
        rect.sizeDelta = size;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
