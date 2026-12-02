using System;
using System.Collections.Generic;
using UnityEngine;

// 그리드에 그릴 물건 하나. 문구·위치는 StorageController가 만들고 뷰는 그대로 그린다.
public struct StorageViewItem
{
    public string label;
    public Sprite icon;          // 없으면 뷰가 이름이 적힌 임시 색 사각형을 쓴다
    public Vector2Int origin;    // 왼쪽 위 칸
    public Vector2Int size;      // 차지하는 칸 수
    public bool rotated;         // 90도 돌려 놓았다(size는 이미 돌린 크기, 아이콘만 돌려 그린다)
    public int count;            // 뭉친 개수. 2 이상일 때만 오른쪽 아래에 숫자를 그린다(0이면 1로 본다)
}

// 드래그 출발·도착 영역.
public enum StorageArea
{
    None,     // 두 영역 밖
    Storage,  // 창고 그리드
    Bag       // 가방 영역
}

// 창고 로직(StorageController)이 표시를 부르는 인터페이스와 사용자 입력 이벤트.
// 표시 구현(StorageView_TEMP 등)은 이것만 지키면 교체할 수 있다.
public interface IStorageView
{
    void SetOpen(bool open);
    void ShowStorage(int columns, int rows, IReadOnlyList<StorageViewItem> items);
    void ShowBag(int columns, int rows, IReadOnlyList<StorageViewItem> items);
    // 상태 줄. seconds 뒤에 사라진다. 비어 있으면 숨긴다.
    void ShowStatus(string message, float seconds);
    // 진행 중인 드래그를 취소한다(고스트 제거, 원래 모습으로). 드래그가 없으면 아무 일도 없다.
    void CancelDrag();

    event Action<int> StorageItemClicked; // 창고 물건 좌클릭(index: ShowStorage 목록 순서)
    event Action<int> BagItemClicked;     // 가방 물건 좌클릭(index: ShowBag 목록 순서)
    event Action CloseClicked;            // [닫기]

    // 드래그를 놓았을 때(좌클릭 드래그만). from/index: 출발 영역과 그 목록 순서,
    // to: 놓은 영역, origin: 창고에 놓았을 때 고스트 왼쪽 위 모서리에 가장 가까운 창고 칸(범위 밖일 수 있다),
    // rotated: 드래그 중 R로 돌린 최종 방향(창고 물건은 지금 방향에서 시작, 가방 물건은 안 돌린 방향에서 시작).
    event Action<StorageArea, int, StorageArea, Vector2Int, bool> ItemDropped;
}
