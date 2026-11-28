using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

internal static class TitleBootstrap
{
    private static SceneLoader loader;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        if (loader != null) loader.OnSceneLoaded -= OnSceneLoaded;
        loader = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        bool showInitialTitle = SceneManager.GetActiveScene().name == GameManager.BootstrapSceneName;
        var game = GameManager.Instance;
        loader = game != null ? game.GetComponent<SceneLoader>() : null;
        if (loader == null)
        {
            if (showInitialTitle)
                Debug.LogError("[TitleBootstrap] GameManager and SceneLoader are required to start the game.");
            return;
        }

        loader.OnSceneLoaded += OnSceneLoaded;
        if (showInitialTitle) ShowTitle(game, loader);
    }

    private static void OnSceneLoaded(string sceneName)
    {
        if (sceneName == GameManager.BootstrapSceneName)
            ShowTitle(GameManager.Instance, loader);
    }

    private static void ShowTitle(GameManager game, SceneLoader titleLoader)
    {
        if (game == null || titleLoader == null || GameObject.Find("NutNutTitle") != null) return;

        var root = new GameObject("NutNutTitle");
        if (Object.FindFirstObjectByType<AudioListener>() == null)
            root.AddComponent<AudioListener>();

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            var input = new GameObject("Title EventSystem");
            input.transform.SetParent(root.transform, false);
            input.AddComponent<EventSystem>();
            input.AddComponent<InputSystemUIInputModule>();
        }

        var menu = root.AddComponent<TitleMenu_TEMP>();
        menu.ConfigureSceneStart(game.BeginFromTitle, titleLoader);
    }
}
