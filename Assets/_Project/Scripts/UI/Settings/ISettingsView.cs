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
    event Action<bool> MuteAllChanged;
    event Action<KeyboardAction?> KeyBindingRequested;
    event Action ResetRequested;
    event Action ApplyRequested;
    event Action SaveRequested;
    event Action CloseRequested;
    event Action ReturnToTitleRequested;
    event Action QuitRequested;

    void Show();
    void Hide();
    bool TryDismissPopup();
    void Refresh(float master, float bgm, float sfx, float sensitivity, FullScreenMode mode, Vector2Int resolution);
    void RefreshGraphics(int preset);
    void RefreshSound(bool muted, float alertVolume);
    void RefreshKeyBindings(KeyboardBindings bindings, KeyboardAction? capturing);
    void RefreshActions(bool canApply, bool canSave, string status);
    void RefreshExit(bool canReturnToTitle);
}
