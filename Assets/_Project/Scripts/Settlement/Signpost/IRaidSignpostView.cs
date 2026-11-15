using System;
using System.Collections.Generic;

// 이정표 목록 한 줄. 문구는 RaidSignpostController가 만들고 뷰는 그대로 보여준다.
// 잠긴 구역은 name/difficultyText/profitText가 비어 있고 lockedText만 쓴다.
public struct RaidZoneRowData
{
    public bool locked;
    public string name;
    public string difficultyText; // 예: 난이도 쉬움
    public string profitText;     // 예: 수익 낮음
    public string lockedText;     // 예: 잠금
}

// 이정표 로직(RaidSignpostController)이 표시를 부르는 인터페이스와 사용자 입력 이벤트.
// 표시 구현(RaidSignpostView_TEMP 등)은 이것만 지키면 교체할 수 있다.
public interface IRaidSignpostView
{
    void SetOpen(bool open);
    void ShowZones(IReadOnlyList<RaidZoneRowData> rows);
    // index -1이면 선택 없음.
    void ShowSelection(int index);
    void SetDepartInteractable(bool interactable);

    event Action<int> ZoneClicked;  // 해금된 줄만 발생한다
    event Action DepartClicked;     // [출발]
    event Action CloseClicked;      // [닫기]
}
