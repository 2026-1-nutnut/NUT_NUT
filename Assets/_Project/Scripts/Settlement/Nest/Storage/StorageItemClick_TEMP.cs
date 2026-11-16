using System;
using UnityEngine;
using UnityEngine.EventSystems;

// TEMP: StorageView_TEMP의 물건 사각형 클릭(어느 버튼인지)과 드래그 이벤트만 전달한다.
// 짧은 누름(드래그 임계값을 넘지 않음)만 클릭이다. EventSystem은 같은 물건 위에서 누르고 떼면 드래그한 뒤에도
// 클릭을 보내므로, 드래그 중(eventData.dragging)에 온 클릭은 무시한다.
public class StorageItemClick_TEMP : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public event Action<PointerEventData.InputButton> Clicked;
    public event Action<PointerEventData> DragBegan;
    public event Action<PointerEventData> Dragged;
    public event Action<PointerEventData> DragEnded;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.dragging)
        {
            return;
        }

        Clicked?.Invoke(eventData.button);
    }

    public void OnBeginDrag(PointerEventData eventData) => DragBegan?.Invoke(eventData);

    public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData);

    public void OnEndDrag(PointerEventData eventData) => DragEnded?.Invoke(eventData);
}
