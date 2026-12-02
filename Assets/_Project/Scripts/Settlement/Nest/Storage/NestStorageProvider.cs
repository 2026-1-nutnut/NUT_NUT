using UnityEngine;

// 씬을 넘어 유지되는 둥지 창고. Play마다 SubsystemRegistration에서 비워진다(NestStateProvider와 같은 방식).
// 다른 그리드 구현으로 바꿀 때는 Current가 만드는 대상만 바꾼다.
public static class NestStorageProvider
{
    public const int Columns = 10;
    public const int BaseRows = 5;

    private static NestStorage current;

    public static IStorageContainer Current => Storage;
    internal static void Restore(NestStorage storage) => current = storage;

    private static NestStorage Storage => current ?? (current = new NestStorage(Columns, BaseRows));

    // 창고 확장 효과(누적 추가 행 수)를 반영한다. 행은 늘리기만 한다.
    public static void ApplyExtraRows(int extraRows)
    {
        Storage.SetExtraRows(Mathf.Max(0, extraRows));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        current = null;
    }
}
