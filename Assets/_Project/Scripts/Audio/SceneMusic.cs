using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class SceneMusic : MonoBehaviour
{
    private const float FadeSeconds = 1.5f;
    private static SceneMusic instance;
    private GameManager manager;
    private SoundManager sound;
    private string currentResource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        if (instance == null && FindFirstObjectByType<SceneMusic>() == null)
            new GameObject("Scene Music").AddComponent<SceneMusic>();
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Update()
    {
        if (manager != GameManager.Instance)
        {
            if (manager != null) manager.OnPhaseChanged -= OnPhaseChanged;
            manager = GameManager.Instance;
            if (manager != null) manager.OnPhaseChanged += OnPhaseChanged;
            RefreshMusic();
        }
        if (sound != SoundManager.Instance)
        {
            sound = SoundManager.Instance;
            currentResource = null;
            RefreshMusic();
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) RefreshMusic();
    }

    private void OnPhaseChanged(DayPhase phase) => RefreshMusic();

    private void RefreshMusic()
    {
        var player = SoundManager.Instance;
        if (player == null) return;

        string scene = SceneManager.GetActiveScene().name;
        string resource = null;
        if (scene == "01_Nest" || scene == GameManager.DefaultSettlementSceneName)
        {
            bool evening = manager != null && (manager.CurrentPhase == DayPhase.EveningSort ||
                manager.CurrentPhase == DayPhase.Sleep);
            resource = evening ? "NutNutMusic/Music_Nest" : "NutNutMusic/Music_Morning";
        }
        else if (scene == GameManager.DefaultRaidSceneName)
            resource = "NutNutMusic/Music_HouseRaid_atmos1";

        if (resource == currentResource) return;
        if (resource == null)
        {
            if (currentResource != null) player.StopBgm(FadeSeconds);
            currentResource = null;
            return;
        }

        var clip = Resources.Load<AudioClip>(resource);
        if (clip == null)
        {
            Debug.LogWarning($"[SceneMusic] Music was not found: {resource}");
            if (currentResource != null) player.StopBgm(FadeSeconds);
            currentResource = resource;
            return;
        }
        player.PlayBgm(clip, FadeSeconds);
        currentResource = resource;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (manager != null) manager.OnPhaseChanged -= OnPhaseChanged;
        if (instance == this) instance = null;
    }
}
