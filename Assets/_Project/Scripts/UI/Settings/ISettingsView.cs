using System;
using UnityEngine;

public interface ISettingsView
{
    event Action<float> MasterVolumeChanged;
    event Action<float> BgmVolumeChanged;
    event Action<float> SfxVolumeChanged;
    event Action<float> MouseSensitivityChanged;
    event Action<FullScreenMode> ScreenModeChanged;
    event Action<Vector2Int> ResolutionChanged;
    event Action ResetRequested;
    event Action CloseRequested;

    void Show();
    void Hide();
    void Refresh(float master, float bgm, float sfx, float sensitivity, FullScreenMode mode, Vector2Int resolution);
}
