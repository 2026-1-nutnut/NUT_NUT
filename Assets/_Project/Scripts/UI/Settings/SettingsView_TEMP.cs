using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Presentation only. The controller owns applying, persisting and closing settings.
public sealed class SettingsView_TEMP : MonoBehaviour, ISettingsView
{
    private const float CardWidth = 900f;
    private const float CardHeight = 706f;
    private const float ContentWidth = 836f;
    private const float RowHeight = 47f;
    private const float ControlX = 299f;
    private const float ControlWidth = 519f;
    private const int CustomPreset = 3;
    private const int ExitTabIndex = 3;

    private static readonly Color Paper = new Color32(255, 248, 226, 255);
    private static readonly Color Ink = new Color32(30, 48, 35, 255);
    private static readonly Color Leaf = new Color32(42, 86, 65, 255);
    private static readonly Color Mint = new Color32(224, 236, 212, 255);
    private static readonly Color RowA = new Color32(251, 242, 216, 255);
    private static readonly Color RowB = new Color32(244, 239, 214, 255);
    private static readonly Color Track = new Color32(196, 209, 177, 255);
    private static readonly Color Edge = new Color32(174, 145, 97, 255);

    private static readonly FullScreenMode[] ScreenModes =
    {
        FullScreenMode.ExclusiveFullScreen,
        FullScreenMode.FullScreenWindow,
        FullScreenMode.Windowed
    };

    private static readonly int[] SampleCounts = { 1, 2, 4, 8 };
    private static readonly int[] FpsLimits = { -1, 30, 60, 120, 144, 165, 240 };

    private GameObject overlay;
    private Font font;
    private bool ownsFont;
    private Sprite rounded;
    private Texture2D roundedTexture;
    private RectTransform[] pages;
    private Button[] tabs;
    private Text[] tabLabels;
    private int activeTab;

    private Slider masterSlider;
    private Slider bgmSlider;
    private Slider sfxSlider;
    private Slider alertSlider;
    private Slider sensitivitySlider;
    private Slider renderScaleSlider;
    private Slider shadowDistanceSlider;
    private Text masterValue;
    private Text bgmValue;
    private Text sfxValue;
    private Text alertValue;
    private Text sensitivityValue;
    private Text renderScaleValue;
    private Text shadowDistanceValue;
    private Dropdown screenModeDropdown;
    private Dropdown resolutionDropdown;
    private Dropdown graphicsPresetDropdown;
    private Dropdown antiAliasingDropdown;
    private Dropdown textureQualityDropdown;
    private Dropdown frameRateDropdown;
    private SettingsSwitch vSyncSwitch;
    private SettingsSwitch muteSwitch;
    private Button applyButton;
    private Button saveButton;
    private Button closeButton;
    private Button returnToTitleButton;
    private Text actionStatus;
    private int shownGraphicsPreset;
    private readonly List<Vector2Int> resolutions = new List<Vector2Int>();

    public event Action<float> MasterVolumeChanged;
    public event Action<float> BgmVolumeChanged;
    public event Action<float> SfxVolumeChanged;
    public event Action<float> AlertVolumeChanged;
    public event Action<float> MouseSensitivityChanged;
    public event Action<FullScreenMode> ScreenModeChanged;
    public event Action<Vector2Int> ResolutionChanged;
    public event Action<int> GraphicsPresetChanged;
    public event Action<float> RenderScaleChanged;
    public event Action<float> ShadowDistanceChanged;
    public event Action<int> AntiAliasingChanged;
    public event Action<int> TextureQualityChanged;
    public event Action<bool> VSyncChanged;
    public event Action<int> FrameRateLimitChanged;
    public event Action<bool> MuteAllChanged;
    public event Action ResetRequested;
    public event Action ApplyRequested;
    public event Action SaveRequested;
    public event Action CloseRequested;
    public event Action ReturnToTitleRequested;
    public event Action QuitRequested;

    public void Show()
    {
        EnsureBuilt();
        overlay.SetActive(true);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(tabs[activeTab].gameObject);
    }

    public void Hide()
    {
        if (overlay != null) overlay.SetActive(false);
    }

    private void OnDisable() => Hide();

