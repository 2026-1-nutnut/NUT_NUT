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
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        GameSettings.OnChanged += RefreshView;
        view.MasterVolumeChanged += GameSettings.SetMasterVolume;
        view.BgmVolumeChanged += GameSettings.SetBgmVolume;
        view.SfxVolumeChanged += GameSettings.SetSfxVolume;
        view.MouseSensitivityChanged += GameSettings.SetMouseSensitivity;
        view.ScreenModeChanged += GameSettings.SetScreenMode;
        view.ResolutionChanged += SetResolution;
        view.GraphicsPresetChanged += GameSettings.SetGraphicsPreset;
        view.RenderScaleChanged += GameSettings.SetRenderScale;
        view.ShadowDistanceChanged += GameSettings.SetShadowDistance;
        view.AntiAliasingChanged += GameSettings.SetAntiAliasing;
        view.TextureQualityChanged += GameSettings.SetTextureQuality;
        view.VSyncChanged += GameSettings.SetVSync;
        view.FrameRateLimitChanged += GameSettings.SetFrameRateLimit;
        view.MuteAllChanged += GameSettings.SetMuteAll;
        view.ResetRequested += GameSettings.ResetToDefaults;
        view.CloseRequested += Close;
        cachePending = true;
    }

    private void OnDisable()
    {
        if (view == null) return;
        Close();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        GameSettings.OnChanged -= RefreshView;
        view.MasterVolumeChanged -= GameSettings.SetMasterVolume;
        view.BgmVolumeChanged -= GameSettings.SetBgmVolume;
        view.SfxVolumeChanged -= GameSettings.SetSfxVolume;
        view.MouseSensitivityChanged -= GameSettings.SetMouseSensitivity;
        view.ScreenModeChanged -= GameSettings.SetScreenMode;
        view.ResolutionChanged -= SetResolution;
        view.GraphicsPresetChanged -= GameSettings.SetGraphicsPreset;
        view.RenderScaleChanged -= GameSettings.SetRenderScale;
        view.ShadowDistanceChanged -= GameSettings.SetShadowDistance;
        view.AntiAliasingChanged -= GameSettings.SetAntiAliasing;
        view.TextureQualityChanged -= GameSettings.SetTextureQuality;
        view.VSyncChanged -= GameSettings.SetVSync;
        view.FrameRateLimitChanged -= GameSettings.SetFrameRateLimit;
        view.MuteAllChanged -= GameSettings.SetMuteAll;
        view.ResetRequested -= GameSettings.ResetToDefaults;
        view.CloseRequested -= Close;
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
        GameSettings.Save();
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

    private void RefreshView()
    {
        if (!isOpen) return;
        view.Refresh(GameSettings.MasterVolume, GameSettings.BgmVolume, GameSettings.SfxVolume,
            GameSettings.MouseSensitivity, GameSettings.ScreenMode,
            new Vector2Int(GameSettings.ResolutionWidth, GameSettings.ResolutionHeight));
        view.RefreshGraphics(GameSettings.GraphicsPreset, GameSettings.RenderScale, GameSettings.ShadowDistance,
            GameSettings.AntiAliasing, GameSettings.TextureQuality, GameSettings.VSync, GameSettings.FrameRateLimit);
        view.RefreshSound(GameSettings.MuteAll);
    }

    private static void SetResolution(Vector2Int size) => GameSettings.SetResolution(size.x, size.y);
}
