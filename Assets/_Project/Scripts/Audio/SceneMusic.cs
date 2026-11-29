using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class SceneMusic : MonoBehaviour
{
    private const float FadeSeconds = 1.5f;
    private static SceneMusic instance;
    private GameManager manager;
    private SoundManager sound;
    private string currentResource;
    private AudioSource raidAtmos, raidMusic;
    private bool raidActive;
    private float raidGain;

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
        raidGain = Mathf.MoveTowards(raidGain, raidActive ? 0.4f : 0f,
            0.4f * Time.unscaledDeltaTime / FadeSeconds);
        if (raidAtmos != null) raidAtmos.volume = raidGain;
        if (raidMusic != null) raidMusic.volume = raidGain;
        if (!raidActive && raidGain <= 0f)
        {
            if (raidAtmos != null && raidAtmos.isPlaying) raidAtmos.Stop();
            if (raidMusic != null && raidMusic.isPlaying) raidMusic.Stop();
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
        {
            if (!raidActive)
            {
                player.StopBgm(FadeSeconds);
                currentResource = null;
                StartRaidMusic();
            }
            return;
        }

        raidActive = false;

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

    private void StartRaidMusic()
    {
        var mixer = Resources.Load<UnityEngine.Audio.AudioMixer>("Audio/MainMixer");
        var groups = mixer != null ? mixer.FindMatchingGroups("Master/BGM") : null;
        if (groups == null || groups.Length != 1)
        {
            Debug.LogWarning("[SceneMusic] BGM mixer group was not found.");
            return;
        }
        if (raidAtmos == null) raidAtmos = CreateRaidSource(groups[0]);
        if (raidMusic == null) raidMusic = CreateRaidSource(groups[0]);
        StartRaidTrack(raidAtmos, "NutNutMusic/Music_HouseRaid_atmos1");
        StartRaidTrack(raidMusic, "NutNutMusic/Music_houseRaid_Music");
        raidActive = true;
    }

    private AudioSource CreateRaidSource(UnityEngine.Audio.AudioMixerGroup group)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.ignoreListenerVolume = true;
        source.outputAudioMixerGroup = group;
        source.volume = raidGain;
        return source;
    }

    private static void StartRaidTrack(AudioSource source, string resource)
    {
        if (source.isPlaying) return;
        source.clip = Resources.Load<AudioClip>(resource);
        if (source.clip != null) source.Play();
        else Debug.LogWarning($"[SceneMusic] Music was not found: {resource}");
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (manager != null) manager.OnPhaseChanged -= OnPhaseChanged;
        if (instance == this) instance = null;
    }
}
