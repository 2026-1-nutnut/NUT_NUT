using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 첫날 튜토리얼 1단계: 비버에게 길 묻기 → 청설모 계약 대화.
// 시작: TownIntroCutscene.Finished 직후(Skip해도 같음). 같은 실행 중 끝냈으면 다시 시작하지 않는다.
// 진행 중:
//   - 마을 조명은 약탈 후 귀환 때의 밤(TownLighting.Apply(EveningSort))으로 둔다. GameManager 단계는 바꾸지 않는다.
//   - 둥지·표지판·상점 상호작용(프롬프트 포함)과 청설모의 RentTalk_TEMP를 끈다.
//   - 1단계(직접 조작): 비버 튜토리얼 지점에서 한 줄 대사 → 청설모 머리 위 느낌표. 청설모는 처음부터 말을 걸 수 있다.
//   - 2단계(카메라 고정): 플레이어를 PlayerTalkPoint로 옮겨 청설모를 보게 하고, 카메라를 LandlordCamPoint에 고정한 채
//     대화(앞 대사 → 선택지 → 뒤 대사). Skip이면 남은 대사를 건너뛰고 계약 완료로 끝낸다.
// 끝: RestoreTownInteractions()로 막아 둔 것·조명·입력·카메라를 되돌리고 LandlordContractFinished를 알린다.
//     다음 단계(#3-2 집 소개 등)를 붙일 때는 RestoreTownInteractions 호출 시점을 그 끝으로 옮긴다.
// 카메라 고정은 TownInputLock을 잡아 ThirdPersonCamera를 멈추게 한 뒤(TownThirdPersonCameraLink_TEMP) 카메라 위치를 덮어쓴다.
// ThirdPersonCamera의 LateUpdate보다 늦게 돌도록 실행 순서를 늦춘다.
[DefaultExecutionOrder(1000)]
public class TownTutorialDay1 : MonoBehaviour
{
    [Header("시작")]
    [SerializeField] private TownIntroCutscene intro;
    [Tooltip("디버그: 인트로 없이 바로 1단계부터 시작한다(인트로는 재생하지 않는다).")]
    [SerializeField] private bool startWithoutIntro;

    [Header("대사")]
    [SerializeField] private TutorialDialogueSet landlordDialogue;
    [SerializeField] private string beaverSpeaker = "비버";
    [Tooltip("비버 대사. 한 칸이 한 번 넘기는 한 줄이다.")]
    [SerializeField, TextArea(1, 4)] private string[] beaverLines =
    {
        "청설모? 또 세입자 구한대애~?",
        "저기 큰 나무 왼쪽에 있어."
    };
    [SerializeField, Min(1f)] private float charactersPerSecond = 30f;

    [Header("상호작용 지점")]
    [Tooltip("튜토리얼 동안만 켜는 비버 대화 지점.")]
    [SerializeField] private TownInteractable beaverTalkPoint;
    [Tooltip("청설모 대화 지점(RedSquirrel/InteractPoint_Talk). 처음부터 말을 걸 수 있다.")]
    [SerializeField] private TownInteractable landlordTalkPoint;
    [Tooltip("튜토리얼 동안 끄는 지점(둥지·표지판·상점). 끝나면 원래 상태로 되돌린다.")]
    [SerializeField] private TownInteractable[] blockedPoints = new TownInteractable[0];
    [Tooltip("튜토리얼 동안 끄는 컴포넌트(청설모 RentTalk_TEMP 등). 끝나면 원래 상태로 되돌린다.")]
    [SerializeField] private Behaviour[] blockedBehaviours = new Behaviour[0];

    [Header("청설모 느낌표")]
    [Tooltip("느낌표를 띄울 기준(청설모 모델). 이 위치에서 높이만큼 위에 뜬다.")]
    [SerializeField] private Transform markAnchor;
    [Tooltip("느낌표 중심 높이(기준 위치에서 위로, m). 청설모 키(약 1.8m)보다 위로 둔다.")]
    [SerializeField] private float markHeight = 2.5f;
    [SerializeField, Min(0f)] private float markBobAmplitude = 0.12f;
    [SerializeField, Min(0f)] private float markBobSpeed = 2.4f;
    [Tooltip("느낌표 높이를 청설모 키의 몇 배로 할지(0.5 = 절반). 청설모 키는 모델 렌더러 크기로 잰다.")]
    [SerializeField, Range(0.1f, 1.5f)] private float markSizeRatio = 0.5f;
    [SerializeField] private Color markColor = new Color32(255, 221, 0, 255);
    [Tooltip("켜면 비버와 대화하기 전, 처음부터 느낌표를 띄운다.")]
    [SerializeField] private bool showMarkFromStart = true;

