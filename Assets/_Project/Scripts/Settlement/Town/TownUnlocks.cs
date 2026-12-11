using System;
using UnityEngine;

// 마을 기능 해금 상태. 지금은 낚시와 나무 털기(도토리)를 햄스터와 처음 이야기하면 함께 연다.
public static class TownUnlocks
{
    public static bool FishingAndTrees { get; private set; }

    // 대화나 게임 불러오기로 해금 상태가 바뀌면 발생한다.
    public static event Action Changed;

    public static void UnlockFishingAndTrees()
    {
        if (FishingAndTrees) return;
        RestoreProgress(true);
        Debug.Log("[TownUnlocks] 낚시와 나무 털기를 열었습니다.");
    }

    internal static void ResetProgress() => RestoreProgress(false);

    internal static void RestoreProgress(bool unlocked)
    {
        if (FishingAndTrees == unlocked) return;
        FishingAndTrees = unlocked;
        Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        FishingAndTrees = false;
        Changed = null;
    }
}
