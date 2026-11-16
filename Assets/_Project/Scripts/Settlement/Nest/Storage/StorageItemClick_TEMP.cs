using System;
using UnityEngine;
using UnityEngine.EventSystems;

// TEMP: StorageView_TEMP의 물건 사각형 클릭(어느 버튼인지)만 전달한다.
public class StorageItemClick_TEMP : MonoBehaviour, IPointerClickHandler
{
    public event Action<PointerEventData.InputButton> Clicked;

    public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke(eventData.button);
}
