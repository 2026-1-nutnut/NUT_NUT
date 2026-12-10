using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

internal struct SettingsValues
{
    public float MasterVolume;
    public float BgmVolume;
    public float SfxVolume;
    public float AlertVolume;
    public float MouseSensitivity;
    public FullScreenMode ScreenMode;
    public Vector2Int Resolution;
    public float RenderScale;
    public float ShadowDistance;
    public int AntiAliasing;
    public int TextureQuality;
    public bool VSync;
    public int FrameRateLimit;
    public bool MuteAll;

    public int GraphicsPreset
    {
        get
        {
            if (MatchesGraphics(.75f, 20f, 1, 2)) return 0;
            if (MatchesGraphics(1f, 50f, 1, 0)) return 1;
            if (MatchesGraphics(1.15f, 85f, 4, 0)) return 2;
            return 3;
        }
    }

    public void SetGraphicsPreset(int value)
    {
        switch (value)
        {
            case 0: SetGraphics(.75f, 20f, 1, 2); break;
            case 1: SetGraphics(1f, 50f, 1, 0); break;
            case 2: SetGraphics(1.15f, 85f, 4, 0); break;
        }
    }

    public bool Equals(SettingsValues other) =>
        MasterVolume == other.MasterVolume && BgmVolume == other.BgmVolume &&
        SfxVolume == other.SfxVolume && AlertVolume == other.AlertVolume && MouseSensitivity == other.MouseSensitivity &&
        ScreenMode == other.ScreenMode && Resolution == other.Resolution &&
        RenderScale == other.RenderScale && ShadowDistance == other.ShadowDistance &&
        AntiAliasing == other.AntiAliasing && TextureQuality == other.TextureQuality &&
        VSync == other.VSync && FrameRateLimit == other.FrameRateLimit && MuteAll == other.MuteAll;

    private bool MatchesGraphics(float scale, float shadows, int samples, int mipmapLimit) =>
        Mathf.Approximately(RenderScale, scale) && Mathf.Approximately(ShadowDistance, shadows) &&
        AntiAliasing == samples && TextureQuality == mipmapLimit;

    private void SetGraphics(float scale, float shadows, int samples, int mipmapLimit)
    {
        RenderScale = scale;
        ShadowDistance = shadows;
        AntiAliasing = samples;
        TextureQuality = mipmapLimit;
    }
}

// The current settings drive gameplay, and the saved snapshot is replaced by an explicit Save.
public static class GameSettings
{
    private const string Prefix = "nutnut.settings.";
    private const string MasterKey = Prefix + "masterVolume";
    private const string BgmKey = Prefix + "bgmVolume";
    private const string SfxKey = Prefix + "sfxVolume";
    private const string AlertKey = Prefix + "alertVolume";
    private const string SensitivityKey = Prefix + "mouseSensitivity";
    private const string ModeKey = Prefix + "screenMode";
    private const string WidthKey = Prefix + "resolutionWidth";
    private const string HeightKey = Prefix + "resolutionHeight";
    private const string RenderScaleKey = Prefix + "renderScale";
    private const string ShadowDistanceKey = Prefix + "shadowDistance";
    private const string AntiAliasingKey = Prefix + "antiAliasing";
    private const string TextureQualityKey = Prefix + "textureQuality";
    private const string VSyncKey = Prefix + "vSync";
    private const string FrameRateLimitKey = Prefix + "frameRateLimit";
    private const string MuteAllKey = Prefix + "muteAll";

    private static bool initialized;
    private static bool hasSavedDisplaySettings;
    private static bool hasDisplayOverride;
    private static SettingsValues defaults;
    private static SettingsValues current;
    private static SettingsValues saved;

    internal static SettingsValues CurrentValues { get { Initialize(); return current; } }
    internal static SettingsValues DefaultValues { get { Initialize(); return defaults; } }
    internal static bool HasUnsavedChanges { get { Initialize(); return !current.Equals(saved); } }
    internal static bool HasDisplayOverride { get { Initialize(); return hasDisplayOverride; } }