    private void OnDestroy()
    {
        if (ownsFont && font != null) Destroy(font);
        if (rounded != null) Destroy(rounded);
        if (roundedTexture != null) Destroy(roundedTexture);
    }

    public void Refresh(float master, float bgm, float sfx, float sensitivity, FullScreenMode mode, Vector2Int resolution)
    {
        EnsureBuilt();
        ShowSlider(masterSlider, masterValue, master, Percent);
        ShowSlider(bgmSlider, bgmValue, bgm, Percent);
        ShowSlider(sfxSlider, sfxValue, sfx, Percent);
        ShowSlider(sensitivitySlider, sensitivityValue, sensitivity, Multiplier);

        int modeIndex = mode == FullScreenMode.MaximizedWindow ? 1 : Array.IndexOf(ScreenModes, mode);
        screenModeDropdown.SetValueWithoutNotify(modeIndex >= 0 ? modeIndex : 2);
        var current = CurrentResolution();
        if (!resolutions.Contains(current))
        {
            resolutions.Add(current);
            UpdateResolutionOptions();
        }
        var resolutionIndex = resolutions.IndexOf(resolution);
        resolutionDropdown.SetValueWithoutNotify(resolutionIndex >= 0 ? resolutionIndex : resolutions.IndexOf(current));
    }

    public void RefreshGraphics(int preset, float renderScale, float shadowDistance, int antiAliasing, int textureQuality,
        bool vSync, int frameRateLimit)
    {
        EnsureBuilt();
        shownGraphicsPreset = Mathf.Clamp(preset, 0, CustomPreset);
        graphicsPresetDropdown.SetValueWithoutNotify(shownGraphicsPreset);
        ShowSlider(renderScaleSlider, renderScaleValue, renderScale, Percent);
        ShowSlider(shadowDistanceSlider, shadowDistanceValue, shadowDistance, Meters);
        antiAliasingDropdown.SetValueWithoutNotify(Mathf.Max(0, Array.IndexOf(SampleCounts, antiAliasing)));
        textureQualityDropdown.SetValueWithoutNotify(Mathf.Clamp(textureQuality, 0, 2));
        frameRateDropdown.SetValueWithoutNotify(Mathf.Max(0, Array.IndexOf(FpsLimits, frameRateLimit)));
        frameRateDropdown.interactable = !vSync;
        vSyncSwitch.Show(vSync);
    }

    public void RefreshSound(bool muted, float alertVolume)
    {
        EnsureBuilt();
        muteSwitch.Show(muted);
        ShowSlider(alertSlider, alertValue, alertVolume, Percent);
    }

    public void RefreshExit(bool canReturnToTitle)
    {
        EnsureBuilt();
        returnToTitleButton.interactable = canReturnToTitle;
    }

    public void RefreshActions(bool canApply, bool canSave, string status)
    {
        EnsureBuilt();
        var eventSystem = EventSystem.current;
        var selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        bool losesFocus = (selected == applyButton.gameObject && !canApply) ||
            (selected == saveButton.gameObject && !canSave);

        applyButton.interactable = canApply;
        saveButton.interactable = canSave;
        actionStatus.text = status;

        if (losesFocus && overlay.activeInHierarchy)
        {
            var next = canSave ? saveButton : canApply ? applyButton : closeButton;
            eventSystem.SetSelectedGameObject(next.gameObject);
        }
    }

