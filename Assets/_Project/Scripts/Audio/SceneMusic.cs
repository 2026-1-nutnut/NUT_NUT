using UnityEngine;
using UnityEngine.SceneManagement;

internal static class SceneMusic
{
    private const float FadeSeconds = 1.5f;
    private static bool playingNest;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => playingNest = false;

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

        if (scene.name == GameManager.DefaultSettlementSceneName)
        {
            var clip = Resources.Load<AudioClip>("NutNutMusic/Music_Nest");
            if (clip == null)
            {
                Debug.LogWarning("[SceneMusic] Nest music was not found.");
                return;
            }
            sound.PlayBgm(clip, FadeSeconds);
            playingNest = true;
        }
        else if (playingNest)
        {
            sound.StopBgm(FadeSeconds);
            playingNest = false;
        }
    }
}
