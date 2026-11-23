using UnityEngine;

// 창고에 놓인 뭉치 하나. origin은 뭉치가 차지하는 왼쪽 위 칸(열 x, 행 y)이다.
// 뭉쳐도 차지하는 칸은 iconSize 그대로다. count는 1 이상 StorageStackRule.Limit(item) 이하.
public struct StoredItem
{
    public ItemData item;
    public Vector2Int origin;
    public int count;

    public StoredItem(ItemData item, Vector2Int origin, int count = 1)
    {
        this.item = item;
        this.origin = origin;
        this.count = count;
    }
}