    private void EnsureBuilt()
    {
        if (overlay != null) return;
        font = ResolveFont();
        rounded = CreateRoundedSprite();
        overlay = new GameObject("SettingsCanvas_TEMP", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        overlay.transform.SetParent(transform, false);

        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20000;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 800);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var shade = Rect("Shade_TEMP", overlay.transform, 0f, 0f, 0f, 0f);
        Stretch(shade);
        Surface(shade, new Color(0.045f, 0.085f, 0.06f, 0.73f), false).raycastTarget = true;

        var edge = Rect("SettingsPanel_TEMP", shade, 0f, 0f, CardWidth, CardHeight);
        edge.anchorMin = edge.anchorMax = edge.pivot = Vector2.one * 0.5f;
        edge.anchoredPosition = Vector2.zero;
        Surface(edge, Edge);
        var card = Rect("Paper", edge, 2f, 2f, CardWidth - 4f, CardHeight - 4f);
        Surface(card, Paper);
        Label("Title", card, "환경설정", 36, 31, 22, 420, 52).fontStyle = FontStyle.Bold;

        string[] tabNames = { "Graphics", "Sound", "Controls", "Exit" };
        string[] tabCaptions = { "그래픽", "사운드", "조작", "타이틀로 돌아가기" };
        pages = new RectTransform[tabNames.Length];
        tabs = new Button[pages.Length];
        tabLabels = new Text[pages.Length];
        for (int index = 0; index < pages.Length; index++)
        {
            int pageIndex = index;
            float tabWidth = index == ExitTabIndex ? 216f : 178f;
            tabs[index] = ButtonAt(card, tabNames[index] + " Tab", tabCaptions[index], 32f + index * 190f,
                85f, tabWidth, 44f, Mint, Ink, out tabLabels[index]);
            tabs[index].onClick.AddListener(() => SelectTab(pageIndex));
            pages[index] = Rect(tabNames[index] + " Page", card, 32f, 149f, ContentWidth, 423f);
        }

        BuildGraphics(pages[0]);
        BuildSound(pages[1]);
        BuildControls(pages[2]);
        tabs[ExitTabIndex].gameObject.name = "ExitTab";
        BuildExit(pages[ExitTabIndex]);
        SelectTab(0);
        actionStatus = Label("Actions Status", card, "", 18, 32f, 570f, ContentWidth, 34f);
        Surface(Rect("Footer Rule", card, 32f, 610f, ContentWidth, 2f), Edge, false);
        var reset = ButtonAt(card, "Reset", "기본값", 32f, 636f, 140f, 46f, Mint, Ink, out _);
        applyButton = ButtonAt(card, "Apply", "적용", 428f, 636f, 136f, 46f, Mint, Ink, out _);
        saveButton = ButtonAt(card, "Save", "저장", 580f, 636f, 136f, 46f, Leaf, Paper, out _);
        closeButton = ButtonAt(card, "Close", "닫기", 732f, 636f, 136f, 46f, RowB, Ink, out _);
        reset.onClick.AddListener(() => ResetRequested?.Invoke());
        applyButton.onClick.AddListener(() => ApplyRequested?.Invoke());
        saveButton.onClick.AddListener(() => SaveRequested?.Invoke());
        closeButton.onClick.AddListener(() => CloseRequested?.Invoke());
        overlay.SetActive(false);
    }

    private void BuildGraphics(Transform page)
    {
        screenModeDropdown = ChoiceRow(page, 0, "Screen Mode", "화면 모드", "전체화면", "테두리 없는 창", "창 모드");
        screenModeDropdown.onValueChanged.AddListener(index => ScreenModeChanged?.Invoke(ScreenModes[index]));

        resolutionDropdown = ChoiceRow(page, 1, "Resolution", "해상도");
        resolutions.AddRange(Screen.resolutions.Select(value => new Vector2Int(value.width, value.height))
            .Where(value => value.x > 0 && value.y > 0).Distinct());
        if (!resolutions.Contains(CurrentResolution())) resolutions.Add(CurrentResolution());
        UpdateResolutionOptions();
        resolutionDropdown.onValueChanged.AddListener(index =>
        {
            if (index >= 0 && index < resolutions.Count) ResolutionChanged?.Invoke(resolutions[index]);
        });

        graphicsPresetDropdown = ChoiceRow(page, 2, "Graphics Preset", "그래픽 품질", "낮음", "보통", "높음", "사용자 지정");
        graphicsPresetDropdown.onValueChanged.AddListener(index =>
        {
            if (index == CustomPreset)
            {
                graphicsPresetDropdown.SetValueWithoutNotify(shownGraphicsPreset);
                return;
            }
            GraphicsPresetChanged?.Invoke(index);
        });
        renderScaleSlider = SliderRow(page, 3, "Render Scale", "렌더링 해상도", .5f, 1.5f, Percent,
            value => RenderScaleChanged?.Invoke(value), out renderScaleValue);
        shadowDistanceSlider = SliderRow(page, 4, "Shadow Distance", "그림자 거리", 0f, 120f, Meters,
            value => ShadowDistanceChanged?.Invoke(value), out shadowDistanceValue);

        antiAliasingDropdown = ChoiceRow(page, 5, "Anti Aliasing", "안티앨리어싱", "끄기", "MSAA 2×", "MSAA 4×", "MSAA 8×");
        antiAliasingDropdown.onValueChanged.AddListener(index => AntiAliasingChanged?.Invoke(SampleCounts[index]));
        textureQualityDropdown = ChoiceRow(page, 6, "Texture Quality", "텍스처 품질", "높음", "보통", "낮음");
        textureQualityDropdown.onValueChanged.AddListener(index => TextureQualityChanged?.Invoke(index));
        vSyncSwitch = SwitchRow(page, 7, "VSync", "수직 동기화", enabled => VSyncChanged?.Invoke(enabled));
        frameRateDropdown = ChoiceRow(page, 8, "Frame Rate Limit", "최대 프레임", FpsLimits
            .Select(value => value < 0 ? "제한 없음" : $"{value} FPS").ToArray());
        frameRateDropdown.onValueChanged.AddListener(index => FrameRateLimitChanged?.Invoke(FpsLimits[index]));
    }

