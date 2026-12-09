using System.Collections;
using System.Collections.Generic;
using NutNut.Multiplayer;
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
    private KeyboardBindings draftBindings;
    private KeyboardAction? capturingKey;
    private int captureStartedFrame;
    private EventSystem captureEventSystem;
    private bool previousNavigationEnabled;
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
    internal static bool IsCapturingKey => IsOpen && instance.capturingKey.HasValue;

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

    private void OnEnable()
    {
        if (instance != null && instance != this)
        {
            enabled = false;
            Destroy(this);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        if (GetComponent<GameSaveSync>() == null) gameObject.AddComponent<GameSaveSync>();
        // Awake doesn't run again when Unity reloads scripts during play.
        if (view == null)
        {
            view = GetComponent<SettingsView_TEMP>() ?? gameObject.AddComponent<SettingsView_TEMP>();
            BindView();
        }
        Close();
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        cachePending = true;
        otherUiWasOpen = false;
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
        view.MuteAllChanged += value => { draft.MuteAll = value; RefreshView(); };
        view.KeyBindingRequested += SetKeyCapture;
        view.ResetRequested += ResetDraft;
        view.ApplyRequested += ApplyDraft;
        view.SaveRequested += SaveDraft;
        view.CloseRequested += Close;
        view.ReturnToTitleRequested += ReturnToTitle;
        view.QuitRequested += Quit;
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
        if (capturingKey.HasValue) return;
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
        if (capturingKey.HasValue) CaptureKey();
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
        if (MultiplayerRoomScreen.IsVisible) return true;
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
        draft = GameSettings.CurrentValues;
        draftBindings = KeyboardBindings.Current;
        isOpen = true;
        try
        {
            view.Show();
            RefreshView();
        }
        catch
        {
            Close();
            throw;
        }
        if (!MultiplayerRoomServices.ActiveRound.HasValue)
            Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (SceneManager.GetActiveScene().name == TownSceneName)
        {
            holdsTownLock = true;
            TownInputLock.Lock();
        }
    }

    private void Close()
    {
        openRequested = false;
        if (!isOpen) return;

        EndKeyCapture();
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

    private async void ReturnToTitle()
    {
        if (!isOpen || TitleScreenFade.IsActive) return;

        if (MultiplayerRoomServices.ActiveRound.HasValue)
        {
            var room = MultiplayerRoomServices.PendingRoom;
            if (room == null || !room.IsOpen || room.IsBusy) return;
            try { await room.LeaveAsync(); }
            catch (System.Exception error) { RefreshView(error.GetBaseException().Message); }
            return;
        }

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
        EndKeyCapture();
        draft = GameSettings.DefaultValues;
        draftBindings = KeyboardBindings.Default;
        RefreshView();
    }

    private void SetKeyCapture(KeyboardAction? action)
    {
        if (!isOpen || action == capturingKey) return;
        EndKeyCapture();
        capturingKey = action;
        if (action.HasValue)
        {
            captureStartedFrame = Time.frameCount;
            captureEventSystem = EventSystem.current;
            if (captureEventSystem != null)
            {
                previousNavigationEnabled = captureEventSystem.sendNavigationEvents;
                captureEventSystem.sendNavigationEvents = false;
            }
        }
        RefreshView(action.HasValue ? "새 키를 누르세요. Esc로 취소할 수 있습니다." : null);
    }

    private void CaptureKey()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || Time.frameCount == captureStartedFrame) return;
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            EndKeyCapture();
            RefreshView();
            return;
        }

        foreach (var key in keyboard.allKeys)
        {
            if (!key.wasPressedThisFrame) continue;
            if (!KeyboardBindings.CanBind(key.keyCode))
            {
                RefreshView("이 키는 변경할 수 없습니다. 다른 키를 누르세요.");
                return;
            }
            draftBindings = draftBindings.WithKey(capturingKey.Value, key.keyCode);
            EndKeyCapture();
            RefreshView();
            return;
        }
    }

    private void EndKeyCapture()
    {
        if (captureEventSystem != null) captureEventSystem.sendNavigationEvents = previousNavigationEnabled;
        captureEventSystem = null;
        capturingKey = null;
    }

    private void ApplyDraft()
    {
        if (!isOpen) return;
        GameSettings.Apply(draft);
        KeyboardBindings.Apply(draftBindings);
        draft = GameSettings.CurrentValues;
        RefreshView(HasUnsavedChanges ? "적용했습니다. 다음 실행에도 유지하려면 저장하세요." : "설정을 적용했습니다.");
    }

    private void SaveDraft()
    {
        if (!isOpen) return;
        GameSettings.Apply(draft);
        KeyboardBindings.Apply(draftBindings);
        KeyboardBindings.Save();
        GameSettings.Save();
        draft = GameSettings.CurrentValues;
        RefreshView("설정을 저장했습니다.");
    }

    private static bool HasUnsavedChanges => GameSettings.HasUnsavedChanges || KeyboardBindings.HasUnsavedChanges;

    private void RefreshView(string status = null)
    {
        if (!isOpen) return;
        view.Refresh(draft.MasterVolume, draft.BgmVolume, draft.SfxVolume,
            draft.MouseSensitivity, draft.ScreenMode, draft.Resolution);
        view.RefreshGraphics(draft.GraphicsPreset);
        view.RefreshSound(draft.MuteAll, draft.AlertVolume);
        view.RefreshKeyBindings(draftBindings, capturingKey);

        var game = GameManager.Instance;
        view.RefreshExit(MultiplayerRoomServices.ActiveRound.HasValue
            ? MultiplayerRoomServices.PendingRoom?.IsOpen == true
            : game != null && game.CanReturnToTitle);

        bool canApply = !draft.Equals(GameSettings.CurrentValues) || !draftBindings.HasSameKeys(KeyboardBindings.Current);
        bool canSave = canApply || HasUnsavedChanges;
        if (status == null && canApply) status = "적용할 변경 사항이 있습니다.";
        else if (status == null && canSave) status = "다음 실행에도 유지하려면 저장하세요.";
        view.RefreshActions(!capturingKey.HasValue && canApply, !capturingKey.HasValue && canSave, status ?? string.Empty);
    }
}
