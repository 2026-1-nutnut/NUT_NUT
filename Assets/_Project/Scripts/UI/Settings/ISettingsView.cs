using System;
using UnityEngine;

public interface ISettingsView
{
    event Action<float> MasterVolumeChanged;
    event Action<float> BgmVolumeChanged;
    event Action<float> SfxVolumeChanged;
    event Action<float> AlertVolumeChanged;
    event Action<float> MouseSensitivityChanged;
    event Action<FullScreenMode> ScreenModeChanged;
    event Action<Vector2Int> ResolutionChanged;
    event Action<int> GraphicsPresetChanged;
    event Action<float> RenderScaleChanged;
    event Action<float> ShadowDistanceChanged;
    event Action<int> AntiAliasingChanged;
    event Action<int> TextureQualityChanged;
    event Action<bool> VSyncChanged;
    event Action<int> FrameRateLimitChanged;
    event Action<bool> MuteAllChanged;
    event Action ResetRequested;
    event Action ApplyRequested;
    event Action SaveRequested;
    event Action CloseRequested;
    event Action ReturnToTitleRequested;
    event Action QuitRequested;

    void Show();
    void Hide();
    void Refresh(float master, float bgm, float sfx, float sensitivity, FullScreenMode mode, Vector2Int resolution);
    void RefreshGraphics(int preset, float renderScale, float shadowDistance, int antiAliasing, int textureQuality,
        bool vSync, int frameRateLimit);
    void RefreshSound(bool muted, float alertVolume);
    void RefreshActions(bool canApply, bool canSave, string status);
    void RefreshExit(bool canReturnToTitle);
}
