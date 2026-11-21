using UnityEngine;

// Apply only settings owned here. SoundManager must not multiply master volume
// again; BGM/SFX gains and camera sensitivity remain their owners' integrations.
public static class SettingsApplier
{
    private static bool initialized;
    public static Vector2Int? LastDisplayRequest { get; private set; }
    public static FullScreenMode? LastDisplayMode { get; private set; }
    public static int DisplayApplicationCount { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Initialize()
    {
        if (initialized) return;
        GameSettings.Initialize();
        initialized = true;
        GameSettings.OnChanged += ApplyCurrent;
        ApplyCurrent();
    }

    private static void ApplyCurrent()
    {
        AudioListener.volume = GameSettings.MasterVolume;
        if (!GameSettings.HasSavedDisplaySettings) return;
        var resolution = new Vector2Int(GameSettings.ResolutionWidth, GameSettings.ResolutionHeight);
        FullScreenMode mode = GameSettings.ScreenMode;
        if (LastDisplayRequest.HasValue && LastDisplayRequest.Value == resolution && LastDisplayMode == mode) return;
        Screen.SetResolution(resolution.x, resolution.y, mode);
        LastDisplayRequest = resolution;
        LastDisplayMode = mode;
        DisplayApplicationCount++;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        GameSettings.OnChanged -= ApplyCurrent;
        initialized = false;
        LastDisplayRequest = null;
        LastDisplayMode = null;
        DisplayApplicationCount = 0;
    }
}