    public static float MasterVolume => CurrentValues.MasterVolume;
    public static float BgmVolume => CurrentValues.BgmVolume;
    public static float SfxVolume => CurrentValues.SfxVolume;
    public static float AlertVolume => CurrentValues.AlertVolume;
    public static float MouseSensitivity => CurrentValues.MouseSensitivity;
    public static FullScreenMode ScreenMode => CurrentValues.ScreenMode;
    public static int ResolutionWidth => CurrentValues.Resolution.x;
    public static int ResolutionHeight => CurrentValues.Resolution.y;
    public static bool HasSavedDisplaySettings { get { Initialize(); return hasSavedDisplaySettings; } }
    public static float RenderScale => CurrentValues.RenderScale;
    public static float ShadowDistance => CurrentValues.ShadowDistance;
    public static int AntiAliasing => CurrentValues.AntiAliasing;
    public static int TextureQuality => CurrentValues.TextureQuality;
    public static bool VSync => CurrentValues.VSync;
    public static int FrameRateLimit => CurrentValues.FrameRateLimit;
    public static bool MuteAll => CurrentValues.MuteAll;
    public static int GraphicsPreset => CurrentValues.GraphicsPreset;

    public static event Action OnChanged;

    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        defaults = GetInitialValues();
        current = defaults;

