using System;
using UnityEngine;

// Shared settings values. Audio/camera owners read these properties and events;
// application of settings stays in SettingsApplier.
public static class GameSettings
{
    private const string Prefix = "nutnut.settings.";
    private const string MasterKey = Prefix + "masterVolume";
    private const string BgmKey = Prefix + "bgmVolume";
    private const string SfxKey = Prefix + "sfxVolume";
    private const string SensitivityKey = Prefix + "mouseSensitivity";
    private const string ModeKey = Prefix + "screenMode";
    private const string WidthKey = Prefix + "resolutionWidth";
    private const string HeightKey = Prefix + "resolutionHeight";
    private const float DefaultMaster = 1f;
    private const float DefaultBgm = .8f;
    private const float DefaultSfx = .8f;
    private const float DefaultSensitivity = 1f;

    private static bool initialized;
    private static float masterVolume, bgmVolume, sfxVolume, mouseSensitivity;
    private static FullScreenMode screenMode, initialScreenMode;
    private static int resolutionWidth, resolutionHeight, initialWidth, initialHeight;
    private static bool hasSavedDisplaySettings;

    public static float MasterVolume { get { Initialize(); return masterVolume; } }
    public static float BgmVolume { get { Initialize(); return bgmVolume; } }
    public static float SfxVolume { get { Initialize(); return sfxVolume; } }
    public static float MouseSensitivity { get { Initialize(); return mouseSensitivity; } }
    public static FullScreenMode ScreenMode { get { Initialize(); return screenMode; } }
    public static int ResolutionWidth { get { Initialize(); return resolutionWidth; } }
    public static int ResolutionHeight { get { Initialize(); return resolutionHeight; } }
    public static bool HasSavedDisplaySettings { get { Initialize(); return hasSavedDisplaySettings; } }
    public static event Action OnChanged;

    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        initialWidth = Mathf.Max(1, Screen.width);
        initialHeight = Mathf.Max(1, Screen.height);
        initialScreenMode = Screen.fullScreenMode;
        resolutionWidth = initialWidth;
        resolutionHeight = initialHeight;
        screenMode = initialScreenMode;
        masterVolume = ReadFloat(MasterKey, DefaultMaster, 0f, 1f);
        bgmVolume = ReadFloat(BgmKey, DefaultBgm, 0f, 1f);
        sfxVolume = ReadFloat(SfxKey, DefaultSfx, 0f, 1f);
        mouseSensitivity = ReadFloat(SensitivityKey, DefaultSensitivity, .25f, 2f);

