using System;
using System.Collections;
using NutNut.Multiplayer;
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
    private Button multiplayerButton;
    private Button settingsButton;
    private Button quitButton;
    private GameObject previousSelection;
    private AudioSource music;
    private AudioSource menuSounds;
    private AudioClip generatedMusic;
    private AudioClip selectSound;
    private bool focusPending;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private TitleScreenFade transitionFade;
    private Coroutine transitionRoutine;
    private Func<bool> requestSceneStart;
    private SceneLoader sceneLoader;
    private readonly RectTransform[] planks = new RectTransform[4];
    private readonly Vector2[] plankSeats = new Vector2[4];
    private Coroutine entrance;
    private AudioClip woodImpact;
    private Material squirrelMotion, silverLettering;
    private RectTransform hangingAcorn;
    private static readonly int TitleClock = Shader.PropertyToID("_TitleClock");
    private float shownAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetVisibility() => IsVisible = false;

    private void Awake() => BuildView();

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
        if (squirrelMotion != null) Destroy(squirrelMotion);
        if (silverLettering != null) Destroy(silverLettering);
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
        float clock = Time.unscaledTime - shownAt;
        if (squirrelMotion != null) squirrelMotion.SetFloat(TitleClock, clock);
        if (hangingAcorn != null) hangingAcorn.localRotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(clock * 2.55f));
        if (silverLettering != null) silverLettering.SetFloat(TitleClock, clock);
        SyncModalInput();
        if (!focusPending || !menu.interactable || EventSystem.current == null) return;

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
        entrance == null && !TitleScreenFade.IsActive && !SettingsController.IsOpen && !MultiplayerRoomScreen.IsVisible;

    private void OpenMultiplayer()
    {
        if (!CanUseTitle() || HasRequestedStart) return;
        PlaySelectionSound();
        ShowMultiplayerRoom();
    }

    internal void ShowMultiplayerRoom()
    {
        MultiplayerRoomScreen.Open(() =>
        {
            if (this == null || !isActiveAndEnabled) return;
            focusPending = false;
            SyncModalInput();
            EventSystem.current?.SetSelectedGameObject(multiplayerButton.gameObject);
        });
        SyncModalInput();
    }

    private void SyncModalInput()
    {
        bool acceptsInput = entrance == null && !TitleScreenFade.IsActive && !SettingsController.IsOpen &&
            !MultiplayerRoomScreen.IsVisible;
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
            shownAt = Time.unscaledTime;
            entrance = StartCoroutine(DropPlanks());
            SyncModalInput();
            focusPending = true;
            PlayMusic();
            return;
        }

        if (entrance != null) StopCoroutine(entrance);
        entrance = null;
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
        if (selectSound == null) selectSound = TitleMenuSounds.CreateSelection();
        PlayMenuSound(selectSound);
    }

    private void PlayMenuSound(AudioClip clip)
    {
        if (clip == null) return;
        if (menuSounds == null)
        {
            menuSounds = gameObject.AddComponent<AudioSource>();
            menuSounds.playOnAwake = false;
            menuSounds.spatialBlend = 0f;
            SettingsAudioGain.Bind(menuSounds, SettingsAudioChannel.Sfx);
        }
        menuSounds.PlayOneShot(clip);
    }

    private IEnumerator DropPlanks()
    {
        const float fall = .58f, stagger = .24f, settle = .23f;
        // The canvas scaler expands on tall screens. Start beyond the actual visible edge.
        Canvas.ForceUpdateCanvases();
        float height = Mathf.Max(1080f, ((RectTransform)canvasRoot.transform).rect.height * .5f + 500f);
        for (int i = 0; i < planks.Length; ++i)
            planks[i].anchoredPosition = plankSeats[i] + Vector2.up * height;
        yield return null;
        while (TitleScreenFade.IsActive || SceneLoadingScreen.IsVisible) yield return null;

        // Queue each impact early enough to pass through Unity's output buffers before contact.
        AudioSettings.GetDSPBufferSize(out int bufferSamples, out int bufferCount);
        float outputLead = Mathf.Min(stagger, bufferSamples * bufferCount / (float)Mathf.Max(1, AudioSettings.outputSampleRate));
        int nextImpact = 0;
        float elapsed = 0f;
        while (elapsed < fall + stagger * (planks.Length - 1) + settle)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, .06f);
            for (int i = 0; i < planks.Length; ++i)
            {
                float time = elapsed - stagger * i;
                float t = Mathf.Clamp01(time / fall);
                float bounce = Mathf.Clamp01((time - fall) / settle);
                float offset = height * (1f - t * t) + 14f * Mathf.Sin(bounce * Mathf.PI) * (1f - bounce);
                planks[i].anchoredPosition = plankSeats[i] + Vector2.up * offset;
                if (i == nextImpact && time >= fall - outputLead)
                {
                    PlayMenuSound(woodImpact);
                    nextImpact++;
                }
            }
            yield return null;
        }
        for (int i = 0; i < planks.Length; ++i) planks[i].anchoredPosition = plankSeats[i];
        entrance = null;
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
        var forestSprite = titleImage != null ? titleImage : Resources.Load<Sprite>("HomeForestPlate");
        var forestArt = Rect("Forest", forest, Vector2.zero, Vector2.zero);
        var forestImage = Fill(forestArt, Color.white);
        forestImage.sprite = forestSprite;
        var illustration = Resources.Load<Shader>("TitleIllustration");
        if (titleImage == null)
        {
            var squirrel = ForestLayer("Squirrel", forestArt, new Rect(737, 222, 717.12f, 639.36f),
                Vector2.one * .5f, "HomeSquirrel");
            if (illustration != null)
            {
                squirrelMotion = new Material(illustration);
                squirrel.material = squirrelMotion;
            }
            hangingAcorn = ForestLayer("Hanging Acorn", forestArt, new Rect(1362, 38, 162, 156),
                new Vector2(.57f, .87f), "HomeHangingAcorn").rectTransform;
        }
        var fitter = forestArt.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fitter.aspectRatio = forestSprite.rect.width / forestSprite.rect.height;

        var panel = Rect("Title Menu", backdrop, scaler.referenceResolution, Vector2.zero);
        menu = panel.gameObject.AddComponent<CanvasGroup>();
        // Artwork centres in the 1920 x 1080 Home frame, expressed relative to its centre.
        var logo = Rect("Game Name", panel, new Vector2(701f, 234f), new Vector2(-448.5f, 197f));
        if (illustration != null)
        {
            silverLettering = new Material(illustration);
            silverLettering.EnableKeyword("TITLE_LOGO");
        }
        SilverLetters(logo, "NUTNUT Silver Face", Resources.Load<Sprite>("HomeLogo"), logo.sizeDelta, 1f);
        var signArt = Resources.Load<Sprite>("HomeSign");
        woodImpact = Resources.Load<AudioClip>("TitleSFX/sfx_titleWoodBoard");
        var signSize = new Vector2(561f, 841f);
        var signPosition = new Vector2(-505.5f, -408.5f);
        Rect("Wooden Post", panel, signSize, signPosition).gameObject
            .AddComponent<TitleSignGraphic>().Configure(signArt, -1);

        var topSeat = new Vector2(-504f, -103f);
        var middleSeat = new Vector2(-584f, -242f);
        var lowerSeat = new Vector2(-453f, -351f);
        startButton = BuildButton(panel, "Start Button", "싱글 플레이", topSeat,
            new Vector2(490f, 78f), 7.81f, 44, null);
        multiplayerButton = BuildButton(panel, "Multiplayer Button", "멀티 플레이", middleSeat + Vector2.up * 19,
            new Vector2(355f, 76f), -4.77f, 38, null);
        settingsButton = BuildButton(panel, "Settings Button", "SETTINGS", middleSeat + Vector2.down * 84,
            new Vector2(355f, 76f), -4.77f, 40, "TitleSettings");
        quitButton = BuildButton(panel, "Quit Button", "QUIT", lowerSeat + Vector2.down * 81,
            new Vector2(315f, 70f), 3.1f, 40, "TitleQuit");

        var buttons = new[] { startButton, multiplayerButton, settingsButton, quitButton };
        // Reuse the sign's middle plank for the additional mode.
        var artworkPieces = new[] { 0, 1, 1, 2 };
        var artworkSeats = new[] { topSeat, middleSeat, lowerSeat };
        for (int i = 0; i < buttons.Length; ++i)
        {
            var buttonRect = (RectTransform)buttons[i].transform;
            plankSeats[i] = buttonRect.anchoredPosition;
            var plank = Rect(buttons[i].name + " Plank", panel, buttonRect.sizeDelta, plankSeats[i]);
            planks[i] = plank;
            int piece = artworkPieces[i];
            Rect("Painted Wood", plank, signSize, signPosition - artworkSeats[piece]).gameObject
                .AddComponent<TitleSignGraphic>().Configure(signArt, piece);
            buttonRect.SetParent(plank, false);
            buttonRect.anchoredPosition = Vector2.zero;
        }

        SetNavigation(startButton, quitButton, multiplayerButton);
        SetNavigation(multiplayerButton, startButton, settingsButton);
        SetNavigation(settingsButton, multiplayerButton, quitButton);
        SetNavigation(quitButton, settingsButton, startButton);
        startButton.onClick.AddListener(() => RequestStart());
        multiplayerButton.onClick.AddListener(OpenMultiplayer);
        settingsButton.onClick.AddListener(OpenSettings);
        quitButton.onClick.AddListener(QuitGame);
        canvasRoot.SetActive(false);
    }

    private Button BuildButton(Transform parent, string name, string caption, Vector2 position,
        Vector2 dimensions, float rotation, int fontSize, string letteringResource)
    {
        var rect = Rect(name, parent, dimensions, position);
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
        Fill(rect, Color.clear, true);
        var button = rect.gameObject.AddComponent<Button>();
        var sprite = letteringResource == null ? null : Resources.Load<Sprite>(letteringResource);
        if (sprite != null && titleFont == null)
        {
            float height = fontSize + 6f;
            var size = new Vector2(height * sprite.rect.width / sprite.rect.height, height);
            button.targetGraphic = SilverLetters(rect, caption, sprite, size, .55f);
        }
        else
        {
            button.targetGraphic = Label("Label", rect, caption, fontSize, dimensions, Vector2.zero, Color.white);
        }
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.selectedColor = colors.highlightedColor = new Color32(255, 226, 171, 255);
        colors.pressedColor = new Color32(243, 184, 115, 255);
        colors.disabledColor = new Color32(180, 173, 164, 255);
        colors.fadeDuration = 0f;
        button.colors = colors;
        return button;
    }

    private Image SilverLetters(RectTransform parent, string name, Sprite sprite, Vector2 size, float depthScale)
    {
        var depth = Rect("Letter Depth", parent, size, new Vector2(1.5f, -4f) * depthScale);
        Fill(depth, new Color32(151, 163, 174, 255)).sprite = sprite;
        var shadow = depth.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color32(42, 38, 42, 180);
        shadow.effectDistance = new Vector2(4f, -6f) * depthScale;
        var face = Fill(Rect(name, parent, size, Vector2.zero), Color.white);
        face.sprite = sprite;
        face.material = silverLettering;
        return face;
    }

    private static void SetNavigation(Button button, Button above, Button below)
    {
        button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = above, selectOnDown = below };
    }

    private Text Label(string name, Transform parent, string caption, int size, Vector2 dimensions, Vector2 position, Color color)
    {
        var rect = Rect(name, parent, dimensions, position);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = titleFont != null ? titleFont : GamePanelStyle.Current.Heading;
        label.fontSize = size;
        label.text = caption;
        label.color = color;
        label.alignment = TextAnchor.MiddleCenter;
        label.alignByGeometry = true;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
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

    // Child anchors share the painted frame's crop on every aspect ratio.
    private static Image ForestLayer(string name, RectTransform parent, Rect frame, Vector2 pivot, string resource)
    {
        var layer = Rect(name, parent, Vector2.zero, Vector2.zero);
        layer.pivot = pivot;
        layer.anchorMin = new Vector2(frame.xMin / 1672f, 1f - frame.yMax / 941f);
        layer.anchorMax = new Vector2(frame.xMax / 1672f, 1f - frame.yMin / 941f);
        layer.offsetMin = layer.offsetMax = Vector2.zero;
        var image = Fill(layer, Color.white);
        image.sprite = Resources.Load<Sprite>(resource);
        return image;
    }

    private static Image Fill(RectTransform rect, Color color, bool raycast = false)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }
}
