using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 둥지 침대 취침. InteractPoint_Bed의 E → 확인 팝업("잘까요?" [자기] [취소]) → 암전 → OnSleepRequested
// → 둥지 NestSpawn으로 이동 → 암전 해제. 팝업이 뜬 순간부터 끝날 때까지 TownInputLock을 한 번 건다.
// 날짜 진행은 OnSleepRequested를 받는 TownDayFlow가 GameManager.RequestSleep()으로 한다.
// 팝업·암전은 SleepCanvas_TEMP의 UGUI 기본 요소다(이 스크립트가 취침 팝업 스크립트).
// 암전 중에는 밤사이 이벤트(NightStorageTheft)를 굴리고, 일어나면 그 연출이 끝날 때까지 화면을 검게 둔다.
// 기상: 문 쪽(wakeFaceTarget)을 보고 서서 천천히 밝아진 뒤, 대사가 있으면(평소 아침 / 도난당한 아침) 보여 주고 잠금을 푼다.
// 아침에는 침대에서 다람쥐 독백만 표시한다.
public class NestSleepController : MonoBehaviour
{
    private enum State
    {
        Idle,
        Confirm,
        Thought,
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

    [Header("아침(MorningNest) 대사")]
    [SerializeField] private string notSleepyMessage = "지금은 별로 졸리지 않은걸..";

    [Header("암전")]
    [Tooltip("화면 전체 검은 이미지. raycastTarget은 꺼 둔다(투명할 때 입력을 막지 않음).")]
    [SerializeField] private Image fadeImage;
    [SerializeField, Min(0f)] private float fadeOutSeconds = 0.4f;
    [SerializeField, Min(0f)] private float holdSeconds = 0.3f;
    [Tooltip("기상할 때 검은 화면에서 밝아지는 시간(페이드 인).")]
    [SerializeField, Min(0f)] private float fadeInSeconds = 2f;

    [Header("기상")]
    [Tooltip("일어났을 때 바라볼 곳(둥지 문). 비워 두면 NestSpawn 방향 그대로.")]
    [SerializeField] private Transform wakeFaceTarget;
    [Tooltip("켜면 침대 상호작용 범위 바로 바깥(침대 지점에서 wakeFaceTarget 쪽)에서 일어난다. 끄면 NestSpawn 위치.")]
    [SerializeField] private bool wakeOutsideBedRange = true;
    [Tooltip("침대 상호작용 반경 바깥으로 더 떨어질 거리(m).")]
    [SerializeField, Min(0f)] private float wakeBedRangeMargin = 0.2f;
    [Tooltip("켜면 일어났을 때 3인칭 카메라가 다람쥐 앞에서 다람쥐를 바라본다. 끄면 등 뒤.")]
    [SerializeField] private bool wakeCameraInFront = true;
    [SerializeField] private string wakeSpeaker = "다람쥐";
    [Tooltip("평소 아침 대사. 비워 두면 대사 없이 바로 움직일 수 있다.")]
    [SerializeField, TextArea] private string[] wakeLines = { };
    [Tooltip("밤사이 창고를 털린 아침 대사. 없어진 물품은 창고와 상호작용할 때 말한다(NightStorageTheft).")]
    [SerializeField, TextArea] private string[] theftWakeLines =
    {
        "...꿈자리가 좀 뒤숭숭했는데"
    };

    [Header("밤사이 이벤트")]
    [Tooltip("암전 중에 굴리는 창고 도난 이벤트. 일어나면 암전이 그만큼 길어진다. 비워 두면 없음.")]
    [SerializeField] private NightStorageTheft nightTheft;

    private State state = State.Idle;
    private bool holdsLock;
    private Coroutine sleepRoutine;
    private int thoughtClosedFrame = -1;
    private TownDialogueBox wakeBox;

    // 암전이 끝까지 진행된 뒤(화면이 검을 때) 한 번 발생한다.
    public event Action OnSleepRequested;

    public bool IsBusy => state != State.Idle;

    public void OpenConfirm()
    {
        if (state != State.Idle || Time.frameCount == thoughtClosedFrame)
        {
            return;
        }

        AcquireLock();
        if (IsMorning())
        {
            state = State.Thought;
            sleepRoutine = StartCoroutine(BedThought());
            return;
        }

        state = State.Confirm;
        if (messageText != null) messageText.text = message;
        if (sleepButton != null) sleepButton.gameObject.SetActive(true);
        SetPopup(true);
    }

    private IEnumerator BedThought()
    {
        if (EnsureThoughtBox()) yield return wakeBox.Monologue(wakeSpeaker, notSleepyMessage);
        if (wakeBox != null) wakeBox.HideAll();
        thoughtClosedFrame = Time.frameCount;
        state = State.Idle;
        sleepRoutine = null;
        ReleaseLock();
    }

    // GameManager가 없으면(이론상 없음) 예전처럼 잘 수 있게 둔다.
    private static bool IsMorning()
    {
        GameManager manager = GameManager.Instance;
        return manager != null && manager.CurrentPhase == DayPhase.MorningNest;
    }

