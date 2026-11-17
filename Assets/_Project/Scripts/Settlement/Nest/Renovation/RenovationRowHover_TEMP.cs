using System;
using UnityEngine;
using UnityEngine.EventSystems;

// TEMP: RenovationView_TEMP 목록 행의 마우스 올림/벗어남과 클릭(어느 버튼인지)만 전달한다.
public class RenovationRowHover_TEMP : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public event Action<bool> HoverChanged;
    public event Action<PointerEventData.InputButton> Clicked;

    public void OnPointerEnter(PointerEventData eventData) => HoverChanged?.Invoke(true);

    public void OnPointerExit(PointerEventData eventData) => HoverChanged?.Invoke(false);

    public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke(eventData.button);

    private void OnDisable() => HoverChanged?.Invoke(false);
}
