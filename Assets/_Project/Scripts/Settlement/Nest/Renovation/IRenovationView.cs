using System;
using System.Collections.Generic;
using UnityEngine;

// 행의 재료 한 항목(예: "나사 1/3"). lacking이면 뷰가 붉은색으로 표시한다.
public struct RenovationMaterialText
{
    public string text;
    public bool lacking;
}

// 개조 목록 한 행에 표시할 내용. 문구는 RenovationController가 만들고 뷰는 그대로 보여준다.
public struct RenovationRowData
{
    public string name;           // 업그레이드 이름
    public string levelText;      // "Lv n / max"
    public bool maxed;            // 최대 레벨: 비용 대신 "최대 레벨", 행 전체 회색
    public string acornText;      // "도토리 n"
    public bool acornLacking;     // 내 도토리보다 비싸면 붉은색
    public RenovationMaterialText[] materials;
    public Sprite icon;           // 왼쪽 안내 아이콘. 없으면 뷰가 임시 색 사각형을 쓴다
    public string description;    // 왼쪽 안내 설명
}

// 개조 로직(RenovationController)이 표시를 부르는 인터페이스와 사용자 입력 이벤트.
// 표시 구현(RenovationView_TEMP 등)은 이것만 지키면 교체할 수 있다.
public interface IRenovationView
{
    void SetOpen(bool open);
    void ShowAcorns(int acorns);
    void ShowRows(IReadOnlyList<RenovationRowData> rows);
    // 왼쪽 안내의 대사 줄. 비어 있으면 숨긴다. 마우스가 행을 벗어나면 뷰가 지운다.
    void ShowDialogue(string line);

    event Action<int> PurchaseClicked;  // 행 좌클릭(1회 구매 시도)
    event Action CloseClicked;          // [닫기]
}
