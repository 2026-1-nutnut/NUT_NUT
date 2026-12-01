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

    private static readonly Color Paper = GamePanelStyle.Cream;
    private static readonly Color Ink = GamePanelStyle.Ink;
    private static readonly Color Leather = GamePanelStyle.Leather;
    private static readonly Color Tan = GamePanelStyle.Tan;
    private static readonly Color RowA = new Color32(250, 234, 211, 255);
    private static readonly Color RowB = new Color32(238, 213, 183, 255);
    private static readonly Color Track = new Color32(188, 147, 117, 255);
    private static readonly Color Edge = GamePanelStyle.Walnut;

    private static readonly FullScreenMode[] ScreenModes =
    {
        FullScreenMode.ExclusiveFullScreen,
        FullScreenMode.FullScreenWindow,
        FullScreenMode.Windowed
    };

    private static readonly string[] KeyboardCaptions =
    {
        "앞으로 이동", "뒤로 이동", "왼쪽으로 이동", "오른쪽으로 이동", "점프", "조용히 이동", "상호작용 / 줍기 / 배치",
        "인벤토리", "아이템 회전", "아이템 사용", "퀵슬롯 1", "퀵슬롯 2", "퀵슬롯 3", "퀵슬롯 4", "퀵슬롯 5"
    };

    private GameObject overlay;
    [NonSerialized] private bool controlsBuilt;
    private Font font;
    private Sprite rounded;
    private RectTransform[] pages;
    private Button[] tabs;
    private Text[] tabLabels;
    private int activeTab;

    private Slider masterSlider;
    private Slider bgmSlider;
    private Slider sfxSlider;
    private Slider alertSlider;
    private Slider sensitivitySlider;
    private Text masterValue;
    private Text bgmValue;
    private Text sfxValue;
    private Text alertValue;
    private Text sensitivityValue;
    private Dropdown screenModeDropdown;
    private Dropdown resolutionDropdown;
    private Dropdown graphicsPresetDropdown;
    private SettingsSwitch muteSwitch;
    private readonly Text[] keyLabels = new Text[KeyboardBindings.ActionCount];
    private readonly Button[] keyButtons = new Button[KeyboardBindings.ActionCount];
    private Button applyButton;
    private Button saveButton;
    private Button closeButton;
    private Button returnToTitleButton;
    private Text actionStatus;
    private Button googleButton, logoutButton, gameSaveButton, gameLoadButton;
    private Text cloudStatus;
    private GameSaveSync cloud;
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
    public event Action<bool> MuteAllChanged;
    public event Action<KeyboardAction?> KeyBindingRequested;
    public event Action ResetRequested;
    public event Action ApplyRequested;
    public event Action SaveRequested;
    public event Action CloseRequested;
    public event Action ReturnToTitleRequested;
    public event Action QuitRequested;

    public void Show()
    {
        EnsureBuilt();
        RefreshCloud();
        overlay.SetActive(true);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(tabs[activeTab].gameObject);
    }

    public void Hide()
    {
        if (overlay != null && overlay.activeSelf && cloud != null) cloud.CancelSignIn();
        if (overlay != null) overlay.SetActive(false);
    }

    private void OnDisable() => Hide();

    private void OnDestroy()
    {
        if (cloud != null) cloud.Changed -= RefreshCloud;
    }

    private void RefreshCloud()
    {
        if (cloud == null || googleButton == null) return;
        googleButton.interactable = cloud.CanCancelSignIn || !cloud.Busy;
        gameSaveButton.interactable = gameLoadButton.interactable = !cloud.Busy;
        logoutButton.gameObject.SetActive(cloud.AccountSlot);
        logoutButton.interactable = !cloud.Busy;
        cloudStatus.text = cloud.CanCancelSignIn ? "Google 버튼을 다시 눌러 로그인 취소" :
            cloud.Status ?? (cloud.Linked ? "Google Drive 세이브" : "기기 세이브 · Google로 로그인");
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

    public void RefreshGraphics(int preset)
    {
        EnsureBuilt();
        shownGraphicsPreset = Mathf.Clamp(preset, 0, CustomPreset);
        graphicsPresetDropdown.SetValueWithoutNotify(shownGraphicsPreset);
    }

    public void RefreshSound(bool muted, float alertVolume)
    {
        EnsureBuilt();
        muteSwitch.Show(muted);
        ShowSlider(alertSlider, alertValue, alertVolume, Percent);
    }

    public void RefreshKeyBindings(KeyboardBindings bindings, KeyboardAction? capturing)
    {
        EnsureBuilt();
        for (int i = 0; i < keyLabels.Length; i++)
        {
            var action = (KeyboardAction)i;
            bool waiting = capturing == action;
            keyLabels[i].text = waiting ? "키 입력 대기" : bindings.Label(action);
            keyLabels[i].color = waiting ? Paper : Ink;
            keyButtons[i].targetGraphic.color = waiting ? Leather : Tan;
        }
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
        if (controlsBuilt && overlay != null) return;
        // Runtime button listeners and the switch wrapper don't survive an assembly reload.
        if (overlay != null)
        {
            overlay.SetActive(false);
            Destroy(overlay);
        }
        resolutions.Clear();
        if (font == null) font = GamePanelStyle.Current.Body;
        rounded = GamePanelStyle.Current.Surface;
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
        Surface(shade, new Color(0.12f, 0.08f, 0.06f, 0.62f), false).raycastTarget = true;

        var edge = Rect("SettingsPanel_TEMP", shade, 0f, 0f, CardWidth, CardHeight);
        edge.anchorMin = edge.anchorMax = edge.pivot = Vector2.one * 0.5f;
        edge.anchoredPosition = Vector2.zero;
        Surface(edge, Edge);
        var card = Rect("Paper", edge, 2f, 2f, CardWidth - 4f, CardHeight - 4f);
        Surface(card, Paper);
        Surface(Rect("Header", card, 12f, 10f, CardWidth - 28f, 65f), GamePanelStyle.Walnut);
        var title = Label("Title", card, "환경설정", 34, 32, 15, 150, 54);
        title.font = GamePanelStyle.Current.Heading;
        title.color = Paper;
        cloud = GetComponent<GameSaveSync>();
        cloudStatus = Label("Cloud save status", card, "", 17, 186, 16, 303, 53, TextAnchor.MiddleRight);
        cloudStatus.resizeTextForBestFit = true;
        cloudStatus.resizeTextMinSize = 13;
        cloudStatus.resizeTextMaxSize = 17;
        cloudStatus.verticalOverflow = VerticalWrapMode.Truncate;
        cloudStatus.color = Paper;
        logoutButton = ButtonAt(card, "Sign out", "로그아웃", 499, 22, 80, 40, Tan, Ink, out var logoutLabel);
        logoutLabel.fontSize = 17;
        gameLoadButton = ButtonAt(card, "Load Game", "불러오기", 587, 22, 84, 40, Tan, Ink, out var loadLabel);
        gameSaveButton = ButtonAt(card, "Save Game", "게임 저장", 679, 22, 85, 40, Tan, Ink, out var saveLabel);
        loadLabel.fontSize = saveLabel.fontSize = 17;
        gameLoadButton.onClick.AddListener(() => cloud?.LoadGame());
        gameSaveButton.onClick.AddListener(() => cloud?.SaveGame());
        var google = Rect("Google Sign In", card, 772, 20, 46, 46);
        var icon = google.gameObject.AddComponent<Image>();
        icon.sprite = Resources.Load<Sprite>("GoogleSignIn");
        googleButton = google.gameObject.AddComponent<Button>();
        googleButton.targetGraphic = icon;
        googleButton.onClick.AddListener(() => cloud?.ConnectOrSync());
        logoutButton.onClick.AddListener(() => cloud?.Disconnect());
        if (cloud != null) cloud.Changed += RefreshCloud;
        RefreshCloud();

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
                85f, tabWidth, 44f, Tan, Ink, out tabLabels[index]);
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
        var reset = ButtonAt(card, "Reset", "기본값", 32f, 636f, 140f, 46f, Tan, Ink, out _);
        applyButton = ButtonAt(card, "Apply", "적용", 580f, 636f, 136f, 46f, Tan, Ink, out _);
        saveButton = ButtonAt(card, "Save", "설정 저장", 732f, 636f, 136f, 46f, Leather, Paper, out _);
        closeButton = ButtonAt(card, "Close", "닫기", 829f, 14f, 58f, 58f, RowB, Ink, out _);
        GamePanelStyle.Current.SetCloseIcon(closeButton);
        reset.onClick.AddListener(() => ResetRequested?.Invoke());
        applyButton.onClick.AddListener(() => ApplyRequested?.Invoke());
        saveButton.onClick.AddListener(() => SaveRequested?.Invoke());
        closeButton.onClick.AddListener(() => CloseRequested?.Invoke());
        overlay.SetActive(false);
        controlsBuilt = true;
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
        Label("Keyboard instructions", page, "키를 선택한 뒤 새 키를 누르세요. 이미 쓰는 키는 두 동작의 키를 맞바꿉니다.",
            18, 16f, 53f, ContentWidth - 32f, 32f);

        const float gap = 12f;
        const float rowHeight = 40f;
        float columnWidth = (ContentWidth - gap) * .5f;
        int firstColumnCount = (int)KeyboardAction.Inventory;
        for (int i = 0; i < keyLabels.Length; i++)
        {
            var action = (KeyboardAction)i;
            bool rightColumn = i >= firstColumnCount;
            int rowIndex = rightColumn ? i - firstColumnCount : i;
            var row = Rect(action + " Row", page, rightColumn ? columnWidth + gap : 0f,
                90f + rowIndex * rowHeight, columnWidth, rowHeight - 3f);
            Surface(row, rowIndex % 2 == 0 ? RowA : RowB);
            Label(action + " Label", row, KeyboardCaptions[i], 19, 13f, 0f, 226f, rowHeight - 3f);
            keyButtons[i] = ButtonAt(row, action + " Key", "", columnWidth - 167f, 2f, 159f,
                rowHeight - 7f, Tan, Ink, out keyLabels[i]);
            keyButtons[i].onClick.AddListener(() => KeyBindingRequested?.Invoke(action));
        }
    }

    private void BuildExit(Transform page)
    {
        const float buttonWidth = 344f;
        const float buttonHeight = 58f;
        const float buttonX = (ContentWidth - buttonWidth) / 2f;
        returnToTitleButton = ButtonAt(page, "ReturnToTitle", "타이틀로 돌아가기", buttonX, 56f,
            buttonWidth, buttonHeight, Leather, Paper, out _);
        var quitButton = ButtonAt(page, "QuitGame", "게임 종료하기", buttonX, 132f,
            buttonWidth, buttonHeight, Tan, Ink, out _);
        returnToTitleButton.gameObject.name = "ReturnToTitle";
        quitButton.gameObject.name = "QuitGame";
        returnToTitleButton.onClick.AddListener(() => ReturnToTitleRequested?.Invoke());
        quitButton.onClick.AddListener(() => QuitRequested?.Invoke());
    }

    private void SelectTab(int index)
    {
        if (index != 2) KeyBindingRequested?.Invoke(null);
        activeTab = index;
        for (int page = 0; page < pages.Length; page++)
        {
            bool selected = page == index;
            pages[page].gameObject.SetActive(selected);
            ((Image)tabs[page].targetGraphic).color = selected ? Leather : Tan;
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
        Surface(fill, Leather);
        var handleArea = Rect("Handle Area", root, 0f, 0f, 0f, 0f);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(10f, 0f);
        handleArea.offsetMax = new Vector2(-10f, 0f);
        var handle = Rect("Handle", handleArea, 0f, 0f, 24f, 24f);
        handle.anchorMin = handle.anchorMax = handle.pivot = Vector2.one * 0.5f;
        handle.anchoredPosition = Vector2.zero;
        var handleImage = Surface(handle, Leather);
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
        colors.highlightedColor = Tan;
        colors.selectedColor = Tan;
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
            track.color = enabled ? Leather : Track;
            knob.anchoredPosition = new Vector2(enabled ? 42f : 4f, -3f);
            value.text = enabled ? "켜짐" : "꺼짐";
        }
    }
}
