using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TitleMenu_TEMP : MonoBehaviour
{
    private static readonly Color Forest = new Color32(23, 54, 46, 255);
    private static readonly Color DarkGreen = new Color32(39, 82, 66, 255);
    private static readonly Color Cream = new Color32(249, 239, 211, 255);
    private static readonly Color Ink = new Color32(41, 54, 46, 255);
    private static readonly Color Brass = new Color32(224, 183, 103, 255);

    [SerializeField] private bool sandboxPreview;
    [SerializeField] private Sprite titleImage;
    [SerializeField] private AudioClip titleBgm;
    [SerializeField] private Font titleFont;

    public event Action OnStartRequested;
    public bool HasRequestedStart { get; private set; }
    public int StartRequestCount => HasRequestedStart ? 1 : 0;

    private GameObject canvasRoot;
    private CanvasGroup menu;
    private Button startButton;
    private Button settingsButton;
    private Text startLabel;
    private GameObject previousSelection;
    private AudioSource music;
    private Font font;
    private bool ownsFont;
    private bool focusPending;

    private void Awake()
    {
        font = ResolveFont();
        BuildView();
    }

    private void OnEnable() => SetVisible(!sandboxPreview);

    private void OnDisable()
    {
        if (canvasRoot != null) SetVisible(false);
    }

    private void OnDestroy()
    {
        if (canvasRoot != null) Destroy(canvasRoot);
        if (music != null) Destroy(music);
        if (ownsFont && font != null) Destroy(font);
    }

    private void Update()
    {
        if (sandboxPreview && !SettingsController.IsOpen && Keyboard.current?.f9Key.wasPressedThisFrame == true)
            SetVisible(!canvasRoot.activeSelf);
    }

    private void LateUpdate()
    {
        if (!canvasRoot.activeSelf) return;
        SyncModalInput();
        if (!focusPending || SettingsController.IsOpen || EventSystem.current == null) return;

        var preferredButton = HasRequestedStart ? settingsButton : startButton;
        EventSystem.current.SetSelectedGameObject(preferredButton.gameObject);
        focusPending = false;
    }

    public bool RequestStart()
    {
        if (!CanUseTitle() || HasRequestedStart) return false;

        HasRequestedStart = true;
        startButton.interactable = false;
        startLabel.text = "시작 요청 완료";
        OnStartRequested?.Invoke();
        return true;
    }

    private void OpenSettings()
    {
        if (CanUseTitle() && SettingsController.TryOpen()) SyncModalInput();
    }

    private void QuitGame()
    {
        if (CanUseTitle()) Application.Quit();
    }

    private bool CanUseTitle() =>
        isActiveAndEnabled && canvasRoot != null && canvasRoot.activeInHierarchy && !SettingsController.IsOpen;

    private void SyncModalInput()
    {
        bool acceptsInput = !SettingsController.IsOpen;
        if (menu.interactable == acceptsInput) return;
        menu.interactable = acceptsInput;
        menu.blocksRaycasts = acceptsInput;
    }

    private void SetVisible(bool visible)
    {
        if (canvasRoot.activeSelf == visible) return;

        var eventSystem = EventSystem.current;
        if (visible)
        {
            previousSelection = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            canvasRoot.SetActive(true);
            SyncModalInput();
            focusPending = true;
            PlayMusic();
            return;
        }

        var selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        if (!SettingsController.IsOpen && selected != null && selected.transform.IsChildOf(canvasRoot.transform))
        {
            var selection = previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null;
            eventSystem.SetSelectedGameObject(selection);
        }
        previousSelection = null;
        focusPending = false;
        canvasRoot.SetActive(false);
        if (music != null) music.Stop();
    }

    private void PlayMusic()
    {
        if (titleBgm == null) return;
        if (music == null) music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.spatialBlend = 0f;
        music.loop = true;
        music.clip = titleBgm;
        music.Play();
    }

    private void BuildView()
    {
        canvasRoot = new GameObject("TitleCanvas_TEMP", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasRoot.transform.SetParent(transform, false);
        var canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 15000;
        var scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.referenceResolution = new Vector2(1280f, 800f);

        var backdrop = Rect("Backdrop", canvasRoot.transform, Vector2.zero, Vector2.zero);
        Stretch(backdrop);
        Fill(backdrop, Forest, true);
        if (titleImage != null)
        {
            var artwork = Rect("Title Image", backdrop, Vector2.zero, Vector2.zero);
            Stretch(artwork);
            var image = Fill(artwork, Color.white);
            image.sprite = titleImage;
            image.preserveAspect = true;
            var shade = Rect("Art Shade", backdrop, Vector2.zero, Vector2.zero);
            Stretch(shade);
            Fill(shade, new Color(0.06f, 0.14f, 0.11f, 0.7f));
        }

        var panel = Rect("Title Menu", backdrop, new Vector2(480f, 500f), Vector2.zero);
        Fill(panel, Cream);
        var shadow = panel.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.32f);
        shadow.effectDistance = new Vector2(0f, -7f);
        menu = panel.gameObject.AddComponent<CanvasGroup>();

        Label("Game Name", panel, "NutNut", 88, new Vector2(398f, 140f), new Vector2(0f, 144f), Forest);
        Fill(Rect("Title Rule", panel, new Vector2(69f, 4f), new Vector2(0f, 69f)), Brass);
        startButton = BuildButton(panel, "Start Button", "게임 시작", 8f, true, out startLabel);
        settingsButton = BuildButton(panel, "Settings Button", "환경설정", -67f, false, out _);
        var quitButton = BuildButton(panel, "Quit Button", "종료", -142f, false, out _);

        SetNavigation(startButton, quitButton, settingsButton);
        SetNavigation(settingsButton, startButton, quitButton);
        SetNavigation(quitButton, settingsButton, startButton);
        startButton.onClick.AddListener(() => RequestStart());
        settingsButton.onClick.AddListener(OpenSettings);
        quitButton.onClick.AddListener(QuitGame);
        canvasRoot.SetActive(false);
    }

    private Button BuildButton(Transform parent, string name, string caption, float y, bool primary, out Text label)
    {
        var rect = Rect(name, parent, new Vector2(328f, 57f), new Vector2(0f, y));
        var image = Fill(rect, Color.white, true);
        var edge = rect.gameObject.AddComponent<Outline>();
        edge.effectColor = primary ? Forest : (Color)new Color32(134, 120, 85, 255);
        edge.effectDistance = new Vector2(1f, -1f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = primary ? DarkGreen : (Color)new Color32(243, 228, 192, 255);
        colors.highlightedColor = primary ? new Color32(49, 107, 83, 255) : new Color32(254, 241, 209, 255);
        colors.pressedColor = primary ? Forest : (Color)new Color32(216, 193, 145, 255);
        colors.selectedColor = primary ? new Color32(49, 107, 83, 255) : new Color32(253, 215, 147, 255);
        colors.disabledColor = new Color32(103, 119, 107, 255);
        colors.fadeDuration = 0.1f;
        button.colors = colors;
        label = Label("Label", rect, caption, 26, new Vector2(292f, 48f), Vector2.zero, primary ? Cream : Ink);
        return button;
    }

    private static void SetNavigation(Button button, Button above, Button below)
    {
        button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = above, selectOnDown = below };
    }

    private Text Label(string name, Transform parent, string caption, int size, Vector2 dimensions, Vector2 position, Color color)
    {
        var rect = Rect(name, parent, dimensions, position);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.text = caption;
        label.color = color;
        label.alignment = TextAnchor.MiddleCenter;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    private Font ResolveFont()
    {
        if (HasKorean(titleFont)) return titleFont;
        var style = Resources.Load<PickupFeedbackStyle>("NutNutPickupFeedbackStyle");
        if (style != null && HasKorean(style.Font)) return style.Font;

        var fallback = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR", "Apple SD Gothic Neo" }, 24);
        if (HasKorean(fallback))
        {
            ownsFont = true;
            return fallback;
        }
        if (fallback != null) Destroy(fallback);
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static bool HasKorean(Font candidate) =>
        candidate != null && candidate.HasCharacter('게') && candidate.HasCharacter('환') && candidate.HasCharacter('종');

    private static RectTransform Rect(string name, Transform parent, Vector2 dimensions, Vector2 position)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
        rect.sizeDelta = dimensions;
        rect.anchoredPosition = position;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Image Fill(RectTransform rect, Color color, bool raycast = false)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }
}