    private void BuildSound(Transform page)
    {
        muteSwitch = SwitchRow(page, 0, "Mute All", "전체 음소거", muted => MuteAllChanged?.Invoke(muted));
        masterSlider = SliderRow(page, 1, "Master", "마스터 볼륨", 0f, 1f, Percent,
            value => MasterVolumeChanged?.Invoke(value), out masterValue);
        bgmSlider = SliderRow(page, 2, "Bgm", "배경음악 볼륨", 0f, 1f, Percent,
            value => BgmVolumeChanged?.Invoke(value), out bgmValue);
        sfxSlider = SliderRow(page, 3, "Sfx", "효과음 볼륨", 0f, 1f, Percent,
            value => SfxVolumeChanged?.Invoke(value), out sfxValue);
        alertSlider = SliderRow(page, 4, "Alert", "알림 볼륨", 0f, 1f, Percent,
            value => AlertVolumeChanged?.Invoke(value), out alertValue);
    }

    private void BuildControls(Transform page)
    {
        sensitivitySlider = SliderRow(page, 0, "Mouse sensitivity", "마우스 감도", .25f, 2f, Multiplier,
            value => MouseSensitivityChanged?.Invoke(value), out sensitivityValue);
    }

    private void BuildExit(Transform page)
    {
        const float buttonWidth = 344f;
        const float buttonHeight = 58f;
        const float buttonX = (ContentWidth - buttonWidth) / 2f;
        returnToTitleButton = ButtonAt(page, "ReturnToTitle", "타이틀로 돌아가기", buttonX, 56f,
            buttonWidth, buttonHeight, Leaf, Paper, out _);
        var quitButton = ButtonAt(page, "QuitGame", "게임 종료하기", buttonX, 132f,
            buttonWidth, buttonHeight, Mint, Ink, out _);
        returnToTitleButton.gameObject.name = "ReturnToTitle";
        quitButton.gameObject.name = "QuitGame";
        returnToTitleButton.onClick.AddListener(() => ReturnToTitleRequested?.Invoke());
        quitButton.onClick.AddListener(() => QuitRequested?.Invoke());
    }

    private void SelectTab(int index)
    {
        activeTab = index;
        for (int page = 0; page < pages.Length; page++)
        {
            bool selected = page == index;
            pages[page].gameObject.SetActive(selected);
            ((Image)tabs[page].targetGraphic).color = selected ? Leaf : Mint;
            tabLabels[page].color = selected ? Paper : Ink;
        }
    }

    private RectTransform Row(Transform parent, int index, string id, string caption)
    {
        var row = Rect(id + " Row", parent, 0f, index * RowHeight, ContentWidth, RowHeight - 3f);
        Surface(row, index % 2 == 0 ? RowA : RowB);
        Label(id + " label", row, caption, 22, 17f, 0f, 260f, RowHeight - 3f);
        return row;
    }

    private Dropdown ChoiceRow(Transform parent, int index, string id, string caption, params string[] options)
    {
        var row = Row(parent, index, id, caption);
        var dropdown = DropdownAt(row, id, ControlX, 3f, ControlWidth, RowHeight - 9f);
        dropdown.AddOptions(new List<string>(options));
        return dropdown;
    }

