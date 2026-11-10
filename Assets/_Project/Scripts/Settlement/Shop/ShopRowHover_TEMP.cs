using System;
using UnityEngine;
using UnityEngine.EventSystems;

// TEMP: ShopView_TEMP 목록 행의 마우스 올림/벗어남만 전달한다.
// EventTrigger는 스크롤·드래그 이벤트까지 가로채 ScrollRect 휠 스크롤을 막으므로 쓰지 않는다.
public class ShopRowHover_TEMP : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public event Action<bool> HoverChanged;

    public void OnPointerEnter(PointerEventData eventData) => HoverChanged?.Invoke(true);

    public void OnPointerExit(PointerEventData eventData) => HoverChanged?.Invoke(false);

    private void OnDisable() => HoverChanged?.Invoke(false);
}
