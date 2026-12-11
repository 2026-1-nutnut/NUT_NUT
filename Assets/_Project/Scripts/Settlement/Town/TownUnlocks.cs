using System;
using UnityEngine;

// 마을 기능 해금 상태. 지금은 낚시와 나무 털기(도토리)를 햄스터와 처음 이야기하면 함께 연다.
// 실행 중에만 유지하고 Play마다 비워진다(저장 파일에는 아직 넣지 않았다).
public static class TownUnlocks
{
    public static bool FishingAndTrees { get; private set; }

    // 해금될 때 한 번 발생한다.
    public static event Action Changed;

    public static void UnlockFishingAndTrees()
    {
        if (FishingAndTrees)
        {
            return;
        }

        FishingAndTrees = true;
        Debug.Log("[TownUnlocks] 낚시와 나무 털기를 열었습니다.");
        Changed?.Invoke();
    }

    internal static void ResetProgress()
    {
        if (!FishingAndTrees) return;
        FishingAndTrees = false;
        Changed?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        FishingAndTrees = false;
        Changed = null;
    }
}
