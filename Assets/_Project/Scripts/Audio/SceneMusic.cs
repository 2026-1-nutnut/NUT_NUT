using UnityEngine;
using UnityEngine.SceneManagement;

internal static class SceneMusic
{
    private const float FadeSeconds = 1.5f;
    private static bool playingSceneMusic;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => playingSceneMusic = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        UpdateMusic(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) UpdateMusic(scene);
    }

    private static void UpdateMusic(Scene scene)
    {
        var sound = SoundManager.Instance;
        if (sound == null) return;

        string resource = null;
        if (scene.name == GameManager.DefaultSettlementSceneName)
            resource = "NutNutMusic/Music_Nest";
        else if (scene.name == GameManager.DefaultRaidSceneName)
            resource = "NutNutMusic/Music_HouseRaid_atmos1";

        if (resource != null)
        {
            var clip = Resources.Load<AudioClip>(resource);
            if (clip == null)
            {
                Debug.LogWarning($"[SceneMusic] Music was not found: {resource}");
                if (playingSceneMusic) sound.StopBgm(FadeSeconds);
                playingSceneMusic = false;
                return;
            }
            sound.PlayBgm(clip, FadeSeconds);
            playingSceneMusic = true;
        }
        else if (playingSceneMusic)
        {
            sound.StopBgm(FadeSeconds);
            playingSceneMusic = false;
        }
    }
}
