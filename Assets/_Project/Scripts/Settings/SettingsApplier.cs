using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Master gain is applied once at the listener. Individual audio sources apply their channel gain.
public static class SettingsApplier
{
    private static bool initialized;
    private static RenderPipelineAsset originalQualityPipeline;
    private static UniversalRenderPipelineAsset runtimePipeline;
    private static int originalFrameRate, originalVSyncCount, originalMipmapLimit, originalSamples;
    private static float originalShadowDistance;
    public static Vector2Int? LastDisplayRequest { get; private set; }
    public static FullScreenMode? LastDisplayMode { get; private set; }
    public static int DisplayApplicationCount { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Initialize()
    {
        if (initialized) return;
        GameSettings.Initialize();
        originalQualityPipeline = QualitySettings.renderPipeline;
        originalFrameRate = Application.targetFrameRate;
        originalVSyncCount = QualitySettings.vSyncCount;
        originalMipmapLimit = QualitySettings.globalTextureMipmapLimit;
        originalSamples = QualitySettings.antiAliasing;
        originalShadowDistance = QualitySettings.shadowDistance;
        initialized = true;
        GameSettings.OnChanged += ApplyCurrent;
        Application.quitting += ReleaseRuntimeSettings;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged += HandleEditorPlayModeChanged;
#endif
        ApplyCurrent();
    }

    private static void ApplyCurrent()
    {
        AudioListener.volume = GameSettings.MuteAll ? 0f : GameSettings.MasterVolume;
        ApplyPerformance();
        if ((Application.isEditor || Application.isBatchMode) && !GameSettings.HasDisplayOverride) return;
        var resolution = new Vector2Int(GameSettings.ResolutionWidth, GameSettings.ResolutionHeight);
        FullScreenMode mode = GameSettings.ScreenMode;
        if (LastDisplayRequest.HasValue && LastDisplayRequest.Value == resolution && LastDisplayMode == mode) return;
#if UNITY_EDITOR
        if (!Application.isBatchMode)
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)resolution.x, (uint)resolution.y, "NutNut");
#else
        Screen.SetResolution(resolution.x, resolution.y, mode);
#endif
        LastDisplayRequest = resolution;
        LastDisplayMode = mode;
        DisplayApplicationCount++;
    }

    private static void ApplyPerformance()
    {
        int sync = GameSettings.VSync ? Mathf.Max(1, originalVSyncCount) : 0;
        if (QualitySettings.vSyncCount != sync) QualitySettings.vSyncCount = sync;
        if (Application.targetFrameRate != GameSettings.FrameRateLimit) Application.targetFrameRate = GameSettings.FrameRateLimit;
        if (QualitySettings.globalTextureMipmapLimit != GameSettings.TextureQuality)
            QualitySettings.globalTextureMipmapLimit = GameSettings.TextureQuality;

        if (runtimePipeline == null)
        {
            var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (source == null)
            {
                if (QualitySettings.shadowDistance != GameSettings.ShadowDistance)
                    QualitySettings.shadowDistance = GameSettings.ShadowDistance;
                int samples = GameSettings.AntiAliasing == 1 ? 0 : GameSettings.AntiAliasing;
                if (QualitySettings.antiAliasing != samples) QualitySettings.antiAliasing = samples;
                return;
            }

            if (Mathf.Approximately(source.renderScale, GameSettings.RenderScale) &&
                Mathf.Approximately(source.shadowDistance, GameSettings.ShadowDistance) &&
                source.msaaSampleCount == GameSettings.AntiAliasing) return;

            // The renderer reads these options from the active asset each frame. Clone once so the
            // project assets and their edit-mode values remain untouched when adjusting controls.
            runtimePipeline = Object.Instantiate(source);
            runtimePipeline.name = source.name + " (Runtime Settings)";
            runtimePipeline.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            UpdatePipelineValues();
            QualitySettings.renderPipeline = runtimePipeline;
            return;
        }

        UpdatePipelineValues();
    }

    private static void UpdatePipelineValues()
    {
        runtimePipeline.renderScale = GameSettings.RenderScale;
        runtimePipeline.shadowDistance = GameSettings.ShadowDistance;
        runtimePipeline.msaaSampleCount = GameSettings.AntiAliasing;
    }

    private static void ReleaseRuntimeSettings()
    {
        if (!initialized) return;
        GameSettings.OnChanged -= ApplyCurrent;
        Application.quitting -= ReleaseRuntimeSettings;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged -= HandleEditorPlayModeChanged;
#endif
        if (runtimePipeline != null)
        {
            if (QualitySettings.renderPipeline == runtimePipeline) QualitySettings.renderPipeline = originalQualityPipeline;
            Object.Destroy(runtimePipeline);
            runtimePipeline = null;
        }
        if (QualitySettings.vSyncCount != originalVSyncCount) QualitySettings.vSyncCount = originalVSyncCount;
        if (Application.targetFrameRate != originalFrameRate) Application.targetFrameRate = originalFrameRate;
        if (QualitySettings.globalTextureMipmapLimit != originalMipmapLimit)
            QualitySettings.globalTextureMipmapLimit = originalMipmapLimit;
        if (QualitySettings.shadowDistance != originalShadowDistance) QualitySettings.shadowDistance = originalShadowDistance;
        if (QualitySettings.antiAliasing != originalSamples) QualitySettings.antiAliasing = originalSamples;
        originalQualityPipeline = null;
        initialized = false;
    }

#if UNITY_EDITOR
    private static void HandleEditorPlayModeChanged(UnityEditor.PlayModeStateChange state)
    {
        if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) ReleaseRuntimeSettings();
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        ReleaseRuntimeSettings();
        LastDisplayRequest = null;
        LastDisplayMode = null;
        DisplayApplicationCount = 0;
    }
}
