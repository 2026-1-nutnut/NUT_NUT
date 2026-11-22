using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

internal static class TitleBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ShowInitialTitle()
    {
        if (SceneManager.GetActiveScene().name != GameManager.BootstrapSceneName) return;

        var game = GameManager.Instance;
        if (game == null)
        {
            Debug.LogError("[TitleBootstrap] GameManager is required to start the game.");
            return;
        }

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
        menu.OnStartRequested += () => game.BeginFromTitle();
    }
}
