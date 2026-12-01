using UnityEngine;

// 씬을 넘어 유지되는 둥지 상태. Play 마다 SubsystemRegistration 에서 초기화된다.
public static class NestStateProvider
{
    private static NestState current;

    public static NestState Current => current ?? (current = new NestState());
    internal static void Restore(NestState state) => current = state;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        current = null;
    }
}
