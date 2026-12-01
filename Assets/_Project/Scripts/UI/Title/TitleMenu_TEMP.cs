using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TitleMenu_TEMP : MonoBehaviour
{
    private const float MusicFadeSeconds = 1.5f;
    [SerializeField] private bool sandboxPreview;
    [SerializeField] private Sprite titleImage;
    [SerializeField] private AudioClip titleBgm;
    [SerializeField] private Font titleFont;

    public event Action OnStartRequested;
    public static bool IsVisible { get; private set; }
    public bool HasRequestedStart { get; private set; }
    public int StartRequestCount { get; private set; }

    private GameObject canvasRoot;
    private CanvasGroup menu;
    private Button startButton;
    private Button settingsButton;
    private Button quitButton;
    private GameObject previousSelection;
    private AudioSource music;
    private AudioSource menuSounds;
    private AudioClip generatedMusic;
    private AudioClip selectSound;
    private Font font;
    private bool ownsFont;
    private bool focusPending;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private TitleScreenFade transitionFade;
    private Coroutine transitionRoutine;
    private Func<bool> requestSceneStart;
    private SceneLoader sceneLoader;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetVisibility() => IsVisible = false;

    private void Awake()
    {
        font = ResolveFont();
        BuildView();
    }

    private void OnEnable() => SetVisible(!sandboxPreview);

    private void OnDisable()
    {
        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
        }
        if (transitionFade != null)
        {
            transitionFade.Cancel();
            transitionFade = null;
        }
        if (canvasRoot != null) SetVisible(false);
    }

    private void OnDestroy()
    {
        if (canvasRoot != null) Destroy(canvasRoot);
        SettingsAudioGain.Unbind(music);
        SettingsAudioGain.Unbind(menuSounds);
        if (music != null) Destroy(music);
        if (menuSounds != null) Destroy(menuSounds);
        if (generatedMusic != null) Destroy(generatedMusic);
        if (selectSound != null) Destroy(selectSound);
        if (ownsFont && font != null) Destroy(font);
    }

    private void Update()
    {
        if (sandboxPreview && !TitleScreenFade.IsActive && !SettingsController.IsOpen &&
            Keyboard.current?.f9Key.wasPressedThisFrame == true)
            SetVisible(!canvasRoot.activeSelf);
    }

    private void LateUpdate()
    {
        if (!canvasRoot.activeSelf) return;
        SyncModalInput();
        if (!focusPending || TitleScreenFade.IsActive || SettingsController.IsOpen || EventSystem.current == null) return;

        var preferredButton = HasRequestedStart ? settingsButton : startButton;
        EventSystem.current.SetSelectedGameObject(preferredButton.gameObject);
        focusPending = false;
    }

    public bool RequestStart()
    {
        if (!CanUseTitle() || HasRequestedStart) return false;
        if (!sandboxPreview && (requestSceneStart == null || sceneLoader == null)) return false;

        HasRequestedStart = true;
        StartRequestCount++;
        transitionFade = TitleScreenFade.Begin();
        startButton.interactable = false;
        SyncModalInput();
        PlaySelectionSound();
        if (!sandboxPreview && SoundManager.Instance != null) SoundManager.Instance.StopBgm(MusicFadeSeconds);
        transitionRoutine = StartCoroutine(TransitionToGame(transitionFade));
        return true;
    }

    internal void ConfigureSceneStart(Func<bool> requestStart, SceneLoader loader)
    {
        requestSceneStart = requestStart;
        sceneLoader = loader;
    }

    private IEnumerator TransitionToGame(TitleScreenFade fade)
    {
        float musicFadeEndsAt = Time.realtimeSinceStartup + MusicFadeSeconds;
        yield return fade.DipToBlack();
        while (!sandboxPreview && SoundManager.Instance != null && Time.realtimeSinceStartup < musicFadeEndsAt)
            yield return null;

        // From here the overlay owns the transition and may outlive the title scene.
        transitionFade = null;
        transitionRoutine = null;
        if (sandboxPreview)
        {
            SetVisible(false);
            fade.Reveal();
            NotifyStartRequested();
        }
        else
        {
            fade.LoadAndReveal(sceneLoader, requestSceneStart, NotifyStartRequested, RestoreAfterFailedStart);
        }
    }

    private void NotifyStartRequested() => OnStartRequested?.Invoke();

    private void RestoreAfterFailedStart()
    {
        if (this == null || !isActiveAndEnabled) return;
        ResetStartRequest();
        focusPending = true;
        PlayMusic();
    }

    private void OpenSettings()
    {
        if (!CanUseTitle() || !SettingsController.TryOpen()) return;
        PlaySelectionSound();
        SyncModalInput();
    }

    private void QuitGame()
    {
        if (!CanUseTitle()) return;
        transitionFade = TitleScreenFade.Begin();
        SyncModalInput();
        transitionRoutine = StartCoroutine(FadeAndQuit(transitionFade));
    }

    private IEnumerator FadeAndQuit(TitleScreenFade fade)
    {
        yield return fade.DipToBlack();
        yield return null;
        QuitApplication();
    }

    internal static void QuitApplication()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private bool CanUseTitle() =>
        isActiveAndEnabled && canvasRoot != null && canvasRoot.activeInHierarchy &&
        !TitleScreenFade.IsActive && !SettingsController.IsOpen;

    private void SyncModalInput()
    {
        bool acceptsInput = !TitleScreenFade.IsActive && !SettingsController.IsOpen;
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
            previousTimeScale = Time.timeScale;
            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            if (sandboxPreview)
            {
                foreach (var inventory in FindObjectsByType<InventoryToggle>(FindObjectsSortMode.None))
                    if (inventory.IsVisible) inventory.Close();
                Time.timeScale = 0f;
            }
            ResetStartRequest();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            previousSelection = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            canvasRoot.SetActive(true);
            IsVisible = true;
            SyncModalInput();
            focusPending = true;
            PlayMusic();
            return;
        }

        SettingsController.CloseIfOpen();
        if (sandboxPreview) Time.timeScale = previousTimeScale;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        var selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
        if (!SettingsController.IsOpen && selected != null && selected.transform.IsChildOf(canvasRoot.transform))
        {
            var selection = previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null;
            eventSystem.SetSelectedGameObject(selection);
        }
        previousSelection = null;
        focusPending = false;
        canvasRoot.SetActive(false);
        IsVisible = false;
        if (music != null) music.Stop();
        if (!sandboxPreview && !HasRequestedStart && SoundManager.Instance != null)
            SoundManager.Instance.StopBgm(MusicFadeSeconds);
    }

    private void ResetStartRequest()
    {
        HasRequestedStart = false;
        startButton.interactable = true;
    }

    private void PlayMusic()
    {
        if (titleBgm == null) titleBgm = Resources.Load<AudioClip>("NutNutMusic/Music_Bootstrap");
        if (!sandboxPreview && titleBgm != null && SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayBgm(titleBgm, MusicFadeSeconds);
            return;
        }
        if (music == null)
        {
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.spatialBlend = 0f;
            music.loop = true;
            SettingsAudioGain.Bind(music, SettingsAudioChannel.Bgm);
        }
        if (titleBgm == null && generatedMusic == null) generatedMusic = TitleMenuSounds.CreateLoop();
        music.clip = titleBgm != null ? titleBgm : generatedMusic;
        music.Play();
    }

    private void PlaySelectionSound()
    {
        if (menuSounds == null)
        {
            menuSounds = gameObject.AddComponent<AudioSource>();
            menuSounds.playOnAwake = false;
            menuSounds.spatialBlend = 0f;
            SettingsAudioGain.Bind(menuSounds, SettingsAudioChannel.Sfx);
            selectSound = TitleMenuSounds.CreateSelection();
        }
        menuSounds.PlayOneShot(selectSound);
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
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var backdrop = Rect("Backdrop", canvasRoot.transform, Vector2.zero, Vector2.zero);
        Stretch(backdrop);
        Fill(backdrop, Color.white, true);
        // Cover the viewport while retaining the Home frame's background crop at 16:9.
        var forest = Rect("Title Image", backdrop, Vector2.zero, Vector2.zero);
        forest.anchorMin = new Vector2(0f, -46f / 1080f);
        forest.anchorMax = new Vector2(2082f / 1920f, 1f + 46f / 1080f);
        var forestSprite = titleImage != null ? titleImage : Resources.Load<Sprite>("HomeForest");
        var forestArt = Rect("Forest", forest, Vector2.zero, Vector2.zero);
        Fill(forestArt, Color.white).sprite = forestSprite;
        var fitter = forestArt.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = forestSprite.rect.width / forestSprite.rect.height;

        var panel = Rect("Title Menu", backdrop, scaler.referenceResolution, Vector2.zero);
        menu = panel.gameObject.AddComponent<CanvasGroup>();
        // Artwork centres in the 1920 x 1080 Home frame, expressed relative to its centre.
        var logo = Rect("Game Name", panel, new Vector2(701f, 234f), new Vector2(-448.5f, 197f));
        Fill(logo, Color.white).sprite = Resources.Load<Sprite>("HomeLogo");
        var sign = Rect("Wooden Sign", panel, new Vector2(561f, 841f), new Vector2(-505.5f, -408.5f));
        Fill(sign, Color.white).sprite = Resources.Load<Sprite>("HomeSign");

        startButton = BuildButton(panel, "Start Button", "GAME START", new Vector2(-504f, -103f),
            new Vector2(490f, 78f), 7.81f, 48);
        settingsButton = BuildButton(panel, "Settings Button", "SETTINGS", new Vector2(-584f, -242f),
            new Vector2(355f, 76f), -4.77f, 40);
        quitButton = BuildButton(panel, "Quit Button", "QUIT", new Vector2(-453f, -351f),
            new Vector2(315f, 70f), 3.1f, 40);

        SetNavigation(startButton, quitButton, settingsButton);
        SetNavigation(settingsButton, startButton, quitButton);
        SetNavigation(quitButton, settingsButton, startButton);
        startButton.onClick.AddListener(() => RequestStart());
        settingsButton.onClick.AddListener(OpenSettings);
        quitButton.onClick.AddListener(QuitGame);
        canvasRoot.SetActive(false);
    }

    private Button BuildButton(Transform parent, string name, string caption, Vector2 position,
        Vector2 dimensions, float rotation, int fontSize)
    {
        var rect = Rect(name, parent, dimensions, position);
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
        Fill(rect, Color.clear, true);
        var label = Label("Label", rect, caption, fontSize, dimensions, Vector2.zero, Color.white);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = label;
        var colors = button.colors;
        colors.normalColor = new Color32(127, 85, 69, 255);
        colors.selectedColor = new Color32(112, 72, 57, 255);
        colors.highlightedColor = new Color32(92, 56, 43, 255);
        colors.pressedColor = new Color32(68, 43, 35, 255);
        colors.disabledColor = new Color32(151, 125, 111, 255);
        colors.fadeDuration = 0f;
        button.colors = colors;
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
        label.alignByGeometry = true;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    private Font ResolveFont()
    {
        if (titleFont != null) return titleFont;
        foreach (string family in new[] { "Helvetica Rounded Bold", "Arial Rounded MT Bold" })
        {
            if (Array.IndexOf(Font.GetOSInstalledFontNames(), family) < 0) continue;
            ownsFont = true;
            return Font.CreateDynamicFontFromOSFont(family, 48);
        }
        return GamePanelStyle.Current.Heading;
    }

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
