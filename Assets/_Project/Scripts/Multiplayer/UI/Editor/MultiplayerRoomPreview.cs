#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NutNut.Multiplayer
{
    internal static class MultiplayerRoomPreview
    {
        private const string MenuPath = "NutNut/Multiplayer/Open Room Screen";

        [MenuItem(MenuPath, true)]
        private static bool CanOpen() => EditorApplication.isPlaying &&
            MultiplayerRoomServices.Create != null && !MultiplayerRoomScreen.IsVisible;

        [MenuItem(MenuPath)]
        private static void Open()
        {
            if (EventSystem.current == null)
            {
                Debug.LogWarning("대기실 UI를 확인하려면 EventSystem이 있는 타이틀 씬에서 Play하세요.");
                return;
            }
            MultiplayerRoomScreen.Open(null);
        }
    }
}
#endif
