using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 첫날 튜토리얼: 비버에게 길 묻기 → 청설모 계약 대화 → 둥지 소개(업그레이드·집세) → 청설모 퇴장 → 목표 표시 → 둥지 안 아침.
// 시작: TownIntroCutscene.Finished 직후(Skip해도 같음). 같은 싱글 플레이 세션에서 한 번만 진행한다.
// 진행 중(끝까지 유지):
//   - 마을 조명은 약탈 후 귀환 때의 밤(TownLighting.Apply(EveningSort))으로 둔다. GameManager 단계는 바꾸지 않는다.
//   - 둥지·표지판·상점 상호작용(프롬프트 포함)과 청설모의 RentTalk_TEMP를 끈다.
//   - 1단계(직접 조작): 비버 튜토리얼 지점에서 대사 → 청설모 머리 위 느낌표. 청설모는 처음부터 말을 걸 수 있다.
//   - 계약 대화(카메라 고정): 다람쥐가 PlayerTalkPoint로 걸어가고 카메라가 LandlordCamPoint로 이동한 뒤
//     앞 대사 → 선택지 → 뒤 대사. Skip이면 남은 대사를 건너뛰고 계약 완료(LandlordContractFinished)로 둥지 소개로 간다.
//   - 둥지 소개(카메라 고정): 짧은 암전 뒤 NestCamPoint. 다람쥐·청설모를 둥지 앞에 세우고, 줄마다 camPoint 키로
//     카메라를 옮긴다(Main/Roof/Bed). "{rent}"는 rentAmount로 바꾼다. action "LandlordExit"이면 청설모가 퇴장한다.
//     Skip이면 남은 대사를 건너뛴다.
// 끝: 목표 카드(TownObjectiveHud_TEMP) → 암전 → 다람쥐를 둥지 안(NestRoomController.EnterNest)으로 옮기고
//     RestoreTownInteractions()로 막아 둔 것·청설모·조명(실제 단계)·입력·카메라를 되돌림 → 밝아짐 → TutorialFinished.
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
    [SerializeField, Range(0.1f, 1.5f)] private float markSizeRatio = 0.6f;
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

    [Header("둥지 소개")]
    [SerializeField] private TutorialDialogueSet nestDialogue;
    [Tooltip("둥지 소개의 기본 카메라(camPoint 키 Main).")]
    [SerializeField] private Transform nestCamPoint;
    [SerializeField] private Transform nestPlayerPoint;
    [SerializeField] private Transform nestLandlordPoint;
    [Tooltip("켜면 둥지 소개에서 다람쥐와 청설모가 서로 마주 본다(둥지 안 대화). 끄면 둘 다 nestLookTarget을 본다.")]
    [SerializeField] private bool nestFaceEachOther = true;
    [Tooltip("nestFaceEachOther가 꺼져 있을 때 다람쥐·청설모가 바라볼 대상(둥지 입구 InteractPoint_Nest 등).")]
    [SerializeField] private Transform nestLookTarget;
    [Tooltip("대사 camPoint 키와 카메라 지점. Main은 비워 두면 nestCamPoint를 쓴다. 지점이 비어 있으면 카메라를 옮기지 않는다.")]
    [SerializeField] private CameraKey[] cameraKeys =
    {
        new CameraKey { key = "Main" },
        new CameraKey { key = "Roof" },
        new CameraKey { key = "Bed" }
    };
    [Tooltip("camPoint로 카메라가 천천히 이동하는 시간(초).")]
    [SerializeField, Min(0f)] private float cameraGlideSeconds = 1.6f;
    [Tooltip("이 거리(m)보다 멀리 옮길 때는 날아가지 않고 짧은 암전으로 바꾼다(둥지 안처럼 먼 곳).")]
    [SerializeField, Min(0f)] private float cameraCutDistance = 25f;
    [Tooltip("대사의 {rent} 자리에 들어갈 집세(도토리 개수).")]
    [SerializeField, Min(0)] private int rentAmount = 700;
    [Tooltip("청설모 모델(RedSquirrel/RedSquirrel_Model). 둥지 앞으로 옮겼다가 끝나면 원래 자리로 되돌린다. 비어 있으면 markAnchor.")]
    [SerializeField] private Transform landlordModel;
    [Tooltip("청설모 퇴장(action LandlordExit) 때 페이드 아웃·페이드 인 시간(초, 각각).")]
    [SerializeField, Min(0f)] private float landlordExitFadeSeconds = 0.5f;
    [Tooltip("그 사이 검은 화면을 유지하는 시간(초).")]
    [SerializeField, Min(0f)] private float landlordExitHoldSeconds = 0.3f;
    [Tooltip("계약 대화 뒤 둥지 앞으로 순간이동할 때 페이드 아웃·페이드 인 시간(초, 각각).")]
    [SerializeField, Min(0f)] private float nestFadeSeconds = 0.5f;
    [Tooltip("그 사이 검은 화면을 유지하는 시간(초).")]
    [SerializeField, Min(0f)] private float nestBlackHoldSeconds = 0.2f;

    [Header("목표·마무리")]
    [SerializeField] private TownObjectiveHud_TEMP objectiveHud;
    [SerializeField] private string objectiveTitle = "목표";
    [SerializeField, TextArea(1, 3)] private string objectiveText = "인간의 집에서 물건을 모아 7일 안에 집세 내기";
    [SerializeField, Min(0f)] private float objectiveCardSeconds = 2f;
    [Tooltip("마지막 암전(어두워질 때·밝아질 때 각각, 초).")]
    [SerializeField, Min(0f)] private float endFadeSeconds = 0.8f;
    [Tooltip("끝날 때 다람쥐를 둥지 안으로 옮긴다. 비어 있으면 씬에서 찾는다.")]
    [SerializeField] private NestRoomController nestRoom;

    [Header("조명·UI")]
    [Tooltip("비어 있으면 씬에서 찾는다.")]
    [SerializeField] private TownLighting townLighting;
    [Tooltip("마을 UI(~500)보다 위, 인트로(1000)보다 아래.")]
    [SerializeField] private int sortingOrder = 900;
    [Tooltip("끝난 뒤 점프를 막는 시간(초).")]
    [SerializeField, Min(0f)] private float jumpBlockAfterTalk = 0.5f;

    [Serializable]
    private struct CameraKey
    {
        public string key;
        public Transform point;
    }

    // 청설모 계약 대화가 끝났을 때(Skip 포함) 한 번 발생한다. 이어서 둥지 소개가 시작된다.
    public event Action LandlordContractFinished;

    // 튜토리얼이 모두 끝나 둥지 안 아침에서 직접 조작이 시작될 때 한 번 발생한다.
    public event Action TutorialFinished;

    public bool IsRunning
    {
        get => isRunning;
        private set
        {
            isRunning = value;
            InProgress = value;
        }
    }

    // 첫날 튜토리얼이 진행 중인지(씬의 튜토리얼 하나 기준). 퀘스트 HUD·게시판·낚시가 이 동안 숨거나 막힌다.
    public static bool InProgress { get; private set; }

    private bool isRunning;

    // 같은 실행 중 튜토리얼을 끝냈는지와 그때의 목표 문구. 나중에 세이브와 연결하기 쉽게 노출해 둔다.
    internal static bool Completed => completedThisRun;
    internal static string ObjectiveTitle { get; private set; } = string.Empty;
    internal static string ObjectiveText { get; private set; } = string.Empty;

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
    private static readonly int AirPhaseHash = Animator.StringToHash("AirPhase");
    private bool forceWalkAnimation;
    private Transform cameraTarget;
    private Coroutine cameraCut;
    private float cameraMoveDuration;
    private float cameraMoveElapsed;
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
    internal static void ResetSessionProgress()
    {
        completedThisRun = false;
        InProgress = false;
        ObjectiveTitle = string.Empty;
        ObjectiveText = string.Empty;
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

        if (nestRoom == null)
        {
            nestRoom = FindFirstObjectByType<NestRoomController>();
        }

        if (landlordModel == null)
        {
            landlordModel = markAnchor;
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

        // 복구하지 않고(입력 잠금·밤 조명·상호작용 잠금 유지) 바로 둥지 소개로 넘어간다.
        Debug.Log("[TownTutorialDay1] 청설모 계약 완료" + (skipRequested ? " (Skip)" : string.Empty), this);
        LandlordContractFinished?.Invoke();
        yield return NestRoutine();
    }

    // ---------- 둥지 소개 ----------

    private IEnumerator NestRoutine()
    {
        // 페이드 아웃 → 둥지 앞으로 순간이동(카메라·다람쥐·청설모) → 페이드 인.
        yield return FadeOverlay(0f, 1f, nestFadeSeconds);
        SetCameraTarget(nestCamPoint, 0f);
        SaveLandlordPose();
        Transform playerLook = nestFaceEachOther ? nestLandlordPoint : nestLookTarget;
        Transform landlordLook = nestFaceEachOther ? nestPlayerPoint : nestLookTarget;
        PlaceFacing(nestPlayerPoint, player != null ? player.transform : null, true, playerLook);
        PlaceFacing(nestLandlordPoint, landlordModel, false, landlordLook);
        yield return new WaitForSecondsRealtime(nestBlackHoldSeconds);
        yield return FadeOverlay(1f, 0f, nestFadeSeconds);

        skipRequested = false;
        box.SkipVisible = true;
        box.SkipRequested += HandleSkipRequested;
        talkFinished = false;
        Coroutine talk = StartCoroutine(NestTalkRoutine());
        while (!talkFinished && !skipRequested)
        {
            yield return null;
        }

        if (!talkFinished)
        {
            // Skip: 남은 대사를 건너뛴다. 청설모는 이미 떠난 것으로 둔다.
            StopCoroutine(talk);
            fadeImage.color = new Color(0f, 0f, 0f, 0f);
            if (cameraCut != null)
            {
                StopCoroutine(cameraCut);
                cameraCut = null;
                fadeImage.color = new Color(0f, 0f, 0f, 0f);
            }

            HideLandlord();
            SetCameraTarget(nestCamPoint, 0f);
        }

        box.SkipRequested -= HandleSkipRequested;
        box.HideAll();
        box.SkipVisible = false;
        Debug.Log("[TownTutorialDay1] 둥지 소개 끝" + (skipRequested ? " (Skip)" : string.Empty), this);

        // 목표 표시: 크게 보여 준 뒤 왼쪽 위로 줄어든다.
        completedThisRun = true;
        ObjectiveTitle = objectiveTitle;
        ObjectiveText = objectiveText;
        if (objectiveHud != null)
        {
            yield return objectiveHud.PlayCard(objectiveTitle, objectiveText, objectiveCardSeconds);
        }

        // 첫날 밤 → 1일차 아침: 암전 동안 둥지 안으로 옮기고 모두 되돌린다. GameManager 단계·날짜는 바꾸지 않는다.
        yield return FadeOverlay(0f, 1f, endFadeSeconds);
        if (nestRoom != null)
        {
            nestRoom.EnterNest();
        }
        else
        {
            Debug.LogWarning("[TownTutorialDay1] NestRoomController가 없어 둥지 안으로 옮기지 못했습니다.", this);
        }

        RestoreTownInteractions();
        IsRunning = false;
        yield return FadeOverlay(1f, 0f, endFadeSeconds);

        busy = false;
        Debug.Log("[TownTutorialDay1] 튜토리얼 끝: 둥지 안 아침", this);
        TutorialFinished?.Invoke();
    }

    private IEnumerator NestTalkRoutine()
    {
        if (nestDialogue != null)
        {
            foreach (TutorialDialogueSet.Line line in nestDialogue.Before)
            {
                yield return NestLine(line);
            }

            foreach (TutorialDialogueSet.Line line in nestDialogue.After)
            {
                yield return NestLine(line);
            }
        }

        talkFinished = true;
    }

    private IEnumerator ShowTutorialLine(TutorialDialogueSet.Line line, string text) =>
        line.Thought ? box.Think(line.Speaker, text) : box.Say(line.Speaker, text);

    private IEnumerator NestLine(TutorialDialogueSet.Line line)
    {
        if (!string.IsNullOrEmpty(line.CamPoint))
        {
            MoveCameraToKey(line.CamPoint);
        }

        yield return ShowTutorialLine(line, line.Text.Replace("{rent}", rentAmount.ToString()));

        if (line.Action == "LandlordExit")
        {
            box.HideAll();
            yield return LandlordExit();
        }
    }

    private void MoveCameraToKey(string key)
    {
        Transform point = null;
        foreach (CameraKey entry in cameraKeys)
        {
            if (string.Equals(entry.key, key, StringComparison.OrdinalIgnoreCase))
            {
                point = entry.point;
                break;
            }
        }

        if (point == null && string.Equals(key, "Main", StringComparison.OrdinalIgnoreCase))
        {
            point = nestCamPoint;
        }

        if (point == null)
        {
            // 지점이 비어 있으면 카메라를 옮기지 않는다.
            return;
        }

        Camera main = Camera.main;
        bool far = main != null && Vector3.Distance(main.transform.position, point.position) > cameraCutDistance;
        if (far)
        {
            if (cameraCut != null)
            {
                StopCoroutine(cameraCut);
            }

            cameraCut = StartCoroutine(CutCameraTo(point));
        }
        else
        {
            SetCameraTarget(point, cameraGlideSeconds);
        }
    }

    private IEnumerator CutCameraTo(Transform point)
    {
        yield return FadeOverlay(0f, 1f, cutFadeSeconds);
        SetCameraTarget(point, 0f);
        yield return FadeOverlay(1f, 0f, cutFadeSeconds);
        cameraCut = null;
    }

    // 청설모 퇴장: 화면이 어두워진 사이 청설모를 치우고 다시 밝아진다. 그 뒤 다음 대사(다람쥐)가 이어진다.
    private IEnumerator LandlordExit()
    {
        yield return FadeOverlay(0f, 1f, landlordExitFadeSeconds);
        HideLandlord();
        yield return new WaitForSecondsRealtime(landlordExitHoldSeconds);
        yield return FadeOverlay(1f, 0f, landlordExitFadeSeconds);
    }

    // ---------- 청설모 자리 저장·복구 ----------

    private bool landlordPoseSaved;
    private Vector3 landlordOriginalPosition;
    private Quaternion landlordOriginalRotation;
    private Vector3 landlordOriginalScale;
    private bool landlordOriginalActive;

    private void SaveLandlordPose()
    {
        if (landlordModel == null || landlordPoseSaved)
        {
            return;
        }

        landlordPoseSaved = true;
        landlordOriginalPosition = landlordModel.position;
        landlordOriginalRotation = landlordModel.rotation;
        landlordOriginalScale = landlordModel.localScale;
        landlordOriginalActive = landlordModel.gameObject.activeSelf;
    }

    private void HideLandlord()
    {
        if (landlordModel != null)
        {
            landlordModel.gameObject.SetActive(false);
        }
    }

    private void RestoreLandlordPose()
    {
        if (landlordModel == null || !landlordPoseSaved)
        {
            return;
        }

        landlordPoseSaved = false;
        landlordModel.SetPositionAndRotation(landlordOriginalPosition, landlordOriginalRotation);
        landlordModel.localScale = landlordOriginalScale;
        landlordModel.gameObject.SetActive(landlordOriginalActive);
    }

    // 지점(바닥)에 세우고 look을 바라보게 한다. 플레이어는 Teleport(서는 높이 포함), 그 밖은 위치를 그대로 옮긴다.
    private void PlaceFacing(Transform point, Transform target, bool isPlayer, Transform look)
    {
        if (point == null || target == null)
        {
            return;
        }

        Quaternion rotation = point.rotation;
        if (look != null)
        {
            Vector3 toward = look.position - point.position;
            toward.y = 0f;
            if (toward.sqrMagnitude > 0.0001f)
            {
                rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
            }
        }

        if (isPlayer)
        {
            player.Teleport(point.position + Vector3.up * standHeight, rotation);
        }
        else
        {
            target.SetPositionAndRotation(point.position, rotation);
        }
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
            yield return ShowTutorialLine(line, line.Text);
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
                yield return ShowTutorialLine(line, line.Text);
            }
        }

        foreach (TutorialDialogueSet.Line line in landlordDialogue.After)
        {
            yield return ShowTutorialLine(line, line.Text);
        }
    }

    private void HandleSkipRequested()
    {
        skipRequested = true;
    }

    // 카메라를 point로 고정한다. seconds가 0보다 크면 지금 카메라 위치에서 부드럽게 이동한다.
    private void SetCameraTarget(Transform point, float seconds)
    {
        if (point == null)
        {
            return;
        }

        Camera main = Camera.main;
        if (main != null)
        {
            cameraFromPosition = main.transform.position;
            cameraFromRotation = main.transform.rotation;
        }

        cameraTarget = point;
        cameraMoveDuration = seconds;
        cameraMoveElapsed = 0f;
        cameraBlend = seconds > 0f ? 0f : 1f;
        cameraFixed = true;
        ApplyFixedCamera();
    }

    private IEnumerator MoveIntoTalk()
    {
        SetCameraTarget(landlordCamPoint, cameraMoveSeconds);

        bool movePlayer = movePlayerIntoTalk && player != null && playerTalkPoint != null;
        if (movePlayerIntoTalk && !movePlayer)
        {
            Debug.LogWarning("[TownTutorialDay1] player 또는 Tutorial_PlayerTalkPoint가 연결되지 않았습니다.", this);
        }

        if (!movePlayer)
        {
            while (cameraBlend < 1f)
            {
                yield return null;
            }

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
        player.Teleport(to, faceLandlord);
        while (cameraBlend < 1f)
        {
            yield return null;
        }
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
        // 연출로 순간 이동시키는 동안 공중 판정(AirPhase)이 끼어들지 않게 눌러 둔다.
        if (forceWalkAnimation && playerAnimator != null)
        {
            playerAnimator.SetBool(IsMovingHash, true);
            playerAnimator.SetInteger(AirPhaseHash, 0);
        }

        if (cameraFixed)
        {
            if (cameraBlend < 1f)
            {
                cameraMoveElapsed += Time.deltaTime;
                cameraBlend = Ease(cameraMoveElapsed, cameraMoveDuration);
            }

            ApplyFixedCamera();
        }

        UpdateMark();
    }

    private void ApplyFixedCamera()
    {
        Camera main = Camera.main;
        if (main != null && cameraTarget != null)
        {
            // cameraBlend 0 = 이동을 시작할 때의 카메라, 1 = 목표 지점.
            main.transform.SetPositionAndRotation(
                Vector3.Lerp(cameraFromPosition, cameraTarget.position, cameraBlend),
                Quaternion.Slerp(cameraFromRotation, cameraTarget.rotation, cameraBlend));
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

    // 튜토리얼 동안 막아 둔 것을 모두 되돌린다: 상호작용 지점·RentTalk, 비버 지점, 느낌표, 청설모 자리, 조명, 카메라, 입력 잠금.
    // 튜토리얼 마지막 암전 중에 부른다(중간에 꺼질 때는 OnDisable에서도 부른다).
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
        RestoreLandlordPose();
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
            cameraTarget = null;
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

    private InventoryToggle guideInventory;

    private Vector3? LandlordGuidePosition()
    {
        if (!IsRunning || busy || markObject == null || !markObject.activeInHierarchy ||
            markAnchor == null || (guideInventory != null && guideInventory.IsVisible))
            return null;
        if (landlordTalkPoint != null &&
            landlordTalkPoint.HorizontalDistanceSquared(player.transform.position) <= landlordTalkPoint.Radius * landlordTalkPoint.Radius)
            return null;
        return markAnchor.position;
    }

    private void BuildMark()
    {
        if (player != null)
        {
            guideInventory = FindFirstObjectByType<InventoryToggle>();
            ObjectiveArrow.Create(transform, player.transform, LandlordGuidePosition);
        }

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