        bool anyDisplayKey = PlayerPrefs.HasKey(ModeKey) || PlayerPrefs.HasKey(WidthKey) || PlayerPrefs.HasKey(HeightKey);
        bool completeDisplay = PlayerPrefs.HasKey(ModeKey) && PlayerPrefs.HasKey(WidthKey) && PlayerPrefs.HasKey(HeightKey);
        if (completeDisplay)
        {
            int mode = PlayerPrefs.GetInt(ModeKey, int.MinValue);
            int width = PlayerPrefs.GetInt(WidthKey, 0);
            int height = PlayerPrefs.GetInt(HeightKey, 0);
            if (IsValidMode(mode) && IsValidResolution(width, height) && IsAvailableResolution(width, height))
            {
                screenMode = (FullScreenMode)mode;
                resolutionWidth = width;
                resolutionHeight = height;
                hasSavedDisplaySettings = true;
            }
        }
        // Incomplete, corrupt or unavailable display preferences must never
        // turn loading defaults into an unexpected window resize.
        if (anyDisplayKey && !hasSavedDisplaySettings)
        {
            PlayerPrefs.DeleteKey(ModeKey);
            PlayerPrefs.DeleteKey(WidthKey);
            PlayerPrefs.DeleteKey(HeightKey);
        }
        Application.quitting -= Save;
        Application.quitting += Save;
    }

    public static void SetMasterVolume(float value) => SetFloat(ref masterVolume, MasterKey, value, 0f, 1f);
    public static void SetBgmVolume(float value) => SetFloat(ref bgmVolume, BgmKey, value, 0f, 1f);
    public static void SetSfxVolume(float value) => SetFloat(ref sfxVolume, SfxKey, value, 0f, 1f);
    public static void SetMouseSensitivity(float value) => SetFloat(ref mouseSensitivity, SensitivityKey, value, .25f, 2f);

    public static void SetScreenMode(FullScreenMode mode)
    {
        Initialize();
        if (!IsValidMode((int)mode) || screenMode == mode) return;
        screenMode = mode;
        StoreDisplay();
        OnChanged?.Invoke();
    }

    public static void SetResolution(int width, int height)
    {
        Initialize();
        if (!IsValidResolution(width, height) || (resolutionWidth == width && resolutionHeight == height)) return;
        resolutionWidth = width;
        resolutionHeight = height;
        StoreDisplay();
        OnChanged?.Invoke();
    }

    public static void ResetToDefaults()
    {
        Initialize();
        bool displayChanged = screenMode != initialScreenMode || resolutionWidth != initialWidth || resolutionHeight != initialHeight;
        bool changed = displayChanged || masterVolume != DefaultMaster || bgmVolume != DefaultBgm ||
            sfxVolume != DefaultSfx || mouseSensitivity != DefaultSensitivity;
        masterVolume = DefaultMaster;
        bgmVolume = DefaultBgm;
        sfxVolume = DefaultSfx;
        mouseSensitivity = DefaultSensitivity;
        screenMode = initialScreenMode;
        resolutionWidth = initialWidth;
        resolutionHeight = initialHeight;
        PlayerPrefs.SetFloat(MasterKey, masterVolume);
        PlayerPrefs.SetFloat(BgmKey, bgmVolume);
        PlayerPrefs.SetFloat(SfxKey, sfxVolume);
        PlayerPrefs.SetFloat(SensitivityKey, mouseSensitivity);
        if (displayChanged) StoreDisplay();
        if (changed) OnChanged?.Invoke();
    }

    // Setters write preferences immediately; closing the settings window and
    // Application.quitting flush them without writing to disk on every slider tick.
    public static void Save()
    {
        Initialize();
        PlayerPrefs.Save();
    }

    private static void SetFloat(ref float field, string key, float value, float minimum, float maximum)
    {
        Initialize();
        if (float.IsNaN(value)) return;
        value = Mathf.Clamp(value, minimum, maximum);
        if (field == value) return;
        field = value;
        PlayerPrefs.SetFloat(key, value);
        OnChanged?.Invoke();
    }

    private static float ReadFloat(string key, float fallback, float minimum, float maximum)
    {
        if (!PlayerPrefs.HasKey(key)) return fallback;
        float value = PlayerPrefs.GetFloat(key, float.NaN);
        if (!float.IsNaN(value) && !float.IsInfinity(value) && value >= minimum && value <= maximum) return value;
        PlayerPrefs.SetFloat(key, fallback);
        return fallback;
    }

    private static void StoreDisplay()
    {
        PlayerPrefs.SetInt(ModeKey, (int)screenMode);
        PlayerPrefs.SetInt(WidthKey, resolutionWidth);
        PlayerPrefs.SetInt(HeightKey, resolutionHeight);
        hasSavedDisplaySettings = true;
    }

    private static bool IsValidMode(int value) => Enum.IsDefined(typeof(FullScreenMode), value);
    private static bool IsValidResolution(int width, int height)
    {
        int maximum = Mathf.Max(SystemInfo.maxTextureSize, initialWidth, initialHeight, 1);
        return width > 0 && height > 0 && width <= maximum && height <= maximum;
    }
    private static bool IsAvailableResolution(int width, int height)
    {
        if (width == initialWidth && height == initialHeight) return true;
        var resolutions = Screen.resolutions;
        if (resolutions.Length == 0) return true;
        foreach (var resolution in resolutions)
            if (resolution.width == width && resolution.height == height) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        Application.quitting -= Save;
        initialized = false;
        hasSavedDisplaySettings = false;
        masterVolume = DefaultMaster;
        bgmVolume = DefaultBgm;
        sfxVolume = DefaultSfx;
        mouseSensitivity = DefaultSensitivity;
        resolutionWidth = resolutionHeight = initialWidth = initialHeight = 0;
        screenMode = initialScreenMode = default;
        OnChanged = null;
    }
}
