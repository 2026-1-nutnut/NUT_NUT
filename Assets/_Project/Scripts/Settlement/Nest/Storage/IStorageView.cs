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

    event Action<int> StorageItemClicked; // 창고 물건 좌클릭(index: ShowStorage 목록 순서)
    event Action<int> BagItemClicked;     // 가방 물건 좌클릭(index: ShowBag 목록 순서)
    event Action CloseClicked;            // [닫기]
}
