using UnityEngine;

// 창고에 놓인 물건 하나. origin은 물건이 차지하는 왼쪽 위 칸(열 x, 행 y)이다.
public struct StoredItem
{
    public ItemData item;
    public Vector2Int origin;

    public StoredItem(ItemData item, Vector2Int origin)
    {
        this.item = item;
        this.origin = origin;
    }
}
