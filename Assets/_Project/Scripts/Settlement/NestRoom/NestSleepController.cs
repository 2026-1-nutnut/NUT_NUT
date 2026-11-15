using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 둥지 침대 취침. InteractPoint_Bed의 E → 확인 팝업("잘까요?" [자기] [취소]) → 암전 → OnSleepRequested
// → 둥지 NestSpawn으로 이동 → 암전 해제. 팝업이 뜬 순간부터 끝날 때까지 TownInputLock을 한 번 건다.
// 날짜 진행은 OnSleepRequested를 받는 쪽이 한다(지금은 TownDayLoop_TEMP, 통합 단계에서 SM이 GameManager로 연결).
// 팝업·암전은 SleepCanvas_TEMP의 UGUI 기본 요소다(이 스크립트가 취침 팝업 스크립트).
public class NestSleepController : MonoBehaviour
{
    private enum State
    {
        Idle,
        Confirm,
        Sleeping
    }

    [SerializeField] private TownInteractable bedInteractable;
    [Tooltip("기상 시 NestSpawn으로 옮기는 데 쓴다.")]
    [SerializeField] private NestRoomController nestRoom;

    [Header("확인 팝업")]
    [SerializeField] private GameObject popupRoot;
    [SerializeField] private Text messageText;
    [SerializeField] private string message = "잘까요?";
    [SerializeField] private Button sleepButton;
    [SerializeField] private Button cancelButton;

    [Header("암전")]
    [Tooltip("화면 전체 검은 이미지. raycastTarget은 꺼 둔다(투명할 때 입력을 막지 않음).")]
    [SerializeField] private Image fadeImage;
    [SerializeField, Min(0f)] private float fadeOutSeconds = 0.4f;
    [SerializeField, Min(0f)] private float holdSeconds = 0.3f;
    [SerializeField, Min(0f)] private float fadeInSeconds = 0.4f;

    private State state = State.Idle;
    private bool holdsLock;
    private Coroutine sleepRoutine;

    // 암전이 끝까지 진행된 뒤(화면이 검을 때) 한 번 발생한다.
    public event Action OnSleepRequested;

    public bool IsBusy => state != State.Idle;

    public void OpenConfirm()
    {
        if (state != State.Idle)
        {
            return;
        }

        state = State.Confirm;
        AcquireLock();
        if (messageText != null)
        {
            messageText.text = message;
        }

        SetPopup(true);
    }

    public void Cancel()
    {
        if (state != State.Confirm)
        {
            return;
        }

        state = State.Idle;
        SetPopup(false);
        ReleaseLock();
    }

    public void ConfirmSleep()
    {
        if (state != State.Confirm)
        {
            return;
        }

        state = State.Sleeping;
        SetPopup(false);
        sleepRoutine = StartCoroutine(SleepSequence());
    }

    private void Awake()
    {
        SetPopup(false);
        SetFade(0f);
        if (fadeImage != null)
        {
            fadeImage.raycastTarget = false;
        }

        if (sleepButton != null)
        {
            sleepButton.onClick.AddListener(ConfirmSleep);
        }

        if (cancelButton != null)
        {
            cancelButton.onClick.AddListener(Cancel);
        }
    }

    private void OnEnable()
    {
        if (bedInteractable != null)
        {
            bedInteractable.OnInteracted += HandleBedInteracted;
        }
    }

    private void OnDisable()
    {
        if (bedInteractable != null)
        {
            bedInteractable.OnInteracted -= HandleBedInteracted;
        }

        // 진행 중에 꺼지면 화면과 잠금을 원래대로 돌린다.
        if (sleepRoutine != null)
        {
            StopCoroutine(sleepRoutine);
            sleepRoutine = null;
        }

        state = State.Idle;
        SetPopup(false);
        SetFade(0f);
        ReleaseLock();
    }

    private void Update()
    {
        if (state != State.Confirm || DebugPanel_TEMP.BlocksEscape)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cancel();
        }
    }

    private void HandleBedInteracted(TownInteractable _) => OpenConfirm();

    private IEnumerator SleepSequence()
    {
        yield return Fade(0f, 1f, fadeOutSeconds);
        yield return Wait(holdSeconds);

        Debug.Log("[NestSleep] OnSleepRequested", this);
        OnSleepRequested?.Invoke();
        if (nestRoom != null)
        {
            nestRoom.EnterNest();
        }

        yield return Fade(1f, 0f, fadeInSeconds);

        sleepRoutine = null;
        state = State.Idle;
        ReleaseLock();
    }

    private IEnumerator Fade(float from, float to, float seconds)
    {
        float elapsed = 0f;
        SetFade(from);
        while (elapsed < seconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            SetFade(Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / seconds)));
        }

        SetFade(to);
    }

    private static IEnumerator Wait(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
    }

    private void SetPopup(bool open)
    {
        if (popupRoot != null)
        {
            popupRoot.SetActive(open);
        }
    }

    private void SetFade(float alpha)
    {
        if (fadeImage == null)
        {
            return;
        }

        Color color = fadeImage.color;
        color.a = alpha;
        fadeImage.color = color;
        // 완전히 투명하면 그리지도 않는다.
        fadeImage.enabled = alpha > 0f;
    }

    private void AcquireLock()
    {
        if (holdsLock)
        {
            return;
        }

        holdsLock = true;
        TownInputLock.Lock();
    }

    private void ReleaseLock()
    {
        if (!holdsLock)
        {
            return;
        }

        holdsLock = false;
        TownInputLock.Unlock();
    }
}
