using System;
using UnityEngine;

// 패널(상점, 이정표 등)이 열려 있는 동안 마을 캡슐 이동과 E 상호작용을 막는 횟수 잠금.
// 여러 패널이 동시에 걸 수 있도록 횟수를 센다. 패널 쪽 연결은 Step 4, 5에서 한다.
public static class TownInputLock
{
    private static int count;
    private static int cameraAllowedCount;

    public static bool IsLocked => count > 0;
    internal static bool IsCameraLocked => count > cameraAllowedCount;

    // 잠김 여부가 실제로 바뀔 때만 발생한다. true = 잠김.
    public static event Action<bool> OnLockChanged;

    public static void Lock() => Lock(allowCameraRotation: false);

    internal static void Lock(bool allowCameraRotation)
    {
        bool wasLocked = IsLocked;
        count++;
        if (allowCameraRotation) cameraAllowedCount++;
        if (!wasLocked)
        {
            OnLockChanged?.Invoke(true);
        }
    }

    // 잠금이 없는데 호출해도 오류 없이 0을 유지한다.
    public static void Unlock() => Unlock(allowCameraRotation: false);

    internal static void Unlock(bool allowCameraRotation)
    {
        if (allowCameraRotation ? cameraAllowedCount == 0 : !IsCameraLocked) return;
        if (allowCameraRotation) cameraAllowedCount--;
        count--;
        if (count == 0)
        {
            OnLockChanged?.Invoke(false);
        }
    }

    // 도메인 리로드를 끈 설정에서도 Play마다 깨끗하게 시작한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        count = 0;
        cameraAllowedCount = 0;
        OnLockChanged = null;
    }
}
