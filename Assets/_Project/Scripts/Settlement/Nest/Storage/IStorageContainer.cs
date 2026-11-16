using System;
using System.Collections.Generic;
using UnityEngine;

// 창고 그리드. 화면과 컨트롤러는 이 인터페이스만 쓴다(나중에 다른 그리드 구현으로 갈아 끼울 수 있게).
// 물건은 ItemData.iconSize만큼 칸을 차지하고 회전하지 않는다.
public interface IStorageContainer
{
    int Columns { get; }
    int Rows { get; }
    IReadOnlyList<StoredItem> Items { get; }

    // 범위 안이고 물건이 차지하는 칸이 모두 비어 있으면 true.
    bool CanPlace(ItemData item, Vector2Int origin);

    // 왼쪽 위부터 가로로 훑어 처음 들어가는 자리에 자동 배치.
    bool CanAdd(ItemData item);
    bool TryAdd(ItemData item);

    // 지정한 칸(왼쪽 위)에 배치.
    bool TryPlace(ItemData item, Vector2Int origin);

    // 그 칸을 차지한 물건 하나를 꺼낸다(물건의 어느 칸이든 가능).
    bool RemoveAt(Vector2Int cell);

    // 같은 ItemData 하나를 꺼낸다(위쪽·왼쪽 우선).
    bool Remove(ItemData item);

    // 성공한 변경 뒤에만 발생한다.
    event Action OnChanged;
}
