using System;
using System.Collections;
using System.IO;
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
    }

    private void OnDisable()
    {
        gameManager.OnSceneTransitionRequested -= HandleSceneTransitionRequested;
    }

    private void HandleSceneTransitionRequested(string sceneName)
    {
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

        var scenePath = ResolveBuildScenePath(sceneName);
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
                        operation = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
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

    private static string ResolveBuildScenePath(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return null;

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
