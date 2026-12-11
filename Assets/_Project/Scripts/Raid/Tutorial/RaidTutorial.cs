using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
internal sealed class RaidTutorial : MonoBehaviour
{
    private const string SeenKeyPrefix = "nutnut.tutorial.firstRaid.";
    private static RaidTutorial active;

    private string seenKey;
    private RaidTutorialView view;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private EventSystem eventSystem;
    private GameObject previousSelection;
    private InventoryToggle inventory;
    private bool restoreInventory;

    internal static bool IsOpen => active != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        active = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !GameManager.IsRaidScene(scene.name)) return;

        var host = new GameObject("First Raid Tutorial");
        SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<RaidTutorial>();
    }

    private IEnumerator Start()
    {
        // The scene's GameManager and EventSystem may start after this component.
        yield return null;
        var game = GameManager.Instance;
        seenKey = SeenKeyPrefix + (GameSaveSync.DemoMode ? "demo" : PlayerPrefs.GetString("nutnut.save.profile", "guest"));
        bool seen = GameSaveSync.DemoMode ? GameSaveSync.HasSeenDemoTutorial(seenKey) : PlayerPrefs.GetInt(seenKey) != 0;
        if (!IsFirstRaid(game) || seen)
        {
            Destroy(gameObject);
            yield break;
        }

        while (SceneLoadingScreen.IsVisible || TitleScreenFade.IsActive ||
               SettingsController.IsOpen || TownInputLock.IsLocked)
            yield return null;

        if (!IsFirstRaid(game) || IsOpen)
        {
            Destroy(gameObject);
            yield break;
        }

        view = RaidTutorialView.Create(transform, Finish);
        Pause();
        view.FocusNext();
    }

    private static bool IsFirstRaid(GameManager game) => game != null &&
        game.CurrentPhase == DayPhase.NightRaid && game.CurrentDay == 1 && game.LastRaidResult == null;

    private void Pause()
    {
        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        eventSystem = EventSystem.current;
        previousSelection = eventSystem == null ? null : eventSystem.currentSelectedGameObject;
        active = this;
        Time.timeScale = 0f;
        TownInputLock.Lock();

        // Inventory has its own keyboard polling, including at a zero time scale.
        inventory = FindFirstObjectByType<InventoryToggle>();
        restoreInventory = inventory != null && inventory.enabled;
        if (restoreInventory) inventory.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Update()
    {
        if (active == this) view.Tick(Time.unscaledDeltaTime);
    }

    private void Finish()
    {
        if (GameSaveSync.DemoMode) GameSaveSync.MarkDemoTutorialSeen(seenKey);
        else
        {
            PlayerPrefs.SetInt(seenKey, 1);
            PlayerPrefs.Save();
        }
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDisable()
    {
        if (active != this) return;

        active = null;
        if (restoreInventory && inventory != null) inventory.enabled = true;
        if (eventSystem != null && EventSystem.current == eventSystem)
            eventSystem.SetSelectedGameObject(previousSelection);
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        Time.timeScale = previousTimeScale;
        TownInputLock.Unlock();
    }
}
