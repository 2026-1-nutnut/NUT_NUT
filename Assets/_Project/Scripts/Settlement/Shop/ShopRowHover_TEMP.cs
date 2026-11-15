using System;
using UnityEngine;
using UnityEngine.EventSystems;

// TEMP: ShopView_TEMP 목록 행의 마우스 올림/벗어남과 클릭(어느 버튼인지)만 전달한다.
// EventTrigger는 스크롤·드래그 이벤트까지 가로채 ScrollRect 휠 스크롤을 막으므로 쓰지 않는다.
// 여기서는 IPointerEnter/Exit/Click만 구현하므로 휠·드래그는 그대로 부모 ScrollRect로 간다.
public class ShopRowHover_TEMP : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public event Action<bool> HoverChanged;
    public event Action<PointerEventData.InputButton> Clicked;

    public void OnPointerEnter(PointerEventData eventData) => HoverChanged?.Invoke(true);

    public void OnPointerExit(PointerEventData eventData) => HoverChanged?.Invoke(false);

    public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke(eventData.button);

    private void OnDisable() => HoverChanged?.Invoke(false);
}