        current.MasterVolume = ReadFloat(MasterKey, defaults.MasterVolume, 0f, 1f);
        current.BgmVolume = ReadFloat(BgmKey, defaults.BgmVolume, 0f, 1f);
        current.SfxVolume = ReadFloat(SfxKey, defaults.SfxVolume, 0f, 1f);
        current.AlertVolume = ReadFloat(AlertKey, defaults.AlertVolume, 0f, 1f);
        current.MouseSensitivity = ReadFloat(SensitivityKey, defaults.MouseSensitivity, .25f, 2f);
        current.RenderScale = ReadFloat(RenderScaleKey, defaults.RenderScale, .5f, 1.5f);
        current.ShadowDistance = ReadFloat(ShadowDistanceKey, defaults.ShadowDistance, 0f, 120f);
        current.AntiAliasing = ReadInt(AntiAliasingKey, defaults.AntiAliasing, IsValidSamples);
        current.TextureQuality = ReadInt(TextureQualityKey, defaults.TextureQuality, IsValidMipmapLimit);
        current.VSync = ReadInt(VSyncKey, defaults.VSync ? 1 : 0, IsValidBool) != 0;
        current.FrameRateLimit = ReadInt(FrameRateLimitKey, defaults.FrameRateLimit, IsValidFrameRate);
        current.MuteAll = ReadInt(MuteAllKey, 0, IsValidBool) != 0;
        LoadDisplaySettings();
        saved = current;
    }

    private static SettingsValues GetInitialValues()
    {
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        int samples = pipeline != null ? pipeline.msaaSampleCount : QualitySettings.antiAliasing;
        return new SettingsValues
        {
            MasterVolume = 1f,
            BgmVolume = .8f,
            SfxVolume = .8f,
            AlertVolume = 1f,
            MouseSensitivity = 1f,
            ScreenMode = SafeScreenMode(Screen.fullScreenMode),
            Resolution = NativeDisplaySize(),
            RenderScale = Mathf.Clamp(pipeline != null ? pipeline.renderScale : 1f, .5f, 1.5f),
            ShadowDistance = Mathf.Clamp(pipeline != null ? pipeline.shadowDistance : QualitySettings.shadowDistance, 0f, 120f),
            AntiAliasing = IsValidSamples(samples) ? samples : 1,
            TextureQuality = Mathf.Clamp(QualitySettings.globalTextureMipmapLimit, 0, 2),
            VSync = QualitySettings.vSyncCount > 0,
            FrameRateLimit = IsValidFrameRate(Application.targetFrameRate) ? Application.targetFrameRate : -1
        };
    }

    internal static Vector2Int NativeDisplaySize()
    {
        var display = Screen.mainWindowDisplayInfo;
        return display.width > 0 && display.height > 0 ? new Vector2Int(display.width, display.height)
            : new Vector2Int(Mathf.Max(1, Screen.currentResolution.width), Mathf.Max(1, Screen.currentResolution.height));
    }

    private static FullScreenMode SafeScreenMode(FullScreenMode mode) =>
        mode == FullScreenMode.Windowed ? mode : FullScreenMode.FullScreenWindow;

    private static void LoadDisplaySettings()
    {
        bool hasMode = PlayerPrefs.HasKey(ModeKey);
        bool hasWidth = PlayerPrefs.HasKey(WidthKey);
        bool hasHeight = PlayerPrefs.HasKey(HeightKey);
        if (hasMode && hasWidth && hasHeight)
        {
            int mode = PlayerPrefs.GetInt(ModeKey, int.MinValue);
            var size = new Vector2Int(PlayerPrefs.GetInt(WidthKey, 0), PlayerPrefs.GetInt(HeightKey, 0));
            if (IsValidMode(mode) && IsValidResolution(size) &&
                ((FullScreenMode)mode != FullScreenMode.ExclusiveFullScreen || IsAvailableResolution(size)))
            {
                current.ScreenMode = SafeScreenMode((FullScreenMode)mode);
                current.Resolution = size;
                hasSavedDisplaySettings = true;
                hasDisplayOverride = true;
                return;
            }
        }

        // A missing, corrupt or unavailable saved display cannot request a resize on startup.
        if (!hasMode && !hasWidth && !hasHeight) return;
        PlayerPrefs.DeleteKey(ModeKey);
        PlayerPrefs.DeleteKey(WidthKey);
        PlayerPrefs.DeleteKey(HeightKey);
    }

    internal static void Apply(SettingsValues values)
    {
        Initialize();
        values.MasterVolume = ClampOrKeep(values.MasterVolume, current.MasterVolume, 0f, 1f);
        values.BgmVolume = ClampOrKeep(values.BgmVolume, current.BgmVolume, 0f, 1f);
        values.SfxVolume = ClampOrKeep(values.SfxVolume, current.SfxVolume, 0f, 1f);
        values.AlertVolume = ClampOrKeep(values.AlertVolume, current.AlertVolume, 0f, 1f);
        values.MouseSensitivity = ClampOrKeep(values.MouseSensitivity, current.MouseSensitivity, .25f, 2f);
        values.RenderScale = ClampOrKeep(values.RenderScale, current.RenderScale, .5f, 1.5f);
        values.ShadowDistance = ClampOrKeep(values.ShadowDistance, current.ShadowDistance, 0f, 120f);
        if (!IsValidSamples(values.AntiAliasing)) values.AntiAliasing = current.AntiAliasing;
        if (!IsValidMipmapLimit(values.TextureQuality)) values.TextureQuality = current.TextureQuality;
        if (!IsValidFrameRate(values.FrameRateLimit)) values.FrameRateLimit = current.FrameRateLimit;
        if (!IsValidMode((int)values.ScreenMode)) values.ScreenMode = current.ScreenMode;
        values.ScreenMode = SafeScreenMode(values.ScreenMode);
        if (!IsValidResolution(values.Resolution)) values.Resolution = current.Resolution;
        if (values.Equals(current)) return;

        hasDisplayOverride |= values.ScreenMode != current.ScreenMode || values.Resolution != current.Resolution;
        current = values;
        OnChanged?.Invoke();
    }

    public static void Save()
    {
        Initialize();
        PlayerPrefs.SetFloat(MasterKey, current.MasterVolume);
        PlayerPrefs.SetFloat(BgmKey, current.BgmVolume);
        PlayerPrefs.SetFloat(SfxKey, current.SfxVolume);
        PlayerPrefs.SetFloat(AlertKey, current.AlertVolume);
        PlayerPrefs.SetFloat(SensitivityKey, current.MouseSensitivity);
        PlayerPrefs.SetFloat(RenderScaleKey, current.RenderScale);
        PlayerPrefs.SetFloat(ShadowDistanceKey, current.ShadowDistance);
        PlayerPrefs.SetInt(AntiAliasingKey, current.AntiAliasing);
        PlayerPrefs.SetInt(TextureQualityKey, current.TextureQuality);
        PlayerPrefs.SetInt(VSyncKey, current.VSync ? 1 : 0);
        PlayerPrefs.SetInt(FrameRateLimitKey, current.FrameRateLimit);
        PlayerPrefs.SetInt(MuteAllKey, current.MuteAll ? 1 : 0);
        if (hasDisplayOverride)
        {
            PlayerPrefs.SetInt(ModeKey, (int)current.ScreenMode);
            PlayerPrefs.SetInt(WidthKey, current.Resolution.x);
            PlayerPrefs.SetInt(HeightKey, current.Resolution.y);
            hasSavedDisplaySettings = true;
        }
        PlayerPrefs.Save();
        saved = current;
    }

    public static void SetMasterVolume(float value)
    {
        var values = CurrentValues;
        values.MasterVolume = value;
        Apply(values);
    }

    public static void SetBgmVolume(float value)
    {
        var values = CurrentValues;
        values.BgmVolume = value;
        Apply(values);
    }

    public static void SetSfxVolume(float value)
    {
        var values = CurrentValues;
        values.SfxVolume = value;
        Apply(values);
    }

    public static void SetMouseSensitivity(float value)
    {
        var values = CurrentValues;
        values.MouseSensitivity = value;
        Apply(values);
    }

    public static void SetScreenMode(FullScreenMode mode)
    {
        var values = CurrentValues;
        values.ScreenMode = mode;
        Apply(values);
    }

    public static void SetResolution(int width, int height)
    {
        var values = CurrentValues;
        values.Resolution = new Vector2Int(width, height);
        Apply(values);
    }

    public static void SetGraphicsPreset(int value)
    {
        var values = CurrentValues;
        values.SetGraphicsPreset(value);
        Apply(values);
    }

    public static void SetRenderScale(float value)
    {
        var values = CurrentValues;
        values.RenderScale = value;
        Apply(values);
    }

    public static void SetShadowDistance(float value)
    {
        var values = CurrentValues;
        values.ShadowDistance = value;
        Apply(values);
    }

    public static void SetAntiAliasing(int value)
    {
        var values = CurrentValues;
        values.AntiAliasing = value;
        Apply(values);
    }

    public static void SetTextureQuality(int value)
    {
        var values = CurrentValues;
        values.TextureQuality = value;
        Apply(values);
    }

    public static void SetVSync(bool value)
    {
        var values = CurrentValues;
        values.VSync = value;
        Apply(values);
    }

    public static void SetFrameRateLimit(int value)
    {
        var values = CurrentValues;
        values.FrameRateLimit = value;
        Apply(values);
    }

    public static void SetMuteAll(bool value)
    {
        var values = CurrentValues;
        values.MuteAll = value;
        Apply(values);
    }

    public static void ResetToDefaults() => Apply(DefaultValues);

    private static float ClampOrKeep(float value, float previous, float minimum, float maximum) =>
        float.IsNaN(value) ? previous : Mathf.Clamp(value, minimum, maximum);

    private static float ReadFloat(string key, float fallback, float minimum, float maximum)
    {
        if (!PlayerPrefs.HasKey(key)) return fallback;
        float value = PlayerPrefs.GetFloat(key, float.NaN);
        if (!float.IsNaN(value) && !float.IsInfinity(value) && value >= minimum && value <= maximum) return value;
        PlayerPrefs.SetFloat(key, fallback);
        return fallback;
    }

    private static int ReadInt(string key, int fallback, Predicate<int> isValid)
    {
        if (!PlayerPrefs.HasKey(key)) return fallback;
        int value = PlayerPrefs.GetInt(key, int.MinValue);
        if (isValid(value)) return value;
        PlayerPrefs.SetInt(key, fallback);
        return fallback;
    }

    private static bool IsValidMode(int value) => Enum.IsDefined(typeof(FullScreenMode), value);
    private static bool IsValidSamples(int value) => value == 1 || value == 2 || value == 4 || value == 8;
    private static bool IsValidMipmapLimit(int value) => value >= 0 && value <= 2;
    private static bool IsValidBool(int value) => value == 0 || value == 1;
    private static bool IsValidFrameRate(int value) => value == -1 || value == 30 || value == 60 ||
        value == 120 || value == 144 || value == 165 || value == 240;

    private static bool IsValidResolution(Vector2Int size)
    {
        int maximum = Mathf.Max(SystemInfo.maxTextureSize, defaults.Resolution.x, defaults.Resolution.y, 1);
        return size.x > 0 && size.y > 0 && size.x <= maximum && size.y <= maximum;
    }

    private static bool IsAvailableResolution(Vector2Int size)
    {
        if (size == defaults.Resolution) return true;
        var resolutions = Screen.resolutions;
        if (resolutions.Length == 0) return true;
        foreach (var resolution in resolutions)
            if (resolution.width == size.x && resolution.height == size.y) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        initialized = false;
        hasSavedDisplaySettings = false;
        hasDisplayOverride = false;
        defaults = current = saved = default;
        OnChanged = null;
    }
}
