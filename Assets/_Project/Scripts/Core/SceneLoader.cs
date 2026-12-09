using System;
using System.Collections;
using System.IO;
using NutNut.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[RequireComponent(typeof(GameManager))]
public class SceneLoader : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;

    private bool receivedInitialRequest;
    private bool isLoading;
    private string pendingScenePath;

    public event Action<string> OnSceneLoaded;

    private void OnEnable()
    {
        if (gameManager == null)
            gameManager = GetComponent<GameManager>();

        gameManager.OnSceneTransitionRequested += HandleSceneTransitionRequested;
        SceneManager.sceneLoaded += NotifyNetworkSceneLoaded;
    }

    private void OnDisable()
    {
        gameManager.OnSceneTransitionRequested -= HandleSceneTransitionRequested;
        SceneManager.sceneLoaded -= NotifyNetworkSceneLoaded;
    }

    private void NotifyNetworkSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || isLoading ||
            (!MultiplayerRoomServices.ActiveRound.HasValue && MultiplayerRoomServices.PendingRoom == null)) return;
        receivedInitialRequest = true;
        OnSceneLoaded?.Invoke(scene.name);
    }

    private void HandleSceneTransitionRequested(string sceneName)
    {
        if (MultiplayerRoomServices.ActiveRound.HasValue)
        {
            var path = ResolveScenePath(sceneName);
            var load = MultiplayerRoomServices.BeginNetworkLoad;
            if (path == null || load == null || isLoading)
                throw new InvalidOperationException("멀티플레이 씬 전환을 시작할 수 없습니다.");
            receivedInitialRequest = true;
            load(path);
            return;
        }
        // GameManager.Start sends this only after the initial scene has become available.
        if (!receivedInitialRequest)
        {
            receivedInitialRequest = true;
            if (SceneManager.GetActiveScene().name != "00_Bootstrap")
            {
                Debug.Log("[SceneLoader] Keeping the directly played scene; initial request ignored.", this);
                return;
            }
        }

        var scenePath = ResolveScenePath(sceneName);
        if (scenePath == null)
        {
            Debug.LogError($"[SceneLoader] Scene is not in the enabled build scenes: '{sceneName}'.", this);
            return;
        }

        // Queue before comparing with the current scene: a request may want to return to it.
        if (isLoading)
        {
            pendingScenePath = scenePath;
            return;
        }

        if (IsCurrentScene(scenePath))
            return;

        StartCoroutine(LoadScenes(scenePath));
    }

    private IEnumerator LoadScenes(string scenePath)
    {
        isLoading = true;
        try
        {
            while (scenePath != null)
            {
                if (!IsCurrentScene(scenePath))
                {
                    AsyncOperation operation = null;
                    try
                    {
                        operation = LoadScene(scenePath);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError($"[SceneLoader] Could not load '{scenePath}': {exception.Message}", this);
                    }

                    if (operation != null)
                    {
                        yield return operation;
                        var loadedName = Path.GetFileNameWithoutExtension(scenePath);
                        Debug.Log($"[SceneLoader] Loaded scene: {loadedName}", this);
                        OnSceneLoaded?.Invoke(loadedName);
                    }
                }

                scenePath = pendingScenePath;
                pendingScenePath = null;
            }
        }
        finally
        {
            isLoading = false;
            pendingScenePath = null;
        }
    }

    private static bool IsCurrentScene(string scenePath)
    {
        return string.Equals(SceneManager.GetActiveScene().path, scenePath, StringComparison.OrdinalIgnoreCase);
    }

    private static AsyncOperation LoadScene(string scenePath)
    {
#if UNITY_EDITOR
        if (scenePath == GameManager.DebugItemRoomScenePath)
            return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
        return SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
    }

    private static string ResolveScenePath(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return null;

#if UNITY_EDITOR
        if (sceneName == GameManager.DebugItemRoomScenePath)
            return sceneName;
#endif

        for (int index = 0; index < SceneManager.sceneCountInBuildSettings; index++)
        {
            var path = SceneUtility.GetScenePathByBuildIndex(index);
            if (string.Equals(path, sceneName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetFileNameWithoutExtension(path), sceneName, StringComparison.OrdinalIgnoreCase))
                return path;
        }

        return null;
    }
}
