using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Presentation only. The controller owns applying, persisting and closing settings.
public sealed class SettingsView_TEMP : MonoBehaviour, ISettingsView
{
    private const float CardWidth = 936f;
    private const float CardHeight = 568f;
    private const float RailWidth = 184f;
    private const float ContentX = RailWidth + 28f;
    private const float ContentWidth = CardWidth - ContentX - 28f;
    private const float RowHeight = 64f;
    private const float ControlX = 204f;
    private const int ExitTabIndex = 3;

    private static readonly Color Paper = GamePanelStyle.Cream;
    private static readonly Color Ink = GamePanelStyle.Ink;
    private static readonly Color Leather = GamePanelStyle.Leather;
    private static readonly Color Walnut = GamePanelStyle.Walnut;
    private static readonly Color Field = new Color32(230, 204, 174, 255);
    private static readonly Color Divider = new Color32(207, 178, 150, 255);
    private static readonly Color MutedInk = new Color32(111, 84, 70, 255);
    private static readonly Color RailText = new Color32(234, 211, 187, 255);
    private static readonly string[] TabCaptions = { "그래픽", "사운드", "조작", "저장·종료" };

    private static readonly FullScreenMode[] ScreenModes =
    {
        FullScreenMode.ExclusiveFullScreen,
        FullScreenMode.FullScreenWindow,
        FullScreenMode.Windowed
    };

    private static readonly string[] KeyboardCaptions =
    {
        "앞으로 이동", "뒤로 이동", "왼쪽으로 이동", "오른쪽으로 이동", "점프", "조용히 이동", "상호작용·줍기·배치",
        "인벤토리", "아이템 회전", "아이템 사용", "퀵슬롯 1", "퀵슬롯 2", "퀵슬롯 3", "퀵슬롯 4", "퀵슬롯 5"
    };

    private GameObject overlay;
    [NonSerialized] private bool controlsBuilt;
    private Font mediumFont;
    private Font semiboldFont;
    private Sprite rounded;
    private RectTransform[] pages;
    private Button[] tabs;
    private Text[] tabLabels;
    private Text pageTitle;
    private RectTransform footer;
    private Button resetButton;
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
    private Button[] screenModeButtons;
    private Button[] graphicsPresetButtons;
    private Text graphicsPresetLabel;
    private SettingsResolutionDropdown resolutionDropdown;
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
    private Text googleLabel;
    private GameSaveSync cloud;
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

