using System;
using System.Collections.Generic;
using UnityEngine;

// 창고 그리드. 화면과 컨트롤러는 이 인터페이스만 쓴다(나중에 다른 그리드 구현으로 갈아 끼울 수 있게).
// 물건은 ItemData.iconSize만큼 칸을 차지하고 회전하지 않는다. 같은 아이템은 StorageStackRule.Limit개까지 한 칸(뭉치)에 겹친다.
public interface IStorageContainer
{
    int Columns { get; }
    int Rows { get; }
    IReadOnlyList<StoredItem> Items { get; }

    // 범위 안이고 물건이 차지하는 칸이 모두 비어 있으면 true.
    bool CanPlace(ItemData item, Vector2Int origin, bool rotated = false);

    // 같은 아이템이고 여유 있는 첫 뭉치(왼쪽 위부터 가로로 훑음)에 1개 합친다. 없으면 처음 들어가는 자리에 새 뭉치.
    bool CanAdd(ItemData item);
    bool TryAdd(ItemData item);

    // 지정한 칸(왼쪽 위)에 count개를 놓는다. 그 칸에 같은 아이템 뭉치가 있으면 여유만큼 합친다.
    // 비어 있고 들어가면 새 뭉치(min(count, 한도)). 다른 물건과 겹치거나 범위 밖이면 0.
    // 실제로 놓은 개수를 돌려준다. 하나라도 놓으면 OnChanged가 한 번 발생한다.
    // rotated면 90도 돌려 놓는다(새 뭉치일 때만 의미가 있다).
    int TryPlace(ItemData item, int count, Vector2Int origin, bool rotated = false);

    // 그 칸을 차지한 뭉치에서 최대 amount개를 꺼내고 꺼낸 개수를 돌려준다(0이 되면 뭉치가 사라진다).
    int RemoveAt(Vector2Int cell, int amount);

    // 같은 ItemData 1개를 꺼낸다(위쪽·왼쪽 뭉치 우선).
    bool Remove(ItemData item);

    // fromCell을 차지한 뭉치를 toOrigin(왼쪽 위 칸)으로 옮기거나 합칠 수 있으면 true.
    // 검사할 때 그 뭉치 자신이 차지한 칸은 빈 칸으로 본다(자기 자신과 겹치는 이동 가능).
    bool CanMove(Vector2Int fromCell, Vector2Int toOrigin);
    bool CanMove(Vector2Int fromCell, Vector2Int toOrigin, bool rotated);

    // 뭉치 전체를 옮긴다. toOrigin에 같은 아이템 뭉치가 있으면 min(count, 여유)만 합치고 나머지는 원래 칸에 남긴다.
    // 성공하면 OnChanged가 한 번 발생한다. 실패하면 아무것도 바뀌지 않고 이벤트도 없다.
    // 같은 위치로 옮기면 true를 돌려주되 변경으로 취급하지 않는다(이벤트 없음).
    // rotated를 주면 그 방향으로 놓는다(같은 칸에서 돌리기만 해도 된다). 주지 않으면 지금 방향 그대로.
    bool TryMove(Vector2Int fromCell, Vector2Int toOrigin);
    bool TryMove(Vector2Int fromCell, Vector2Int toOrigin, bool rotated);

    // 성공한 변경 뒤에만 발생한다.
    event Action OnChanged;
}