    private Slider SliderRow(Transform parent, int index, string id, string caption, float min, float max,
        Func<float, string> formatter, Action<float> onChanged, out Text valueLabel)
    {
        var row = Row(parent, index, id, caption);
        var root = Rect(id + " Slider", row, ControlX, 3f, ControlWidth - 108f, RowHeight - 9f);
        Surface(root, new Color(1f, 1f, 1f, .01f), false).raycastTarget = true;
        var rail = Rect("Rail", root, 0f, 0f, 0f, 8f);
        rail.anchorMin = new Vector2(0f, 0.5f);
        rail.anchorMax = new Vector2(1f, 0.5f);
        rail.pivot = Vector2.one * 0.5f;
        rail.anchoredPosition = Vector2.zero;
        Surface(rail, Track);
        var fill = Rect("Fill", rail, 0f, 0f, 0f, 0f);
        Stretch(fill);
        Surface(fill, Leaf);
        var handleArea = Rect("Handle Area", root, 0f, 0f, 0f, 0f);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(10f, 0f);
        handleArea.offsetMax = new Vector2(-10f, 0f);
        var handle = Rect("Handle", handleArea, 0f, 0f, 24f, 24f);
        handle.anchorMin = handle.anchorMax = handle.pivot = Vector2.one * 0.5f;
        handle.anchoredPosition = Vector2.zero;
        var handleImage = Surface(handle, Leaf);
        var slider = root.gameObject.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        var value = Label(id + " value", row, "", 21, ControlX + ControlWidth - 98f, 0f, 97f, RowHeight - 3f,
            TextAnchor.MiddleRight);
        value.fontStyle = FontStyle.Bold;
        valueLabel = value;
        slider.onValueChanged.AddListener(next =>
        {
            value.text = formatter(next);
            onChanged(next);
        });
        return slider;
    }

    private SettingsSwitch SwitchRow(Transform parent, int index, string id, string caption, Action<bool> onChanged)
    {
        var row = Row(parent, index, id, caption);
        var root = Rect(id + " Toggle", row, ControlX, 3f, ControlWidth, RowHeight - 9f);
        var background = Surface(root, Paper);
        background.raycastTarget = true;
        var rail = Surface(Rect("Track", root, ControlWidth - 80f, 7f, 64f, 24f), Track);
        var knob = Rect("Knob", rail.rectTransform, 4f, 3f, 18f, 18f);
        Surface(knob, Paper);
        var label = Label("Value", root, "", 21, 15f, 0f, ControlWidth - 100f, RowHeight - 9f);
        var toggle = root.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = background;
        var control = new SettingsSwitch(toggle, rail, knob, label);
        toggle.onValueChanged.AddListener(next =>
        {
            control.Paint(next);
            onChanged(next);
        });
        control.Show(false);
        return control;
    }

