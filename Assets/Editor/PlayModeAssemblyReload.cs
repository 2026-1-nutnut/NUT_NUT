using UnityEditor;

// Active sessions own non-serializable state (state machines, fishing, and save tasks).
// Apply compiled scripts after the session ends, when Awake can build that state again.
[InitializeOnLoad]
internal static class PlayModeAssemblyReload
{
    private static bool holdsReloadLock;

    static PlayModeAssemblyReload()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.quitting += Release;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && !holdsReloadLock)
        {
            EditorApplication.LockReloadAssemblies();
            holdsReloadLock = true;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            Release();
        }
    }

    private static void Release()
    {
        if (!holdsReloadLock) return;
        holdsReloadLock = false;
        EditorApplication.UnlockReloadAssemblies();
    }
}
