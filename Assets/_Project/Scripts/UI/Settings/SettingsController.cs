using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class SettingsController : MonoBehaviour
{
    private const string TownSceneName = "03_Settlement";
    private static SettingsController instance;

    private readonly List<InventoryToggle> inventories = new List<InventoryToggle>();
    private readonly List<BagGridUI> grids = new List<BagGridUI>();
    private readonly List<NestSleepController> sleepControllers = new List<NestSleepController>();
    private ISettingsView view;
    private SettingsValues draft;
    private GameObject fallbackEventSystem;
    private GameObject previousSelection;
    private bool cachePending = true;
    private bool otherUiWasOpen;
    private bool openRequested;
    private bool isOpen;
    private bool holdsTownLock;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;

    public static bool IsOpen => instance != null && instance.isOpen;

    // Explicit UI entry point, with the same modal priority as the Escape shortcut.
    public static bool TryOpen()
    {
        var controller = instance;
        if (controller == null || !controller.isActiveAndEnabled || controller.isOpen ||
            controller.cachePending || controller.otherUiWasOpen || controller.HasOtherUiOpen())
            return false;

        controller.openRequested = false;
        controller.Open();
        return true;
    }

    public static void CloseIfOpen()
    {
        if (IsOpen) instance.Close();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance == null)
            new GameObject("SettingsController_TEMP").AddComponent<SettingsController>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            enabled = false;
            Destroy(this);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        view = GetComponent<SettingsView_TEMP>();
        if (view == null) view = gameObject.AddComponent<SettingsView_TEMP>();
        BindView();
    }

    private void BindView()
    {
        view.MasterVolumeChanged += value => { draft.MasterVolume = value; RefreshView(); };
        view.BgmVolumeChanged += value => { draft.BgmVolume = value; RefreshView(); };
        view.SfxVolumeChanged += value => { draft.SfxVolume = value; RefreshView(); };
        view.AlertVolumeChanged += value => { draft.AlertVolume = value; RefreshView(); };
        view.MouseSensitivityChanged += value => { draft.MouseSensitivity = value; RefreshView(); };
        view.ScreenModeChanged += value => { draft.ScreenMode = value; RefreshView(); };
        view.ResolutionChanged += value => { draft.Resolution = value; RefreshView(); };
        view.GraphicsPresetChanged += value => { draft.SetGraphicsPreset(value); RefreshView(); };
        view.RenderScaleChanged += value => { draft.RenderScale = value; RefreshView(); };
        view.ShadowDistanceChanged += value => { draft.ShadowDistance = value; RefreshView(); };
        view.AntiAliasingChanged += value => { draft.AntiAliasing = value; RefreshView(); };
        view.TextureQualityChanged += value => { draft.TextureQuality = value; RefreshView(); };
        view.VSyncChanged += value => { draft.VSync = value; RefreshView(); };
        view.FrameRateLimitChanged += value => { draft.FrameRateLimit = value; RefreshView(); };
        view.MuteAllChanged += value => { draft.MuteAll = value; RefreshView(); };
        view.ResetRequested += ResetDraft;
        view.ApplyRequested += ApplyDraft;
        view.SaveRequested += SaveDraft;
        view.CloseRequested += Close;
        view.ReturnToTitleRequested += ReturnToTitle;
        view.QuitRequested += Quit;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        cachePending = true;
    }

    private void OnDisable()
    {
        if (view == null) return;
        Close();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;

        if (isOpen)
        {
            if (!DebugPanel_TEMP.BlocksEscape) Close();
        }
        else if (!cachePending && !otherUiWasOpen)
        {
            openRequested = true;
        }
    }

    private void LateUpdate()
    {
        if (cachePending) CacheSceneReferences();

        // Update consumes the previous snapshot. Also respect panels opened
        // by another input this frame before acquiring the pause and lock.
        otherUiWasOpen = HasOtherUiOpen();
        if (!openRequested) return;
        openRequested = false;
        if (!otherUiWasOpen) Open();
    }

    private void CacheSceneReferences()
    {
        inventories.Clear();
        grids.Clear();
        sleepControllers.Clear();
        var scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded) return;

        foreach (var root in scene.GetRootGameObjects())
        {
            inventories.AddRange(root.GetComponentsInChildren<InventoryToggle>(true));
            grids.AddRange(root.GetComponentsInChildren<BagGridUI>(true));
            sleepControllers.AddRange(root.GetComponentsInChildren<NestSleepController>(true));
        }
        cachePending = false;
    }

    private bool HasOtherUiOpen()
    {
        if (TownInputLock.IsLocked || DebugPanel_TEMP.BlocksEscape) return true;
        foreach (var inventory in inventories)
            if (inventory != null && inventory.isActiveAndEnabled && inventory.IsVisible) return true;
        foreach (var grid in grids)
            if (grid != null && grid.IsDragging) return true;
        foreach (var sleep in sleepControllers)
            if (sleep != null && sleep.IsBusy) return true;
        return false;
    }

    private void Open()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null) eventSystem = FindFirstObjectByType<EventSystem>();
        previousSelection = eventSystem == null ? null : eventSystem.currentSelectedGameObject;
        if (eventSystem == null)
        {
            fallbackEventSystem = new GameObject("SettingsEventSystem_TEMP");
            fallbackEventSystem.transform.SetParent(transform, false);
            eventSystem = fallbackEventSystem.AddComponent<EventSystem>();
            fallbackEventSystem.AddComponent<InputSystemUIInputModule>();
        }
        eventSystem.SetSelectedGameObject(null);

        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        isOpen = true;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (SceneManager.GetActiveScene().name == TownSceneName)
        {
            holdsTownLock = true;
            TownInputLock.Lock();
        }

        draft = GameSettings.CurrentValues;
        view.Show();
        RefreshView();
    }

    private void Close()
    {
        openRequested = false;
        if (!isOpen) return;

        isOpen = false;
        Time.timeScale = previousTimeScale;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        if (holdsTownLock)
        {
            holdsTownLock = false;
            TownInputLock.Unlock();
        }

        view.Hide();
        if (fallbackEventSystem != null)
        {
            fallbackEventSystem.SetActive(false);
            Destroy(fallbackEventSystem);
            fallbackEventSystem = null;
        }
        else if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy
                ? previousSelection : null);
        }
        previousSelection = null;
    }

    private void ReturnToTitle()
    {
        if (!isOpen || TitleScreenFade.IsActive) return;

        var game = GameManager.Instance;
        if (game == null || !game.CanReturnToTitle) return;
        var loader = game.GetComponent<SceneLoader>();
        if (loader == null || !loader.isActiveAndEnabled) return;

        var fade = TitleScreenFade.Begin();
        Close();
        StartCoroutine(ReturnToTitleAfterFade(game, loader, fade));
    }

    private static IEnumerator ReturnToTitleAfterFade(GameManager game, SceneLoader loader, TitleScreenFade fade)
    {
        yield return fade.DipToBlack();
        fade.LoadAndReveal(loader, game.RequestReturnToTitle, null, null);
    }

    private void Quit()
    {
        if (!isOpen || TitleScreenFade.IsActive) return;
        Close();
        TitleMenu_TEMP.QuitApplication();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        Close();
        cachePending = true;
    }

    private void OnActiveSceneChanged(Scene previous, Scene next)
    {
        Close();
        cachePending = true;
    }

    private void ResetDraft()
    {
        draft = GameSettings.DefaultValues;
        RefreshView();
    }

    private void ApplyDraft()
    {
        if (!isOpen) return;
        GameSettings.Apply(draft);
        draft = GameSettings.CurrentValues;
        RefreshView(GameSettings.HasUnsavedChanges ? "적용했습니다. 다음 실행에도 유지하려면 저장하세요." : "설정을 적용했습니다.");
    }

    private void SaveDraft()
    {
        if (!isOpen) return;
        GameSettings.Apply(draft);
        GameSettings.Save();
        draft = GameSettings.CurrentValues;
        RefreshView("설정을 저장했습니다.");
    }

    private void RefreshView(string status = null)
    {
        if (!isOpen) return;
        view.Refresh(draft.MasterVolume, draft.BgmVolume, draft.SfxVolume,
            draft.MouseSensitivity, draft.ScreenMode, draft.Resolution);
        view.RefreshGraphics(draft.GraphicsPreset, draft.RenderScale, draft.ShadowDistance,
            draft.AntiAliasing, draft.TextureQuality, draft.VSync, draft.FrameRateLimit);
        view.RefreshSound(draft.MuteAll, draft.AlertVolume);

        var game = GameManager.Instance;
        view.RefreshExit(game != null && game.CanReturnToTitle);

        bool canApply = !draft.Equals(GameSettings.CurrentValues);
        bool canSave = canApply || GameSettings.HasUnsavedChanges;
        if (status == null && canApply) status = "적용할 변경 사항이 있습니다.";
        else if (status == null && canSave) status = "다음 실행에도 유지하려면 저장하세요.";
        view.RefreshActions(canApply, canSave, status ?? string.Empty);
    }
}