    [Header("2단계: 카메라 고정 대화")]
    [SerializeField] private TownPlayerTemp player;
    [Tooltip("플레이어가 설 위치(바닥 높이). 청설모를 바라보게 돌린다.")]
    [SerializeField] private Transform playerTalkPoint;
    [Tooltip("대화 동안 메인 카메라를 고정할 위치·회전.")]
    [SerializeField] private Transform landlordCamPoint;
    [Tooltip("플레이어가 바라볼 대상(청설모 모델). 비어 있으면 markAnchor를 쓴다.")]
    [SerializeField] private Transform landlordLookTarget;
    [Tooltip("지점(바닥) 위로 플레이어 중심을 올리는 높이. TownDayFlow.standHeight와 같은 값.")]
    [SerializeField] private float standHeight = 1.05f;
    [Tooltip("카메라 전환 때 짧게 어두워지는 시간(초, 나갈 때·들어올 때 각각). 0이면 바로 바뀐다.")]
    [SerializeField, Min(0f)] private float cutFadeSeconds = 0.15f;
    [Tooltip("대화를 시작할 때 카메라가 현재 시점에서 LandlordCamPoint까지 부드럽게 이동하는 시간(초).")]
    [SerializeField, Min(0f)] private float cameraMoveSeconds = 1.2f;
    [Tooltip("켜면 대화를 시작할 때 다람쥐가 PlayerTalkPoint까지 걸어가서 청설모 쪽으로 돈다. 끄면 말을 건 자리에 그대로 둔다.")]
    [SerializeField] private bool movePlayerIntoTalk = true;
    [Tooltip("대화 위치까지 걸어가는 속도(m/s). 걷기 애니메이션 발걸음에 맞춰 조절한다.")]
    [SerializeField, Min(0.1f)] private float playerWalkSpeed = 3f;
    [Tooltip("도착한 뒤 청설모 쪽으로 도는 시간(초).")]
    [SerializeField, Min(0f)] private float playerTurnSeconds = 0.3f;
    [Tooltip("다람쥐 모델의 Animator(파라미터 IsMoving). 비어 있으면 player 아래에서 찾는다.")]
    [SerializeField] private Animator playerAnimator;

    [Header("조명·UI")]
    [Tooltip("비어 있으면 씬에서 찾는다.")]
    [SerializeField] private TownLighting townLighting;
    [Tooltip("마을 UI(~500)보다 위, 인트로(1000)보다 아래.")]
    [SerializeField] private int sortingOrder = 900;
    [Tooltip("끝난 뒤 점프를 막는 시간(초).")]
    [SerializeField, Min(0f)] private float jumpBlockAfterTalk = 0.5f;

    // 청설모 계약 대화가 끝났을 때(Skip 포함) 한 번 발생한다. 다음 튜토리얼 단계(#3-2)가 여기에 붙는다.
    public event Action LandlordContractFinished;

    public bool IsRunning { get; private set; }

    private static bool completedThisRun;

    private readonly List<bool> blockedPointStates = new List<bool>();
    private readonly List<bool> blockedBehaviourStates = new List<bool>();
    private bool interactionsBlocked;
    private bool beaverPointWasActive;
    private bool holdsLock;
    private bool busy;
    private bool cameraFixed;
    private bool skipRequested;
    private bool talkFinished;
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private bool forceWalkAnimation;
    private float cameraBlend = 1f;
    private Vector3 cameraFromPosition;
    private Quaternion cameraFromRotation = Quaternion.identity;
    private GameManager subscribedManager;