    public void Cancel()
    {
        if (state == State.Thought)
        {
            if (sleepRoutine != null) StopCoroutine(sleepRoutine);
            sleepRoutine = null;
            wakeBox?.HideAll();
            thoughtClosedFrame = Time.frameCount;
        }
        else if (state != State.Confirm)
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

    private void StyleConfirmPopup()
    {
        GamePanelStyle style = GamePanelStyle.Current;
        if (style == null || popupRoot == null) return;

        if (popupRoot.TryGetComponent(out Image panel))
            style.Paint(panel, GamePanelStyle.Cream);

        if (messageText != null)
        {
            if (style.Heading != null) messageText.font = style.Heading;
            messageText.color = GamePanelStyle.Ink;
            messageText.alignment = TextAnchor.MiddleCenter;
        }

        StyleChoice(sleepButton, style, GamePanelStyle.Leather, GamePanelStyle.Cream);
        StyleChoice(cancelButton, style, GamePanelStyle.Tan, GamePanelStyle.Ink);
    }

    private static void StyleChoice(Button button, GamePanelStyle style, Color background, Color ink)
    {
        if (button == null) return;
        if (button.targetGraphic is Image image) style.Paint(image, background);
        Text label = button.GetComponentInChildren<Text>(true);
        if (label == null) return;
        if (style.Body != null) label.font = style.Body;
        label.color = ink;
    }

    private void Awake()
    {
        StyleConfirmPopup();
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
        if (wakeBox != null)
        {
            wakeBox.HideAll();
        }

        ReleaseLock();
    }

    private void Update()
    {
        if ((state != State.Confirm && state != State.Thought) || DebugPanel_TEMP.BlocksEscape)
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
        GameManager manager = GameManager.Instance;
        bool nightPassed = manager == null || manager.CurrentPhase == DayPhase.MorningNest;
        if (nestRoom != null)
        {
            PlaceAwake();
        }

        // 화면이 검은 동안 밤사이 이벤트를 굴린다. 일어나면 연출(부스럭 소리, 늘어난 암전)이 끝난 뒤 밝아진다.
        bool robbed = false;
        if (nightTheft != null && nightTheft.TryBegin())
        {
            yield return nightTheft.Play();
            robbed = nightTheft.LastStolen.Count > 0;
        }

        yield return Fade(1f, 0f, fadeInSeconds);

        if (nightPassed)
        {
            yield return SayWakeLines(robbed);
        }

        sleepRoutine = null;
        state = State.Idle;
        ReleaseLock();
    }

    // 기상 위치: 침대 상호작용 반경 바로 바깥(문 쪽), 높이는 NestSpawn 바닥. 방향은 wakeFaceTarget 쪽.
    private void PlaceAwake()
    {
        Transform spawn = nestRoom.NestSpawnPoint;
        Vector3 floor = spawn != null ? spawn.position : nestRoom.transform.position;
        Quaternion rotation = spawn != null ? spawn.rotation : Quaternion.identity;

        if (wakeOutsideBedRange && bedInteractable != null)
        {
            Vector3 center = bedInteractable.transform.position;
            Vector3 away = (wakeFaceTarget != null ? wakeFaceTarget.position : floor) - center;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f)
            {
                Vector3 point = center + away.normalized * (bedInteractable.Radius + wakeBedRangeMargin);
                floor = new Vector3(point.x, floor.y, point.z);
            }
        }

        if (wakeFaceTarget != null)
        {
            Vector3 look = wakeFaceTarget.position - floor;
            look.y = 0f;
            if (look.sqrMagnitude > 0.0001f)
            {
                rotation = Quaternion.LookRotation(look, Vector3.up);
            }
        }

        nestRoom.EnterNestAt(floor, rotation, wakeCameraInFront);
    }

    private bool EnsureThoughtBox()
    {
        if (wakeBox != null) return true;
        Canvas canvas = fadeImage != null ? fadeImage.GetComponentInParent<Canvas>() : null;
        if (canvas == null && popupRoot != null) canvas = popupRoot.GetComponentInParent<Canvas>();
        if (canvas == null) return false;
        wakeBox = TownDialogueBox.Create(canvas.rootCanvas.transform);
        wakeBox.SkipVisible = false;
        return true;
    }

    private IEnumerator SayWakeLines(bool robbed)
    {
        string[] lines = robbed ? theftWakeLines : wakeLines;
        if (lines == null || lines.Length == 0 || !EnsureThoughtBox())
        {
            yield break;
        }

        string items = robbed ? NightStorageTheft.NameList(nightTheft.LastStolen) : string.Empty;
        string particle = NightStorageTheft.SubjectParticle(items);
        foreach (string line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string text = line.Replace("{items}", items).Replace("{이/가}", particle);
            yield return wakeBox.Think(wakeSpeaker, text);
        }

        wakeBox.HideAll();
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
