using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 카지노 출입(문 '들어가기' / 안쪽 '나가기') 암전 연출: 어두워짐 → 순간 이동·음악·카메라 → 페이드 인.
// 연출 동안 TownInputLock을 건다. 화면 전체 검은 이미지는 처음 쓸 때 만든다.
public sealed partial class TownCardHall
{
    private const float DoorFadeOutSeconds = 0.35f;
    private const float DoorBlackSeconds = 0.15f;
    private const float DoorFadeInSeconds = 0.6f;

    private Image doorFade;
    private Coroutine doorRoutine;
    private bool doorLocked;

    // 카지노 건물 안에 있는지(낙엽 등 바깥 연출이 참고한다).
    public bool IsPlayerInside => inside;

    private void StartDoorTransition(bool enter)
    {
        if (doorRoutine != null)
        {
            return;
        }

        doorRoutine = StartCoroutine(DoorTransition(enter));
    }

    private IEnumerator DoorTransition(bool enter)
    {
        doorLocked = true;
        TownInputLock.Lock();
        EnsureDoorFade();

        yield return FadeDoor(0f, 1f, DoorFadeOutSeconds);

        inside = enter;
        var target = inside ? foyer : street;
        var controller = player.GetComponent<CharacterController>();
        float pivotHeight = player.transform.position.y - controller.bounds.min.y;
        player.Teleport(target.position + Vector3.up * pivotHeight, target.rotation);
        if (inside) StartInteriorMusic(); else StopInteriorMusic();
        // 잠금 중에도 3인칭 카메라를 새 위치 뒤로 다시 잡아 둔다(밝아질 때 튀지 않게).
        Camera.main?.GetComponent<TownThirdPersonCameraLink_TEMP>()?.SnapBehindTarget();

        float wait = 0f;
        while (wait < DoorBlackSeconds)
        {
            yield return null;
            wait += Time.unscaledDeltaTime;
        }

        yield return FadeDoor(1f, 0f, DoorFadeInSeconds);
        EndDoorTransition();
    }

    private void EndDoorTransition()
    {
        doorRoutine = null;
        SetDoorFade(0f);
        if (doorLocked)
        {
            doorLocked = false;
            TownInputLock.Unlock();
        }
    }

    // OnDisable에서 부른다: 연출 중에 꺼지면 화면과 잠금을 되돌린다.
    private void CancelDoorTransition()
    {
        if (doorRoutine != null)
        {
            StopCoroutine(doorRoutine);
        }

        EndDoorTransition();
    }

    private IEnumerator FadeDoor(float from, float to, float seconds)
    {
        float elapsed = 0f;
        SetDoorFade(from);
        while (elapsed < seconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            SetDoorFade(Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / seconds)));
        }

        SetDoorFade(to);
    }

    private void SetDoorFade(float alpha)
    {
        if (doorFade == null)
        {
            return;
        }

        doorFade.color = new Color(0f, 0f, 0f, alpha);
        doorFade.enabled = alpha > 0f;
    }

    private void EnsureDoorFade()
    {
        if (doorFade != null)
        {
            return;
        }

        var canvasObject = new GameObject("CardHallDoorFade", typeof(Canvas));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        doorFade = new GameObject("Fade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        doorFade.transform.SetParent(canvasObject.transform, false);
        var rect = doorFade.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        doorFade.raycastTarget = false;
        SetDoorFade(0f);
    }
}