    private Dropdown DropdownAt(Transform parent, string name, float x, float y, float width, float height)
    {
        var root = Rect(name + " Dropdown", parent, x, y, width, height);
        var background = Surface(root, Paper);
        background.raycastTarget = true;
        var caption = Label("Caption", root, "", 21, 15f, 0f, width - 61f, height);
        Label("Arrow", root, "▼", 14, width - 40f, 0f, 24f, height, TextAnchor.MiddleCenter);

        var template = Rect("Template", root, 0f, 0f, 0f, 170f);
        template.anchorMin = Vector2.zero;
        template.anchorMax = new Vector2(1f, 0f);
        template.pivot = new Vector2(0.5f, 1f);
        template.anchoredPosition = new Vector2(0f, -4f);
        Surface(template, Edge);
        var viewport = Rect("Viewport", template, 0f, 0f, 0f, 0f);
        Stretch(viewport);
        viewport.offsetMin = new Vector2(2f, 2f);
        viewport.offsetMax = new Vector2(-2f, -2f);
        Surface(viewport, Paper, false).raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();

        const float itemHeight = 40f;
        var content = Rect("Content", viewport, 0f, 0f, 0f, itemHeight);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        var item = Rect("Item", content, 0f, 0f, 0f, itemHeight);
        item.anchorMin = new Vector2(0f, 1f);
        item.anchorMax = Vector2.one;
        item.pivot = new Vector2(0.5f, 0.5f);
        item.anchoredPosition = new Vector2(0f, -itemHeight * 0.5f);
        var itemBackground = Surface(item, Paper, false);
        itemBackground.raycastTarget = true;
        var check = Label("Checkmark", item, "●", 13, 10f, 0f, 20f, itemHeight, TextAnchor.MiddleCenter);
        var itemText = Label("Item Label", item, "", 20, 38f, 0f, width - 57f, itemHeight);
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

    private Button ButtonAt(Transform parent, string name, string caption, float x, float y, float width, float height,
        Color background, Color foreground, out Text label)
    {
        var root = Rect(name + " Button", parent, x, y, width, height);
        var surface = Surface(root, background);
        surface.raycastTarget = true;
        label = Label("Caption", root, caption, 22, 0f, 0f, width, height, TextAnchor.MiddleCenter);
        label.color = foreground;
        label.fontStyle = FontStyle.Bold;
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        return button;
    }

    private Text Label(string name, Transform parent, string text, int size, float x, float y, float width, float height,
        TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        var rect = Rect(name, parent, x, y, width, height);
        var label = rect.gameObject.AddComponent<Text>();
        label.text = text;
        label.font = font;
        label.fontSize = size;
        label.color = Ink;
        label.alignment = anchor;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    private Image Surface(RectTransform rect, Color color, bool useRounded = true)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (useRounded)
        {
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
        }
        return image;
    }

    private Sprite CreateRoundedSprite()
    {
        const int size = 40;
        const int radius = 12;
        const float center = (size - 1) * 0.5f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float edgeX = Mathf.Max(0f, Mathf.Abs(x - center) - (center - radius));
                float edgeY = Mathf.Max(0f, Mathf.Abs(y - center) - (center - radius));
                float alpha = Mathf.Clamp01(radius + .5f - Mathf.Sqrt(edgeX * edgeX + edgeY * edgeY));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        roundedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Settings Rounded Surface",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        roundedTexture.SetPixels32(pixels);
        roundedTexture.Apply(false, true);
        return Sprite.Create(roundedTexture, new UnityEngine.Rect(0f, 0f, size, size), Vector2.one * .5f, 100f, 0,
            SpriteMeshType.FullRect, Vector4.one * (radius + 1));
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

    private static Vector2Int CurrentResolution() =>
        new Vector2Int(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));

    private static void ShowSlider(Slider slider, Text value, float next, Func<float, string> formatter)
    {
        slider.SetValueWithoutNotify(next);
        value.text = formatter(slider.value);
    }

    private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";
    private static string Multiplier(float value) => $"{value:F2}배";
    private static string Meters(float value) => $"{Mathf.RoundToInt(value)} m";

    private Font ResolveFont()
    {
        var style = Resources.Load<PickupFeedbackStyle>("NutNutPickupFeedbackStyle");
        if (style != null && HasKorean(style.Font)) return style.Font;
        var fallback = Font.CreateDynamicFontFromOSFont(new[]
        {
            "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Apple SD Gothic Neo", "Arial Unicode MS"
        }, 22);
        if (HasKorean(fallback))
        {
            ownsFont = true;
            return fallback;
        }
        if (fallback != null) Destroy(fallback);
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static bool HasKorean(Font candidate) =>
        candidate != null && candidate.HasCharacter('설') && candidate.HasCharacter('정') && candidate.HasCharacter('효');

    private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private sealed class SettingsSwitch
    {
        private readonly Toggle toggle;
        private readonly Image track;
        private readonly RectTransform knob;
        private readonly Text value;

        public SettingsSwitch(Toggle toggle, Image track, RectTransform knob, Text value)
        {
            this.toggle = toggle;
            this.track = track;
            this.knob = knob;
            this.value = value;
        }

        public void Show(bool enabled)
        {
            toggle.SetIsOnWithoutNotify(enabled);
            Paint(enabled);
        }

        public void Paint(bool enabled)
        {
            track.color = enabled ? Leaf : Track;
            knob.anchoredPosition = new Vector2(enabled ? 42f : 4f, -3f);
            value.text = enabled ? "켜짐" : "꺼짐";
        }
    }
}
