using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TitleMenu_TEMP : MonoBehaviour
{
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
    private Image menuShade;
    private Button startButton;
    private Button settingsButton;
    private GameObject previousSelection;
    private AudioSource music;
    private AudioSource menuSounds;
    private AudioClip generatedMusic;
    private AudioClip selectSound;
    private Font font;
    private Sprite roundedButton;
    private Sprite backdropGradient;
    private bool ownsFont;
    private bool focusPending;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private TitleCinematicView cinematic;
    private TitleScreenFade cinematicFade;
    private Coroutine cinematicRoutine;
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
        if (cinematicRoutine != null)
        {
            StopCoroutine(cinematicRoutine);
            cinematicRoutine = null;
        }
        if (cinematicFade != null)
        {
            cinematicFade.Cancel();
            cinematicFade = null;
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
        cinematicFade = TitleScreenFade.Begin();
        startButton.interactable = false;
        SyncModalInput();
        PlaySelectionSound();
        cinematicRoutine = StartCoroutine(PlayStartCinematic());
        return true;
    }

    internal void ConfigureSceneStart(Func<bool> requestStart, SceneLoader loader)
    {
        requestSceneStart = requestStart;
        sceneLoader = loader;
    }

    private IEnumerator PlayStartCinematic()
    {
        const float menuFadeDuration = 0.16f;
        for (float elapsed = 0f; elapsed < menuFadeDuration; elapsed += Time.unscaledDeltaTime)
        {
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, elapsed / menuFadeDuration);
            menu.alpha = alpha;
            menuShade.color = new Color(1f, 1f, 1f, alpha);
            yield return null;
        }
        menu.alpha = 0f;
        menuShade.color = Color.clear;
        menu.gameObject.SetActive(false);

        var fade = cinematicFade;
        if (cinematic != null) yield return cinematic.Play(fade.SetOpacity);
        else yield return fade.DipToBlack();
        fade.SetOpacity(1f);

        // From here the overlay owns the transition and may outlive the title scene.
        cinematicFade = null;
        cinematicRoutine = null;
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
        ResetStartPresentation();
        focusPending = true;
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
            ResetStartPresentation();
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
    }

    private void ResetStartPresentation()
    {
        HasRequestedStart = false;
        cinematic?.Reset();
        menu.alpha = 1f;
        menuShade.color = Color.white;
        menu.gameObject.SetActive(true);
        startButton.interactable = true;
    }

    private void PlayMusic()
    {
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
            cinematic = new TitleCinematicView(artwork, titleArtwork);
        }
        var shade = Rect("Menu Shade", backdrop, Vector2.zero, Vector2.zero);
        Stretch(shade);
        backdropGradient = CreateShade();
        menuShade = Fill(shade, Color.white);
        menuShade.sprite = backdropGradient;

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
        var quitButton = BuildButton(panel, "Quit Button", "종료", -134f, false);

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