    private GameObject canvasObject;
    private TownDialogueBox box;
    private Image fadeImage;
    private GameObject markObject;
    private Text markText;
    private float markWorldScale = 0.01f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        completedThisRun = false;
    }

    private void Awake()
    {
        // 디버그 시작이면 인트로가 Start에서 재생되지 않게 미리 끈다.
        if (startWithoutIntro && intro != null)
        {
            intro.enabled = false;
        }

        if (townLighting == null)
        {
            townLighting = FindFirstObjectByType<TownLighting>();
        }
    }

    private void OnEnable()
    {
        if (intro != null)
        {
            intro.Finished += HandleIntroFinished;
        }
    }

    private void OnDisable()
    {
        if (intro != null)
        {
            intro.Finished -= HandleIntroFinished;
        }

        StopAllCoroutines();
        busy = false;
        if (IsRunning)
        {
            RestoreTownInteractions();
            IsRunning = false;
        }
    }

    private void OnDestroy()
    {
        if (canvasObject != null)
        {
            Destroy(canvasObject);
        }

        if (markObject != null)
        {
            Destroy(markObject);
        }
    }

    private IEnumerator Start()
    {
        if (completedThisRun)
        {
            yield break;
        }

        if (startWithoutIntro)
        {
            Begin();
            yield break;
        }

        // 인트로가 Start에서 재생을 정한 뒤에 본다. 인트로가 검은 화면인 동안 밤 조명을 미리 깔아 둔다.
        yield return null;
        if (intro != null && intro.IsPlaying && !IsRunning)
        {
            ApplyNightLighting();
        }
    }

    private void HandleIntroFinished()
    {
        if (!completedThisRun && !IsRunning)
        {
            Begin();
        }
    }

    // ---------- 1단계 ----------

    private void Begin()
    {
        IsRunning = true;
        EnsureUi();
        ApplyNightLighting();
        SubscribePhase();
        BlockTownInteractions();

        if (beaverTalkPoint != null)
        {
            beaverPointWasActive = beaverTalkPoint.gameObject.activeSelf;
            beaverTalkPoint.gameObject.SetActive(true);
            beaverTalkPoint.enabled = true;
            beaverTalkPoint.OnInteracted += HandleBeaverInteracted;
        }

        if (landlordTalkPoint != null)
        {
            landlordTalkPoint.OnInteracted += HandleLandlordInteracted;
        }

        SetMarkVisible(showMarkFromStart);
        Debug.Log("[TownTutorialDay1] 1단계 시작: 비버에게 길 묻기 / 청설모에게 말 걸기", this);
    }

    private void HandleBeaverInteracted(TownInteractable _)
    {
        if (!IsRunning || busy)
        {
            return;
        }

        StartCoroutine(BeaverRoutine());
    }

    private IEnumerator BeaverRoutine()
    {
        busy = true;
        AcquireLock();
        box.SkipVisible = false;
        foreach (string line in beaverLines)
        {
            yield return box.Say(beaverSpeaker, line);
        }

        box.HideAll();
        ReleaseLock();
        TownPlayerTemp.BlockJump(jumpBlockAfterTalk);
        SetMarkVisible(true);
        busy = false;
    }

    // ---------- 2단계 ----------

    private void HandleLandlordInteracted(TownInteractable _)
    {
        if (!IsRunning || busy)
        {
            return;
        }

        StartCoroutine(LandlordRoutine());
    }

    private IEnumerator LandlordRoutine()
    {
        busy = true;
        AcquireLock();
        SetMarkVisible(false);

        // 암전 없이 카메라를 대화 시점까지 부드럽게 옮기고, 그동안 다람쥐도 대화 위치로 옮기며 청설모 쪽으로 돌린다.
        yield return MoveIntoTalk();

        skipRequested = false;
        box.SkipVisible = true;
        box.SkipRequested += HandleSkipRequested;
        talkFinished = false;
        Coroutine talk = StartCoroutine(TalkRoutine());
        while (!talkFinished && !skipRequested)
        {
            yield return null;
        }

        if (!talkFinished)
        {
            // Skip: 남은 대사·선택지를 건너뛰고 계약 완료로 끝낸다.
            StopCoroutine(talk);
        }

        box.SkipRequested -= HandleSkipRequested;
        box.HideAll();
        box.SkipVisible = false;

        yield return FadeOverlay(0f, 1f, cutFadeSeconds);
        completedThisRun = true;
        RestoreTownInteractions();
        IsRunning = false;
        yield return FadeOverlay(1f, 0f, cutFadeSeconds);

        busy = false;
        Debug.Log("[TownTutorialDay1] 청설모 계약 완료" + (skipRequested ? " (Skip)" : string.Empty), this);
        LandlordContractFinished?.Invoke();
    }

    private IEnumerator TalkRoutine()
    {
        yield return TalkLines();
        talkFinished = true;
    }

    private IEnumerator TalkLines()
    {
        if (landlordDialogue == null)
        {
            yield break;
        }

        foreach (TutorialDialogueSet.Line line in landlordDialogue.Before)
        {
            yield return box.Say(line.Speaker, line.Text);
        }

        var choices = landlordDialogue.Choices;
        if (choices.Count > 0)
        {
            var labels = new List<string>(choices.Count);
            foreach (TutorialDialogueSet.Choice choice in choices)
            {
                labels.Add(choice.Label);
            }

            int picked = 0;
            yield return box.Choose(labels, index => picked = index);
            Debug.Log($"[TownTutorialDay1] 선택: {labels[picked]}", this);
            foreach (TutorialDialogueSet.Line line in choices[picked].Lines)
            {
                yield return box.Say(line.Speaker, line.Text);
            }
        }

        foreach (TutorialDialogueSet.Line line in landlordDialogue.After)
        {
            yield return box.Say(line.Speaker, line.Text);
        }
    }

    private void HandleSkipRequested()
    {
        skipRequested = true;
    }

    private IEnumerator MoveIntoTalk()
    {
        Camera main = Camera.main;
        if (main != null)
        {
            cameraFromPosition = main.transform.position;
            cameraFromRotation = main.transform.rotation;
        }

        cameraBlend = 0f;
        cameraFixed = true;

        bool movePlayer = movePlayerIntoTalk && player != null && playerTalkPoint != null;
        if (movePlayerIntoTalk && !movePlayer)
        {
            Debug.LogWarning("[TownTutorialDay1] player 또는 Tutorial_PlayerTalkPoint가 연결되지 않았습니다.", this);
        }

        if (!movePlayer)
        {
            for (float elapsed = 0f; elapsed < cameraMoveSeconds; elapsed += Time.deltaTime)
            {
                cameraBlend = Ease(elapsed, cameraMoveSeconds);
                yield return null;
            }

            cameraBlend = 1f;
            yield break;
        }

        // 다람쥐는 걷기 애니메이션으로 대화 위치까지 걸어간 뒤 청설모 쪽으로 돈다. 카메라는 그동안 같이 움직인다.
        Vector3 from = player.transform.position;
        Vector3 to = playerTalkPoint.position + Vector3.up * standHeight;
        Quaternion startRotation = player.transform.rotation;
        Quaternion faceLandlord = TalkFacing();
        Vector3 flat = to - from;
        flat.y = 0f;
        float distance = flat.magnitude;
        Quaternion walkRotation = distance > 0.01f ? Quaternion.LookRotation(flat / distance, Vector3.up) : startRotation;
        float walkSeconds = distance / Mathf.Max(0.1f, playerWalkSpeed);
        float total = Mathf.Max(cameraMoveSeconds, walkSeconds + playerTurnSeconds);

        if (playerAnimator == null)
        {
            playerAnimator = player.GetComponentInChildren<Animator>();
        }

        for (float elapsed = 0f; elapsed < total; elapsed += Time.deltaTime)
        {
            cameraBlend = Ease(elapsed, cameraMoveSeconds);

            if (elapsed < walkSeconds)
            {
                // 걷는 동안: 진행 방향으로 몸을 빠르게 돌리며 일정한 속도로 이동.
                forceWalkAnimation = true;
                float t = elapsed / walkSeconds;
                Quaternion facing = Quaternion.Slerp(startRotation, walkRotation, Mathf.Clamp01(elapsed / 0.15f));
                player.Teleport(Vector3.Lerp(from, to, t), facing);
            }
            else
            {
                // 도착 뒤: 멈춰 서서 청설모 쪽으로 돈다.
                forceWalkAnimation = false;
                float t = Ease(elapsed - walkSeconds, playerTurnSeconds);
                player.Teleport(to, Quaternion.Slerp(walkRotation, faceLandlord, t));
            }

            yield return null;
        }

        forceWalkAnimation = false;
        cameraBlend = 1f;
        player.Teleport(to, faceLandlord);
    }

    private static float Ease(float elapsed, float duration)
    {
        return duration <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
    }

    // 대화 위치에서 청설모를 바라보는 방향.
    private Quaternion TalkFacing()
    {
        Transform look = landlordLookTarget != null ? landlordLookTarget : markAnchor;
        if (look != null)
        {
            Vector3 toward = look.position - playerTalkPoint.position;
            toward.y = 0f;
            if (toward.sqrMagnitude > 0.0001f)
            {
                return Quaternion.LookRotation(toward.normalized, Vector3.up);
            }
        }

        return playerTalkPoint.rotation;
    }

    private void LateUpdate()
    {
        // 순간 이동으로 옮기면 속도가 0이라 TownPlayerControllerLink_TEMP가 IsMoving을 끈다. 걷는 동안은 그 뒤에 다시 켠다.
        if (forceWalkAnimation && playerAnimator != null)
        {
            playerAnimator.SetBool(IsMovingHash, true);
        }

        if (cameraFixed)
        {
            ApplyFixedCamera();
        }

        UpdateMark();
    }

    private void ApplyFixedCamera()
    {
        Camera main = Camera.main;
        if (main != null && landlordCamPoint != null)
        {
            // cameraBlend 0 = 대화 시작 때의 카메라, 1 = LandlordCamPoint.
            main.transform.SetPositionAndRotation(
                Vector3.Lerp(cameraFromPosition, landlordCamPoint.position, cameraBlend),
                Quaternion.Slerp(cameraFromRotation, landlordCamPoint.rotation, cameraBlend));
        }
    }

    // ---------- 막기·되돌리기 ----------

    private void BlockTownInteractions()
    {
        if (interactionsBlocked)
        {
            return;
        }

        interactionsBlocked = true;
        blockedPointStates.Clear();
        foreach (TownInteractable point in blockedPoints)
        {
            blockedPointStates.Add(point != null && point.enabled);
            if (point != null)
            {
                point.enabled = false;
            }
        }

        blockedBehaviourStates.Clear();
        foreach (Behaviour behaviour in blockedBehaviours)
        {
            blockedBehaviourStates.Add(behaviour != null && behaviour.enabled);
            if (behaviour != null)
            {
                behaviour.enabled = false;
            }
        }
    }

    // 튜토리얼 동안 막아 둔 것을 모두 되돌린다: 상호작용 지점·RentTalk, 비버 지점, 느낌표, 조명, 카메라, 입력 잠금.
    // 다음 단계(#3-2 집 소개 등)를 붙이면 이 호출을 그 단계의 끝으로 옮긴다.
    private void RestoreTownInteractions()
    {
        if (interactionsBlocked)
        {
            interactionsBlocked = false;
            for (int i = 0; i < blockedPoints.Length && i < blockedPointStates.Count; i++)
            {
                if (blockedPoints[i] != null)
                {
                    blockedPoints[i].enabled = blockedPointStates[i];
                }
            }

            for (int i = 0; i < blockedBehaviours.Length && i < blockedBehaviourStates.Count; i++)
            {
                if (blockedBehaviours[i] != null)
                {
                    blockedBehaviours[i].enabled = blockedBehaviourStates[i];
                }
            }
        }

        if (beaverTalkPoint != null)
        {
            beaverTalkPoint.OnInteracted -= HandleBeaverInteracted;
            beaverTalkPoint.gameObject.SetActive(beaverPointWasActive);
        }

        if (landlordTalkPoint != null)
        {
            landlordTalkPoint.OnInteracted -= HandleLandlordInteracted;
        }

        SetMarkVisible(false);
        forceWalkAnimation = false;
        if (box != null)
        {
            box.HideAll();
            box.SkipVisible = false;
        }

        UnsubscribePhase();
        GameManager manager = GameManager.Instance;
        if (townLighting != null && manager != null)
        {
            townLighting.Apply(manager.CurrentPhase);
        }

        // 고정 카메라를 풀고, 잠금이 풀리면 3인칭 카메라가 다람쥐 뒤로 다시 자리 잡게 한다.
        if (cameraFixed)
        {
            cameraFixed = false;
            Camera main = Camera.main;
            if (main != null && main.TryGetComponent(out TownThirdPersonCameraLink_TEMP link))
            {
                link.SnapBehindTarget();
            }
        }

        ReleaseLock();
        TownPlayerTemp.BlockJump(jumpBlockAfterTalk);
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

    // ---------- 조명 ----------

    private void ApplyNightLighting()
    {
        if (townLighting != null)
        {
            townLighting.Apply(DayPhase.EveningSort);
        }
    }

    private void SubscribePhase()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager == subscribedManager)
        {
            return;
        }

        UnsubscribePhase();
        subscribedManager = manager;
        subscribedManager.OnPhaseChanged += HandlePhaseChanged;
    }

    private void UnsubscribePhase()
    {
        if (subscribedManager != null)
        {
            subscribedManager.OnPhaseChanged -= HandlePhaseChanged;
            subscribedManager = null;
        }
    }

    // 튜토리얼 중 단계가 바뀌어 TownLighting이 조명을 바꿔도 밤 조명을 다시 깐다.
    private void HandlePhaseChanged(DayPhase _)
    {
        if (IsRunning)
        {
            ApplyNightLighting();
        }
    }

    // ---------- 느낌표 ----------

    private void SetMarkVisible(bool visible)
    {
        if (visible && markObject == null)
        {
            BuildMark();
        }

        if (markObject != null)
        {
            markObject.SetActive(visible && markAnchor != null);
        }
    }

    private void BuildMark()
    {
        markObject = new GameObject("TutorialLandlordMark", typeof(RectTransform), typeof(Canvas));
        markObject.transform.SetParent(transform, false);
        var canvas = markObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)markObject.transform;
        rect.sizeDelta = new Vector2(100f, 140f);

        var textObject = new GameObject("Mark", typeof(RectTransform), typeof(Text), typeof(Outline));
        textObject.transform.SetParent(markObject.transform, false);
        var textRect = (RectTransform)textObject.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        markText = textObject.GetComponent<Text>();
        GamePanelStyle style = GamePanelStyle.Current;
        markText.font = style != null && style.Heading != null ? style.Heading : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        markText.fontSize = 120;
        markText.alignment = TextAnchor.MiddleCenter;
        markText.horizontalOverflow = HorizontalWrapMode.Overflow;
        markText.verticalOverflow = VerticalWrapMode.Overflow;
        markText.color = markColor;
        markText.text = "!";
        markText.raycastTarget = false;
        var outline = textObject.GetComponent<Outline>();
        outline.effectColor = new Color(0.27f, 0.17f, 0.08f, 1f);
        outline.effectDistance = new Vector2(4f, -4f);
        markWorldScale = MeasureMarkScale();
        markObject.SetActive(false);
    }

    // "!" 글자의 실제 높이가 청설모 키 × markSizeRatio가 되도록 캔버스 배율을 정한다.
    private float MeasureMarkScale()
    {
        float squirrelHeight = 1.8f;
        if (markAnchor != null)
        {
            Renderer[] renderers = markAnchor.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                }

                squirrelHeight = Mathf.Max(0.1f, bounds.size.y);
            }
        }

        float glyphHeight = markText.fontSize * 0.75f;
        Font font = markText.font;
        if (font != null)
        {
            font.RequestCharactersInTexture("!", markText.fontSize, FontStyle.Normal);
            if (font.GetCharacterInfo('!', out CharacterInfo info, markText.fontSize, FontStyle.Normal) && info.glyphHeight > 0)
            {
                glyphHeight = info.glyphHeight;
            }
        }

        return squirrelHeight * markSizeRatio / glyphHeight;
    }

    private void UpdateMark()
    {
        if (markObject == null || !markObject.activeSelf || markAnchor == null)
        {
            return;
        }

        float bob = Mathf.Sin(Time.time * markBobSpeed) * markBobAmplitude;
        markObject.transform.position = markAnchor.position + Vector3.up * (markHeight + bob);
        markObject.transform.localScale = Vector3.one * markWorldScale;
        Camera main = Camera.main;
        if (main != null)
        {
            // 카메라를 바라보는 빌보드.
            markObject.transform.rotation = main.transform.rotation;
        }
    }

    // ---------- UI ----------

    private void EnsureUi()
    {
        if (canvasObject != null)
        {
            return;
        }

        canvasObject = new GameObject("TownTutorialCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        box = TownDialogueBox.Create(canvasObject.transform);
        box.CharactersPerSecond = charactersPerSecond;
        box.SkipVisible = false;

        // 카메라 전환용 짧은 암전(대화창보다 위).
        var fade = new GameObject("CutFade", typeof(RectTransform), typeof(Image));
        fade.transform.SetParent(canvasObject.transform, false);
        var fadeRect = (RectTransform)fade.transform;
        fadeRect.anchorMin = Vector2.zero;
        fadeRect.anchorMax = Vector2.one;
        fadeRect.offsetMin = fadeRect.offsetMax = Vector2.zero;
        fadeImage = fade.GetComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = false;
    }

    private IEnumerator FadeOverlay(float from, float to, float duration)
    {
        if (fadeImage == null)
        {
            yield break;
        }

        if (duration <= 0f)
        {
            fadeImage.color = new Color(0f, 0f, 0f, to);
            yield break;
        }

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            fadeImage.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, elapsed / duration));
            yield return null;
        }

        fadeImage.color = new Color(0f, 0f, 0f, to);
    }
}