    public bool TryDismissPopup() => resolutionDropdown != null && resolutionDropdown.TryDismiss();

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
        googleLabel.text = cloud.CanCancelSignIn ? "로그인 취소" : cloud.Linked ? "Drive 동기화" : "Google 로그인";
        string storage = cloud.Linked ? "Google Drive에 연결됨" : "이 기기에 저장 중";
        cloudStatus.text = cloud.CanCancelSignIn ? "브라우저에서 Google 로그인을 완료하세요." :
            string.IsNullOrWhiteSpace(cloud.Status) ? storage : cloud.Status;
    }

    public void Refresh(float master, float bgm, float sfx, float sensitivity, FullScreenMode mode, Vector2Int resolution)
    {
        EnsureBuilt();
        ShowSlider(masterSlider, masterValue, master, Percent);
        ShowSlider(bgmSlider, bgmValue, bgm, Percent);
        ShowSlider(sfxSlider, sfxValue, sfx, Percent);
        ShowSlider(sensitivitySlider, sensitivityValue, sensitivity, Multiplier);

        int modeIndex = mode == FullScreenMode.MaximizedWindow ? 1 : Array.IndexOf(ScreenModes, mode);
        ShowSelected(screenModeButtons, modeIndex);
        if (!resolutions.Contains(resolution))
        {
            resolutions.Add(resolution);
            RefreshResolutionOptions();
        }
        resolutionDropdown.SetValueWithoutNotify(resolutions.IndexOf(resolution));
    }

    public void RefreshGraphics(int preset)
    {
        EnsureBuilt();
        ShowSelected(graphicsPresetButtons, preset);
        graphicsPresetLabel.text = preset < graphicsPresetButtons.Length ? "그래픽 품질" : "그래픽 품질 (사용자 지정)";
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
            keyButtons[i].targetGraphic.color = waiting ? Leather : Field;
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
        saveButton.targetGraphic.color = canSave ? Walnut : Field;
        saveButton.GetComponentInChildren<Text>().color = canSave ? Paper : MutedInk;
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
        if (cloud != null) cloud.Changed -= RefreshCloud;
        resolutions.Clear();
        mediumFont = Resources.Load<Font>("Paperlogy-5Medium");
        semiboldFont = GamePanelStyle.Current.Body;
        rounded = GamePanelStyle.Current.Surface;
        overlay = new GameObject("SettingsCanvas_TEMP", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        overlay.transform.SetParent(transform, false);

        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 20000;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1120, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var shade = Rect("Shade_TEMP", overlay.transform, 0f, 0f, 0f, 0f);
        Stretch(shade);
        Surface(shade, new Color(0.12f, 0.08f, 0.06f, 0.62f), false).raycastTarget = true;

        var edge = Rect("SettingsPanel_TEMP", shade, 0f, 0f, CardWidth, CardHeight);
        edge.anchorMin = edge.anchorMax = edge.pivot = Vector2.one * 0.5f;
        edge.anchoredPosition = Vector2.zero;
        Surface(edge, Walnut);
        var card = Rect("Paper", edge, RailWidth, 2f, CardWidth - RailWidth - 2f, CardHeight - 4f);
        Surface(card, Paper);
        Surface(Rect("Binding", card, 0f, 0f, 12f, CardHeight - 4f), Paper, false);

        var title = Label("Title", edge, "환경설정", 28, 24f, 20f, RailWidth - 40f, 44f);
        title.font = semiboldFont;
        title.color = Paper;
        pageTitle = Label("Page Title", edge, "", 28, ContentX, 20f, ContentWidth - 56f, 44f);
        pageTitle.font = semiboldFont;
        Rule(edge, ContentX, 77f, ContentWidth);

        string[] tabNames = { "Graphics", "Sound", "Controls", "Exit" };
        pages = new RectTransform[tabNames.Length];
        tabs = new Button[pages.Length];
        tabLabels = new Text[pages.Length];
        for (int index = 0; index < pages.Length; index++)
        {
            int pageIndex = index;
            tabs[index] = ButtonAt(edge, tabNames[index] + " Tab", TabCaptions[index], 12f,
                92f + index * 48f, RailWidth - 24f, 40f, Walnut, RailText, out tabLabels[index]);
            var label = tabLabels[index];
            label.rectTransform.anchoredPosition = new Vector2(16f, 0f);
            label.rectTransform.sizeDelta -= new Vector2(24f, 0f);
            label.alignment = TextAnchor.MiddleLeft;
            tabs[index].onClick.AddListener(() => SelectTab(pageIndex));
            pages[index] = Rect(tabNames[index] + " Page", edge, ContentX, 92f, ContentWidth,
                index == ExitTabIndex ? 448f : 380f);
        }

        cloud = GetComponent<GameSaveSync>();
        BuildGraphics(pages[0]);
        BuildSound(pages[1]);
        BuildControls(pages[2]);
        tabs[ExitTabIndex].gameObject.name = "ExitTab";
        BuildExit(pages[ExitTabIndex]);
        if (cloud != null) cloud.Changed += RefreshCloud;
        RefreshCloud();

        footer = Rect("Settings Actions", edge, ContentX, 484f, ContentWidth, 68f);
        Rule(footer, 0f, 0f, ContentWidth);
        actionStatus = Label("Actions Status", footer, "", 16, 0f, 8f, ContentWidth - 264f, 56f);
        actionStatus.color = MutedInk;
        resetButton = ButtonAt(edge, "Reset", "전체 기본값 복원", 16f, 504f, RailWidth - 32f, 40f,
            Leather, Paper, out _);
        applyButton = ButtonAt(footer, "Apply", "적용", ContentWidth - 240f, 20f, 100f, 40f, Field, Ink, out _);
        saveButton = ButtonAt(footer, "Save", "설정 저장", ContentWidth - 132f, 20f, 132f, 40f, Walnut, Paper, out _);
        closeButton = ButtonAt(edge, "Close", "닫기", CardWidth - 64f, 20f, 40f, 40f, Field, Ink, out _);
        GamePanelStyle.Current.SetCloseIcon(closeButton);
        var closeIcon = closeButton.targetGraphic.rectTransform;
        closeIcon.offsetMin = Vector2.one * 4f;
        closeIcon.offsetMax = Vector2.one * -4f;
        resetButton.onClick.AddListener(() => ResetRequested?.Invoke());
        applyButton.onClick.AddListener(() => ApplyRequested?.Invoke());
        saveButton.onClick.AddListener(() => SaveRequested?.Invoke());
        closeButton.onClick.AddListener(() => CloseRequested?.Invoke());
        SelectTab(0);
        overlay.SetActive(false);
        controlsBuilt = true;
    }

    private void BuildGraphics(Transform page)
    {
        screenModeButtons = ChoiceButtons(GraphicsGroup(page, 0, "Screen Mode", "화면 모드"),
            new[] { "전체화면", "테두리 없는 창", "창 모드" }, index => ScreenModeChanged?.Invoke(ScreenModes[index]));

        var row = GraphicsGroup(page, 1, "Resolution", "해상도");
        resolutionDropdown = BuildResolutionDropdown(row);
        resolutions.AddRange(Screen.resolutions.Select(value => new Vector2Int(value.width, value.height))
            .Where(value => value.x > 0 && value.y > 0).Distinct());
        var current = CurrentResolution();
        if (!resolutions.Contains(current)) resolutions.Add(current);
        RefreshResolutionOptions();
        resolutionDropdown.onValueChanged.AddListener(index => ResolutionChanged?.Invoke(resolutions[index]));

        var qualityRow = GraphicsGroup(page, 2, "Graphics Preset", "그래픽 품질");
        graphicsPresetLabel = qualityRow.GetComponentInChildren<Text>();
        graphicsPresetButtons = ChoiceButtons(qualityRow, new[] { "낮음", "보통", "높음" },
            index => GraphicsPresetChanged?.Invoke(index));
    }

    private SettingsResolutionDropdown BuildResolutionDropdown(Transform parent)
    {
        const float itemHeight = 36f;
        var field = Rect("Resolution Dropdown", parent, 0f, 36f, ContentWidth, 44f);
        var background = Surface(field, Field);
        background.raycastTarget = true;
        var dropdown = field.gameObject.AddComponent<SettingsResolutionDropdown>();
        dropdown.targetGraphic = background;
        dropdown.captionText = Label("Current Resolution", field, "", 18, 16f, 0f, ContentWidth - 68f, 44f);
        Label("Arrow", field, "▼", 16, ContentWidth - 44f, 0f, 36f, 44f, TextAnchor.MiddleCenter);

        var menu = Rect("Template", field, 0f, 0f, 0f, itemHeight * 5 + 4f);
        menu.anchorMin = Vector2.zero;
        menu.anchorMax = Vector2.right;
        menu.anchoredPosition = new Vector2(0f, -2f);
        Surface(menu, Walnut, false).raycastTarget = true;
        var scroll = menu.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = itemHeight;
        var viewport = Rect("Viewport", menu, 0f, 0f, 0f, 0f);
        Stretch(viewport);
        viewport.offsetMin = new Vector2(2f, 2f);
        viewport.offsetMax = new Vector2(-12f, -2f);
        Surface(viewport, Paper, false).raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect("Content", viewport, 0f, 0f, 0f, itemHeight);
        content.anchorMax = Vector2.one;
        scroll.viewport = viewport;
        scroll.content = content;

        var item = Rect("Option", content, 0f, 0f, 0f, itemHeight);
        item.anchorMax = Vector2.one;
        var itemBackground = Surface(item, Paper, false);
        itemBackground.raycastTarget = true;
        var toggle = item.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = itemBackground;
        toggle.graphic = Surface(Rect("Selected", item, 4f, 6f, 4f, itemHeight - 12f), Leather);
        dropdown.itemText = Label("Resolution", item, "", 17, 16f, 0f, ContentWidth - 48f, itemHeight);

        var bar = Rect("Scrollbar", menu, 0f, 0f, 10f, -4f);
        bar.anchorMin = Vector2.right;
        bar.anchorMax = bar.pivot = Vector2.one;
        bar.anchoredPosition = new Vector2(-2f, -2f);
        Surface(bar, Field, false).raycastTarget = true;
        var thumb = Rect("Handle", bar, 0f, 0f, 0f, 0f);
        Stretch(thumb);
        var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.targetGraphic = Surface(thumb, Leather);
        scrollbar.handleRect = thumb;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = scrollbar;

        dropdown.template = menu;
        dropdown.alphaFadeSpeed = .06f;
        menu.gameObject.SetActive(false);
        return dropdown;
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
        var hint = Label("Keyboard instructions", page, "변경할 키를 선택하세요. 이미 사용 중인 키는 서로 바뀝니다.",
            15, 0f, 65f, ContentWidth, 26f);
        hint.color = MutedInk;
        const float gap = 32f;
        const float rowHeight = 35f;
        const float keyWidth = 112f;
        float columnWidth = (ContentWidth - gap) * .5f;
        int firstColumnCount = (int)KeyboardAction.Inventory;
        for (int i = 0; i < keyLabels.Length; i++)
        {
            var action = (KeyboardAction)i;
            bool rightColumn = i >= firstColumnCount;
            int rowIndex = rightColumn ? i - firstColumnCount : i;
            var row = Rect(action + " Row", page, rightColumn ? columnWidth + gap : 0f,
                96f + rowIndex * rowHeight, columnWidth, rowHeight);
            Label(action + " Label", row, KeyboardCaptions[i], 16, 0f, 0f, columnWidth - keyWidth - 8f, 32f);
            keyButtons[i] = ButtonAt(row, action + " Key", "", columnWidth - keyWidth, 0f, keyWidth,
                31f, Field, Ink, out keyLabels[i]);
            keyLabels[i].fontSize = 15;
            keyButtons[i].onClick.AddListener(() => KeyBindingRequested?.Invoke(action));
        }
    }

    private void BuildExit(Transform page)
    {
        GroupLabel(page, "Game progress", "게임 진행", 25f);
        gameLoadButton = ButtonAt(page, "Load Game", "불러오기", ContentWidth - 304f, 18f, 148f, 44f, Field, Ink, out _);
        gameSaveButton = ButtonAt(page, "Save Game", "게임 저장", ContentWidth - 148f, 18f, 148f, 44f, Leather, Paper, out _);
        gameLoadButton.onClick.AddListener(() => cloud?.LoadGame());
        gameSaveButton.onClick.AddListener(() => cloud?.SaveGame());

        Rule(page, 0f, 96f, ContentWidth);
        GroupLabel(page, "Save account", "저장 계정", 135f);
        googleButton = ButtonAt(page, "Google Sign In", "Google 로그인", ContentWidth - 180f, 128f, 180f, 44f, Field, Ink, out googleLabel);
        var icon = Rect("Google", googleButton.transform, 12f, 10f, 24f, 24f).gameObject.AddComponent<Image>();
        icon.sprite = Resources.Load<Sprite>("GoogleSignIn");
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        googleLabel.rectTransform.anchoredPosition = new Vector2(36f, 0f);
        googleLabel.rectTransform.sizeDelta -= new Vector2(40f, 0f);
        googleButton.onClick.AddListener(() => cloud?.ConnectOrSync());
        logoutButton = ButtonAt(page, "Sign out", "로그아웃", ContentWidth - 304f, 128f, 116f, 44f, Field, Ink, out _);
        logoutButton.onClick.AddListener(() => cloud?.Disconnect());
        cloudStatus = Label("Cloud save status", page, "", 16, 0f, 188f, ContentWidth, 100f, TextAnchor.UpperLeft);
        cloudStatus.color = MutedInk;

        Rule(page, 0f, 304f, ContentWidth);
        GroupLabel(page, "Leave game", "나가기", 343f);
        returnToTitleButton = ButtonAt(page, "ReturnToTitle", "타이틀로 돌아가기", ContentWidth - 304f, 336f,
            180f, 44f, Field, Ink, out _);
        var quitButton = ButtonAt(page, "QuitGame", "게임 종료", ContentWidth - 116f, 336f,
            116f, 44f, Field, Ink, out _);
        returnToTitleButton.gameObject.name = "ReturnToTitle";
        quitButton.gameObject.name = "QuitGame";
        returnToTitleButton.onClick.AddListener(() => ReturnToTitleRequested?.Invoke());
        quitButton.onClick.AddListener(() => QuitRequested?.Invoke());
    }

    private void SelectTab(int index)
    {
        if (index != 2) KeyBindingRequested?.Invoke(null);
        activeTab = index;
        pageTitle.text = TabCaptions[index];
        footer.gameObject.SetActive(index != ExitTabIndex);
        resetButton.gameObject.SetActive(index != ExitTabIndex);
        for (int page = 0; page < pages.Length; page++)
        {
            bool selected = page == index;
            pages[page].gameObject.SetActive(selected);
            tabs[page].targetGraphic.color = selected ? Paper : Walnut;
            tabLabels[page].color = selected ? Ink : RailText;
            tabLabels[page].font = selected ? semiboldFont : mediumFont;
        }
    }

    private RectTransform Row(Transform parent, int index, string id, string caption)
    {
        var row = Rect(id + " Row", parent, 0f, index * RowHeight, ContentWidth, RowHeight);
        Label(id + " label", row, caption, 18, 0f, 0f, ControlX - 16f, RowHeight);
        Rule(row, 0f, RowHeight - 1f, ContentWidth);
        return row;
    }

    private void Rule(Transform parent, float x, float y, float width) =>
        Surface(Rect("Divider", parent, x, y, width, 1f), Divider, false);

    private Text GroupLabel(Transform parent, string id, string caption, float y)
    {
        var label = Label(id + " label", parent, caption, 19, 0f, y, ContentWidth, 30f);
        label.font = semiboldFont;
        return label;
    }

    private RectTransform GraphicsGroup(Transform page, int index, string id, string caption)
    {
        var row = Rect(id + " Row", page, 0f, 10f + index * 120f, ContentWidth, 100f);
        GroupLabel(row, id, caption, 0f);
        if (index < 2) Rule(row, 0f, 100f, ContentWidth);
        return row;
    }

    private Button[] ChoiceButtons(RectTransform row, string[] choices, Action<int> select)
    {
        const float gap = 8f;
        float width = (ContentWidth - (choices.Length - 1) * gap) / choices.Length;
        var buttons = new Button[choices.Length];
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            buttons[i] = ButtonAt(row, choices[i], choices[i], i * (width + gap), 36f,
                width, 44f, Field, Ink, out _);
            buttons[i].onClick.AddListener(() => select(index));
        }
        return buttons;
    }

    private static void ShowSelected(Button[] buttons, int selected)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            buttons[i].targetGraphic.color = i == selected ? Leather : Field;
            buttons[i].GetComponentInChildren<Text>().color = i == selected ? Paper : Ink;
        }
    }

    private Slider SliderRow(Transform parent, int index, string id, string caption, float min, float max,
        Func<float, string> formatter, Action<float> onChanged, out Text valueLabel)
    {
        var row = Row(parent, index, id, caption);
        var root = Rect(id + " Slider", row, ControlX, 10f, ContentWidth - ControlX - 80f, 44f);
        Surface(root, new Color(1f, 1f, 1f, .01f), false).raycastTarget = true;
        var rail = Rect("Rail", root, 0f, 0f, -16f, 6f);
        rail.anchorMin = new Vector2(0f, 0.5f);
        rail.anchorMax = new Vector2(1f, 0.5f);
        rail.pivot = Vector2.one * 0.5f;
        rail.anchoredPosition = Vector2.zero;
        Surface(rail, Divider);
        var fill = Rect("Fill", rail, 0f, 0f, 0f, 0f);
        Stretch(fill);
        Surface(fill, Leather);
        // Slider drives its handle to stretch vertically across this area.
        var handleArea = Rect("Handle Area", root, 0f, 0f, -16f, 16f);
        handleArea.anchorMin = new Vector2(0f, .5f);
        handleArea.anchorMax = new Vector2(1f, .5f);
        handleArea.pivot = Vector2.one * .5f;
        handleArea.anchoredPosition = Vector2.zero;
        var handle = Rect("Handle", handleArea, 0f, 0f, 16f, 0f);
        handle.anchorMin = handle.anchorMax = handle.pivot = Vector2.one * 0.5f;
        handle.anchoredPosition = Vector2.zero;
        var handleImage = Surface(handle, Leather);
        var slider = root.gameObject.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        var value = Label(id + " value", row, "", 17, ContentWidth - 76f, 0f, 76f, RowHeight,
            TextAnchor.MiddleRight);
        value.font = semiboldFont;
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
        const float width = 108f;
        var root = Rect(id + " Toggle", row, ContentWidth - width, 10f, width, 44f);
        var background = Surface(root, Field);
        background.raycastTarget = true;
        var rail = Surface(Rect("Track", root, 56f, 10f, 44f, 24f), MutedInk);
        var knob = Rect("Knob", rail.rectTransform, 4f, 4f, 16f, 16f);
        Surface(knob, Paper);
        var label = Label("Value", root, "", 16, 4f, 0f, 52f, 44f, TextAnchor.MiddleCenter);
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

    private Button ButtonAt(Transform parent, string name, string caption, float x, float y, float width, float height,
        Color background, Color foreground, out Text label)
    {
        var root = Rect(name + " Button", parent, x, y, width, height);
        var surface = Surface(root, background);
        surface.raycastTarget = true;
        label = Label("Caption", root, caption, 17, 0f, 0f, width, height, TextAnchor.MiddleCenter);
        label.color = foreground;
        label.font = mediumFont;
        var button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        var colors = button.colors;
        colors.highlightedColor = colors.selectedColor = new Color32(232, 218, 203, 255);
        colors.pressedColor = new Color32(203, 184, 163, 255);
        colors.disabledColor = new Color32(209, 200, 190, 220);
        button.colors = colors;
        return button;
    }

    private Text Label(string name, Transform parent, string text, int size, float x, float y, float width, float height,
        TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        var rect = Rect(name, parent, x, y, width, height);
        var label = rect.gameObject.AddComponent<Text>();
        label.text = text;
        label.font = mediumFont;
        label.fontSize = size;
        label.color = Ink;
        label.alignment = anchor;
        label.verticalOverflow = VerticalWrapMode.Truncate;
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
            image.pixelsPerUnitMultiplier = 3f;
        }
        return image;
    }

    private void RefreshResolutionOptions()
    {
        resolutions.Sort((left, right) =>
        {
            int area = ((long)right.x * right.y).CompareTo((long)left.x * left.y);
            if (area != 0) return area;
            int width = right.x.CompareTo(left.x);
            return width != 0 ? width : right.y.CompareTo(left.y);
        });
        resolutionDropdown.ClearOptions();
        resolutionDropdown.AddOptions(resolutions.Select(size => $"{size.x} × {size.y}").ToList());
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
            track.color = enabled ? Leather : MutedInk;
            knob.anchoredPosition = new Vector2(enabled ? 24f : 4f, -4f);
            value.text = enabled ? "켜짐" : "꺼짐";
        }
    }
}
