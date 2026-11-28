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
    private static readonly Color Forest = new Color32(14, 37, 29, 255);
    private static readonly Color Cream = new Color32(255, 246, 220, 255);
    private static readonly Color Ink = new Color32(19, 33, 23, 255);
    private static readonly Color Brass = new Color32(240, 192, 108, 255);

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
    private AudioClip woodBoardSound;
    private Coroutine buttonEntrance;
    private bool buttonsEntering;
    private Vector2[] buttonPositions;
    private Font font;
    private Sprite roundedButton;
    private Sprite backdropGradient;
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
        StopButtonEntrance();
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
        ReleaseSprite(roundedButton);
        ReleaseSprite(backdropGradient);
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
        if (!focusPending || buttonsEntering || TitleScreenFade.IsActive || SettingsController.IsOpen || EventSystem.current == null) return;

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
        !buttonsEntering && !TitleScreenFade.IsActive && !SettingsController.IsOpen;

    private void SyncModalInput()
    {
        bool acceptsInput = !buttonsEntering && !TitleScreenFade.IsActive && !SettingsController.IsOpen;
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
            BeginButtonEntrance();
            SyncModalInput();
            focusPending = true;
            PlayMusic();
            return;
        }

        StopButtonEntrance();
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

    private void BeginButtonEntrance()
    {
        StopButtonEntrance();
        buttonsEntering = true;
        buttonEntrance = StartCoroutine(AnimateButtonEntrance());
    }

    private void StopButtonEntrance()
    {
        if (buttonEntrance != null) StopCoroutine(buttonEntrance);
        buttonEntrance = null;
        buttonsEntering = false;
        if (buttonPositions == null) return;
        var buttons = new[] { startButton, settingsButton, quitButton };
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null) continue;
            var rect = (RectTransform)buttons[i].transform;
            rect.anchoredPosition = buttonPositions[i];
            rect.localRotation = Quaternion.identity;
        }
    }

    private IEnumerator AnimateButtonEntrance()
    {
        const float fallTime = 0.9f;
        const float stagger = 0.24f;
        const float settleTime = 0.75f;
        var buttons = new[] { startButton, settingsButton, quitButton };
        var positions = buttonPositions;
        var landed = new bool[buttons.Length];
        var canvasRect = (RectTransform)canvasRoot.transform;
        float dropHeight = Mathf.Max(650f, canvasRect.rect.height * 0.7f + 150f);
        for (int i = 0; i < buttons.Length; i++)
        {
            var rect = (RectTransform)buttons[i].transform;
            rect.anchoredPosition = positions[i] + Vector2.up * dropHeight;
            rect.localRotation = Quaternion.identity;
        }

        woodBoardSound = Resources.Load<AudioClip>("TitleSFX/sfx_titleWoodBoard");
        float elapsed = 0f;
        float total = stagger * (buttons.Length - 1) + fallTime + settleTime;
        while (elapsed < total)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                float time = elapsed - i * stagger;
                var rect = (RectTransform)buttons[i].transform;
                if (time < 0f) continue;
                if (time < fallTime)
                {
                    float t = time / fallTime;
                    float remaining = 1f - t;
                    rect.anchoredPosition = positions[i] + Vector2.up * (dropHeight * remaining * remaining);
                    continue;
                }
                if (!landed[i])
                {
                    landed[i] = true;
                    if (woodBoardSound != null && SoundManager.Instance != null)
                        SoundManager.Instance.PlaySfx(woodBoardSound);
                }
                float settle = Mathf.Clamp01((time - fallTime) / settleTime);
                float decay = (1f - settle) * (1f - settle);
                rect.anchoredPosition = positions[i] + Vector2.up * (24f * Mathf.Abs(Mathf.Sin(settle * Mathf.PI * 2f)) * decay);
                rect.localRotation = Quaternion.Euler(0f, 0f, 13f * Mathf.Sin(settle * Mathf.PI * 4f) * decay);
            }
            yield return null;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 1.5f;
        }
        for (int i = 0; i < buttons.Length; i++)
        {
            var rect = (RectTransform)buttons[i].transform;
            rect.anchoredPosition = positions[i];
            rect.localRotation = Quaternion.identity;
        }
        buttonEntrance = null;
        buttonsEntering = false;
        SyncModalInput();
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

        roundedButton = CreateRoundedSprite();
        var backdrop = Rect("Backdrop", canvasRoot.transform, Vector2.zero, Vector2.zero);
        Stretch(backdrop);
        Fill(backdrop, Forest, true);
        var titleArtwork = titleImage != null ? titleImage : Resources.Load<Sprite>("NutNutTitleForest");
        if (titleArtwork != null)
        {
            var artwork = Rect("Title Image", backdrop, Vector2.zero, Vector2.zero);
            Fill(artwork, Color.white).sprite = titleArtwork;
            var aspect = artwork.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = titleArtwork.rect.width / titleArtwork.rect.height;
        }
        var shade = Rect("Menu Shade", backdrop, Vector2.zero, Vector2.zero);
        Stretch(shade);
        backdropGradient = CreateShade();
        Fill(shade, Color.white).sprite = backdropGradient;

        var panel = Rect("Title Menu", backdrop, new Vector2(500f, 530f), Vector2.zero);
        panel.anchorMin = panel.anchorMax = new Vector2(0.085f, 0.49f);
        panel.pivot = new Vector2(0f, 0.5f);
        menu = panel.gameObject.AddComponent<CanvasGroup>();

        var wordmark = Label("Game Name", panel, "NutNut", 102, new Vector2(460f, 154f), new Vector2(-20f, 132f), Cream);
        wordmark.fontStyle = FontStyle.Bold;
        wordmark.alignment = TextAnchor.MiddleLeft;
        var wordmarkShadow = wordmark.gameObject.AddComponent<Shadow>();
        wordmarkShadow.effectColor = new Color(0.04f, 0.11f, 0.08f, 0.7f);
        wordmarkShadow.effectDistance = new Vector2(0f, -4f);
        startButton = BuildButton(panel, "Start Button", "게임 시작", 18f, true);
        settingsButton = BuildButton(panel, "Settings Button", "환경설정", -58f, false);
        quitButton = BuildButton(panel, "Quit Button", "종료", -134f, false);
        buttonPositions = new[]
        {
            ((RectTransform)startButton.transform).anchoredPosition,
            ((RectTransform)settingsButton.transform).anchoredPosition,
            ((RectTransform)quitButton.transform).anchoredPosition
        };

        SetNavigation(startButton, quitButton, settingsButton);
        SetNavigation(settingsButton, startButton, quitButton);
        SetNavigation(quitButton, settingsButton, startButton);
        startButton.onClick.AddListener(() => RequestStart());
        settingsButton.onClick.AddListener(OpenSettings);
        quitButton.onClick.AddListener(QuitGame);
        canvasRoot.SetActive(false);
    }

    private Button BuildButton(Transform parent, string name, string caption, float y, bool primary)
    {
        var rect = Rect(name, parent, new Vector2(326f, 60f), new Vector2(-87f, y));
        var image = Fill(rect, Color.white, true);
        image.sprite = roundedButton;
        image.type = Image.Type.Sliced;
        var shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.02f, 0.08f, 0.06f, 0.68f);
        shadow.effectDistance = new Vector2(0f, -4f);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = primary ? Brass : Cream;
        colors.highlightedColor = new Color32(255, 221, 154, 255);
        colors.pressedColor = new Color32(214, 161, 79, 255);
        colors.selectedColor = new Color32(255, 216, 137, 255);
        colors.disabledColor = new Color32(157, 159, 125, 255);
        colors.fadeDuration = 0.1f;
        button.colors = colors;
        var label = Label("Label", rect, caption, 25, new Vector2(246f, 49f), new Vector2(-16f, 1f), Ink);
        label.fontStyle = primary ? FontStyle.Bold : FontStyle.Normal;
        label.alignment = TextAnchor.MiddleLeft;
        if (primary) Label("Arrow", rect, "›", 36, new Vector2(28f, 48f), new Vector2(125f, 1f), Ink);
        return button;
    }

    private static Sprite CreateRoundedSprite()
    {
        const int size = 40;
        const float radius = 13f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; ++y)
        for (int x = 0; x < size; ++x)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x + .5f - size / 2f) - (size / 2f - radius));
            float dy = Mathf.Max(0f, Mathf.Abs(y + .5f - size / 2f) - (size / 2f - radius));
            float coverage = Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * coverage));
        }
        return CreateSprite(size, size, pixels, Vector4.one * 14f);
    }

    private static Sprite CreateShade()
    {
        var pixels = new Color32[128];
        for (int x = 0; x < pixels.Length; x++)
        {
            float progress = (float)x / (pixels.Length - 1);
            float opacity = .66f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .57f, progress)));
            pixels[x] = new Color32(13, 28, 22, (byte)Mathf.RoundToInt(255f * opacity));
        }
        return CreateSprite(pixels.Length, 1, pixels, Vector4.zero);
    }

    private static Sprite CreateSprite(int width, int height, Color32[] pixels, Vector4 border)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect, border);
    }

    private static void ReleaseSprite(Sprite sprite)
    {
        if (sprite == null) return;
        Destroy(sprite.texture);
        Destroy(sprite);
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
