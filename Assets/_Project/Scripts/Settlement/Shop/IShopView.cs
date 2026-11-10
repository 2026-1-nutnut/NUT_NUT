using System;
using System.Collections.Generic;
using UnityEngine;

public enum ShopCategory
{
    Sell, // [매입]: 플레이어가 상점에 판다
    Buy   // [구입]: 플레이어가 상점에서 산다
}

// 구매가의 원가 대비 증감 방향.
public enum ShopPriceChange
{
    Same,
    Up,
    Down
}

// 목록 한 행에 표시할 내용. 문구는 ShopController가 만들고 뷰는 그대로 보여준다.
public struct ShopRowData
{
    public string label;        // 이름(+ 개수, [볼주머니] 접두)
    public string priceText;    // 가격 문구
    public string changeText;   // 구입 행: ▲n% / ▼n% / －
    public ShopPriceChange change;
    public string stockText;    // 구입 행: 남은 수량 n / 품절, 매입 행: 판매 불가
    public bool dimmed;         // 회색 표시(판매 불가)
    public bool soldOut;        // 구입 행 품절
    public bool isBuyRow;       // 아이템 이미지와 hover [구매] 버튼을 쓰는 행
    public Sprite icon;         // 없으면 뷰가 임시 색 사각형을 쓴다
}

// 상점 로직(ShopController)이 표시를 부르는 인터페이스와 사용자 입력 이벤트.
// 표시 구현(ShopView_TEMP 등)은 이것만 지키면 교체할 수 있다.
public interface IShopView
{
    void SetOpen(bool open);
    void ShowCategory(ShopCategory category, ShopTab buyTab);
    void ShowRows(IReadOnlyList<ShopRowData> rows);
    // index -1이면 선택 없음. canSell이 false면 [판매] 비활성.
    void ShowSelection(int index, string summary, bool canSell);
    void ShowAcorns(int acorns);
    // trend가 null이면 시세 정보 없음.
    void ShowDay(int day, PriceTrend? trend);
    // 비어 있으면 말풍선을 숨긴다.
    void ShowDialogue(string line);
    // 시스템 메시지(가방 가득 전용). seconds 뒤에 사라진다.
    void ShowToast(string message, float seconds);

    event Action<ShopCategory> CategorySelected;
    event Action<ShopTab> BuyTabSelected;
    event Action<int> RowClicked;       // 행 선택(매입)
    event Action SellClicked;           // [판매]
    event Action<int> BuyClicked;       // 구입 행의 아이템 이미지 또는 hover [구매]
    event Action<int> DayDeltaClicked;  // TEMP Day -/+ (−1 / +1)
    event Action CloseClicked;          // [닫기]
}
