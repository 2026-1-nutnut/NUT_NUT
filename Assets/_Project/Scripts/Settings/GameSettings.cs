using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Settings values and persistence. Apply them through SettingsApplier and audio source bindings.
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
    private const string RenderScaleKey = Prefix + "renderScale";
    private const string ShadowDistanceKey = Prefix + "shadowDistance";
    private const string AntiAliasingKey = Prefix + "antiAliasing";
    private const string TextureQualityKey = Prefix + "textureQuality";
    private const string VSyncKey = Prefix + "vSync";
    private const string FrameRateLimitKey = Prefix + "frameRateLimit";
    private const string MuteAllKey = Prefix + "muteAll";
    private const float DefaultMaster = 1f;
    private const float DefaultBgm = .8f;
    private const float DefaultSfx = .8f;
    private const float DefaultSensitivity = 1f;

    private static bool initialized;
    private static float masterVolume, bgmVolume, sfxVolume, mouseSensitivity;
    private static FullScreenMode screenMode, initialScreenMode;
    private static int resolutionWidth, resolutionHeight, initialWidth, initialHeight;
    private static bool hasSavedDisplaySettings;
    private static float renderScale, initialRenderScale, shadowDistance, initialShadowDistance;
    private static int antiAliasing, initialAntiAliasing, textureQuality, initialTextureQuality;
    private static int frameRateLimit, initialFrameRateLimit;
    private static bool vSync, initialVSync, muteAll;

    public static float MasterVolume { get { Initialize(); return masterVolume; } }
    public static float BgmVolume { get { Initialize(); return bgmVolume; } }
    public static float SfxVolume { get { Initialize(); return sfxVolume; } }
    public static float MouseSensitivity { get { Initialize(); return mouseSensitivity; } }
    public static FullScreenMode ScreenMode { get { Initialize(); return screenMode; } }
    public static int ResolutionWidth { get { Initialize(); return resolutionWidth; } }
    public static int ResolutionHeight { get { Initialize(); return resolutionHeight; } }
    public static bool HasSavedDisplaySettings { get { Initialize(); return hasSavedDisplaySettings; } }
    public static float RenderScale { get { Initialize(); return renderScale; } }
    public static float ShadowDistance { get { Initialize(); return shadowDistance; } }
    public static int AntiAliasing { get { Initialize(); return antiAliasing; } }
    public static int TextureQuality { get { Initialize(); return textureQuality; } }
    public static bool VSync { get { Initialize(); return vSync; } }
    public static int FrameRateLimit { get { Initialize(); return frameRateLimit; } }
    public static bool MuteAll { get { Initialize(); return muteAll; } }
    public static int GraphicsPreset
    {
        get
        {
            Initialize();
            if (MatchesGraphics(.75f, 20f, 1, 2)) return 0;
            if (MatchesGraphics(1f, 50f, 1, 0)) return 1;
            if (MatchesGraphics(1.15f, 85f, 4, 0)) return 2;
            return 3;
        }
    }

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
        LoadPerformanceSettings();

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
    public static void SetRenderScale(float value) => SetFloat(ref renderScale, RenderScaleKey, value, .5f, 1.5f);
    public static void SetShadowDistance(float value) => SetFloat(ref shadowDistance, ShadowDistanceKey, value, 0f, 120f);
    public static void SetAntiAliasing(int value) => SetInt(ref antiAliasing, AntiAliasingKey, value, IsValidSamples);
    public static void SetTextureQuality(int value) => SetInt(ref textureQuality, TextureQualityKey, value, IsValidMipmapLimit);
    public static void SetFrameRateLimit(int value) => SetInt(ref frameRateLimit, FrameRateLimitKey, value, IsValidFrameRate);
    public static void SetVSync(bool value) => SetBool(ref vSync, VSyncKey, value);
    public static void SetMuteAll(bool value) => SetBool(ref muteAll, MuteAllKey, value);

    public static void SetGraphicsPreset(int value)
    {
        Initialize();
        switch (value)
        {
            case 0: SetGraphics(.75f, 20f, 1, 2); break;
            case 1: SetGraphics(1f, 50f, 1, 0); break;
            case 2: SetGraphics(1.15f, 85f, 4, 0); break;
        }
    }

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
            sfxVolume != DefaultSfx || mouseSensitivity != DefaultSensitivity || muteAll ||
            !MatchesGraphics(initialRenderScale, initialShadowDistance, initialAntiAliasing, initialTextureQuality) ||
            frameRateLimit != initialFrameRateLimit || vSync != initialVSync;
        masterVolume = DefaultMaster;
        bgmVolume = DefaultBgm;
        sfxVolume = DefaultSfx;
        mouseSensitivity = DefaultSensitivity;
        muteAll = false;
        renderScale = initialRenderScale;
        shadowDistance = initialShadowDistance;
        antiAliasing = initialAntiAliasing;
        textureQuality = initialTextureQuality;
        frameRateLimit = initialFrameRateLimit;
        vSync = initialVSync;
        screenMode = initialScreenMode;
        resolutionWidth = initialWidth;
        resolutionHeight = initialHeight;
        PlayerPrefs.SetFloat(MasterKey, masterVolume);
        PlayerPrefs.SetFloat(BgmKey, bgmVolume);
        PlayerPrefs.SetFloat(SfxKey, sfxVolume);
        PlayerPrefs.SetFloat(SensitivityKey, mouseSensitivity);
        PlayerPrefs.SetInt(MuteAllKey, 0);
        PlayerPrefs.SetInt(FrameRateLimitKey, frameRateLimit);
        PlayerPrefs.SetInt(VSyncKey, vSync ? 1 : 0);
        StoreGraphics();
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

    private static void SetInt(ref int field, string key, int value, Predicate<int> isValid)
    {
        Initialize();
        if (field == value || !isValid(value)) return;
        field = value;
        PlayerPrefs.SetInt(key, value);
        OnChanged?.Invoke();
    }

    private static void SetBool(ref bool field, string key, bool value)
    {
        Initialize();
        if (field == value) return;
        field = value;
        PlayerPrefs.SetInt(key, value ? 1 : 0);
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

    private static int ReadInt(string key, int fallback, Predicate<int> isValid)
    {
        if (!PlayerPrefs.HasKey(key)) return fallback;
        int value = PlayerPrefs.GetInt(key, int.MinValue);
        if (isValid(value)) return value;
        PlayerPrefs.SetInt(key, fallback);
        return fallback;
    }

    private static void LoadPerformanceSettings()
    {
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        initialRenderScale = Mathf.Clamp(pipeline != null ? pipeline.renderScale : 1f, .5f, 1.5f);
        initialShadowDistance = Mathf.Clamp(pipeline != null ? pipeline.shadowDistance : QualitySettings.shadowDistance, 0f, 120f);
        int samples = pipeline != null ? pipeline.msaaSampleCount : QualitySettings.antiAliasing;
        initialAntiAliasing = IsValidSamples(samples) ? samples : 1;
        initialTextureQuality = Mathf.Clamp(QualitySettings.globalTextureMipmapLimit, 0, 2);
        initialVSync = QualitySettings.vSyncCount > 0;
        initialFrameRateLimit = IsValidFrameRate(Application.targetFrameRate) ? Application.targetFrameRate : -1;
        renderScale = ReadFloat(RenderScaleKey, initialRenderScale, .5f, 1.5f);
        shadowDistance = ReadFloat(ShadowDistanceKey, initialShadowDistance, 0f, 120f);
        antiAliasing = ReadInt(AntiAliasingKey, initialAntiAliasing, IsValidSamples);
        textureQuality = ReadInt(TextureQualityKey, initialTextureQuality, IsValidMipmapLimit);
        vSync = ReadInt(VSyncKey, initialVSync ? 1 : 0, IsValidBool) != 0;
        frameRateLimit = ReadInt(FrameRateLimitKey, initialFrameRateLimit, IsValidFrameRate);
        muteAll = ReadInt(MuteAllKey, 0, IsValidBool) != 0;
    }

    private static void SetGraphics(float scale, float shadows, int samples, int mipmapLimit)
    {
        if (MatchesGraphics(scale, shadows, samples, mipmapLimit)) return;
        renderScale = scale;
        shadowDistance = shadows;
        antiAliasing = samples;
        textureQuality = mipmapLimit;
        StoreGraphics();
        OnChanged?.Invoke();
    }

    private static bool MatchesGraphics(float scale, float shadows, int samples, int mipmapLimit) =>
        Mathf.Approximately(renderScale, scale) && Mathf.Approximately(shadowDistance, shadows) &&
        antiAliasing == samples && textureQuality == mipmapLimit;

    private static void StoreGraphics()
    {
        PlayerPrefs.SetFloat(RenderScaleKey, renderScale);
        PlayerPrefs.SetFloat(ShadowDistanceKey, shadowDistance);
        PlayerPrefs.SetInt(AntiAliasingKey, antiAliasing);
        PlayerPrefs.SetInt(TextureQualityKey, textureQuality);
    }

    private static void StoreDisplay()
    {
        PlayerPrefs.SetInt(ModeKey, (int)screenMode);
        PlayerPrefs.SetInt(WidthKey, resolutionWidth);
        PlayerPrefs.SetInt(HeightKey, resolutionHeight);
        hasSavedDisplaySettings = true;
    }

    private static bool IsValidMode(int value) => Enum.IsDefined(typeof(FullScreenMode), value);
    private static bool IsValidSamples(int value) => value == 1 || value == 2 || value == 4 || value == 8;
    private static bool IsValidMipmapLimit(int value) => value >= 0 && value <= 2;
    private static bool IsValidBool(int value) => value == 0 || value == 1;
    private static bool IsValidFrameRate(int value) => value == -1 || value == 30 || value == 60 ||
        value == 120 || value == 144 || value == 165 || value == 240;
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
