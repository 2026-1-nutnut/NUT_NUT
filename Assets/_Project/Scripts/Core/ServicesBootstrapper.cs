using UnityEngine;

public static class ServicesBootstrapper
{
    private static GameObject instance;
    private static bool isCreating;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
        isCreating = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureServices()
    {
        if (instance != null || isCreating)
            return;

        // Also recover an existing instance when static state was reset without a scene reload.
        var existing = Object.FindFirstObjectByType<SceneLoader>(FindObjectsInactive.Include);
        if (existing != null)
        {
            instance = existing.transform.root.gameObject;
            Object.DontDestroyOnLoad(instance);
            return;
        }

        var prefab = Resources.Load<GameObject>("Services");
        if (prefab == null)
        {
            Debug.LogError("[ServicesBootstrapper] Missing Resources/Services prefab.");
            return;
        }

        isCreating = true;
        try
        {
            instance = Object.Instantiate(prefab);
            instance.name = prefab.name;
            Object.DontDestroyOnLoad(instance);
        }
        finally
        {
            isCreating = false;
        }
    }
}
