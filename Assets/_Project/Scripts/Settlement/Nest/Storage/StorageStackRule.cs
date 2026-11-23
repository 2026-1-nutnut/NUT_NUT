using UnityEngine;

// 창고·가방 표시의 뭉치기 규칙(한도와 대상) 한 곳.
// 총명 GridInventory.StackLimit과 같은 값이다. 총명님이 규칙을 ItemData 필드 등으로 옮기면 이 파일만 고친다.
// 한도 5와 아이템 id 목록은 여기에만 둔다(다른 파일에 적지 않는다).
public static class StorageStackRule
{
    private const int StackSize = 5;

    // 한 칸에 겹칠 수 있는 최대 개수. 뭉치지 않는 아이템은 1.
    public static int Limit(ItemData item)
    {
        return item != null && item.iconSize == Vector2Int.one && IsStackable(item.id) ? StackSize : 1;
    }

    private static bool IsStackable(string id)
    {
        return id == "cotton" || id == "nail" || id == "screw";
    }
}
