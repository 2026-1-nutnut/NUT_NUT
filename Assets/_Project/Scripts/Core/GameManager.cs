using System;
using NutNut.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

// 하루 흐름의 단일 진입점.
//   MorningNest(마을) --StartRaid(zoneId)--> NightRaid(약탈)
//   NightRaid --EndRaid(reason)--> EveningSort(마을)
//   EveningSort --RequestSleep()--> Sleep --(같은 프레임)--> Day+1 --> MorningNest(마을)
// 씬 전환은 OnSceneTransitionRequested로 요청만 하고, 실제 로드는 SceneLoader가 한다.
public class GameManager : MonoBehaviour
{
    public const string DefaultRaidSceneName = "02_HouseRaid";
    internal const string MansionSceneName = "04_MansionRaid";
    internal const string MansionZoneId = "mansion_01";
    internal static bool IsRaidScene(string sceneName) => sceneName is DefaultRaidSceneName or MansionSceneName;

    public const string DefaultSettlementSceneName = "03_Settlement";
    public const string BootstrapSceneName = "00_Bootstrap";
    public const string DebugRaidZoneId = "debug";
#if UNITY_EDITOR
    internal const string DebugItemRoomScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_Items.unity";
#endif

    public static GameManager Instance { get; private set; }

    [SerializeField, Min(1)] private int currentDay = 1;

    // 샌드박스 등 지역 씬이 아닌 씬을 직접 재생할 때의 시작 단계.
    // 타이틀은 MorningNest에서 시작하고, 지역 씬을 직접 재생하면 그 씬에 맞춘다.
    [SerializeField] private DayPhase startPhase = DayPhase.NightRaid;

    [SerializeField] private string raidSceneName = DefaultRaidSceneName;
    [SerializeField] private string settlementSceneName = DefaultSettlementSceneName;

    // 실행 중 단계. 예전 직렬화 필드 이름은 currentPhase였고, Resources/Services.prefab에
    // currentPhase: 1(NightRaid)이 남아 있다. 이름을 phase로 바꾸고 직렬화하지 않아서
    // 프리팹을 수정하지 않고도 그 값이 무시되게 한다.
    [NonSerialized] private DayPhase phase = DayPhase.MorningNest;
    [NonSerialized] private string currentRaidZoneId;
    [NonSerialized] private RaidEndReason? lastRaidResult;
    [NonSerialized] private bool isDuplicate;
    [NonSerialized] private bool hasStarted;

    public int CurrentDay => currentDay;
    public DayPhase CurrentPhase => phase;
    // 약탈 중(NightRaid)이 아니면 null.
    public string CurrentRaidZoneId => currentRaidZoneId;
    // 마지막으로 끝난 약탈의 사유. 아직 끝난 약탈이 없으면 null.
    public RaidEndReason? LastRaidResult => lastRaidResult;

    public event Action<DayPhase> OnPhaseChanged;
    public event Action<int> OnDayChanged;
    public event Action<string> OnRaidStarted;
    public event Action<RaidEndReason> OnRaidEnded;

    // SceneLoader가 구독해 씬을 로드한다. GameManager는 씬을 직접 로드하지 않는다.
    public event Action<string> OnSceneTransitionRequested;

    // 도메인 리로드를 끈 에디터에서도 이전 재생의 Instance가 남지 않게 한다(ServicesBootstrapper와 같은 방식).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            isDuplicate = true;
            enabled = false;
            Debug.LogWarning($"[GameManager] Duplicate instance on '{gameObject.name}' destroyed; keeping '{Instance.gameObject.name}'.", this);
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (!isDuplicate) MultiplayerRoomServices.RequestScene = RequestMultiplayerScene;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (MultiplayerRoomServices.RequestScene == RequestMultiplayerScene)
            MultiplayerRoomServices.RequestScene = null;
    }

    private bool RequestMultiplayerScene(string destination)
    {
        if (Instance != this || !isActiveAndEnabled || OnSceneTransitionRequested == null) return false;
        if (destination != BootstrapSceneName)
        {
            var selection = MultiplayerRoomServices.ActiveRound;
            if (!selection.HasValue || !MultiplayerMapCatalog.TryResolve(MultiplayerMapCatalog.Load(),
                    selection.Value.MapId, selection.Value.ContentVersion, out var map)
                || destination != map.ScenePath) return false;
        }
        RequestSceneTransition(destination);
        return true;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single && scene.name == BootstrapSceneName)
            hasStarted = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        if (isDuplicate || hasStarted)
            return;

        var activeSceneName = SceneManager.GetActiveScene().name;
        if (activeSceneName == BootstrapSceneName)
            return; // 타이틀의 게임 시작 입력을 기다린다.

        // 직접 재생한 씬은 SceneLoader가 유지한다.
        DayPhase initialPhase = startPhase;
        if (activeSceneName == raidSceneName || activeSceneName == MansionSceneName) initialPhase = DayPhase.NightRaid;
        else if (activeSceneName == settlementSceneName) initialPhase = DayPhase.MorningNest;
        Begin(initialPhase, activeSceneName);
    }

    internal bool CanReturnToTitle => Instance == this && isActiveAndEnabled && hasStarted &&
        SceneManager.GetActiveScene().name != BootstrapSceneName;

    internal bool RequestReturnToTitle()
    {
        if (!CanReturnToTitle) return false;

        GameSaveSync.Current?.SaveTown();
        RequestSceneTransition(BootstrapSceneName);
        return true;
    }

    public bool BeginFromTitle()
    {
        if (Instance != this || !isActiveAndEnabled || hasStarted ||
            SceneManager.GetActiveScene().name != BootstrapSceneName)
            return false;

#if UNITY_EDITOR
        // Start item testing with a fresh raid before restoring the saved game.
        if (RaidDebugStart.Enabled && !MultiplayerRoomServices.ActiveRound.HasValue)
        {
            Begin(DayPhase.NightRaid, BootstrapSceneName);
            return true;
        }
#endif

        var resumePhase = DayPhase.MorningNest;
        if (GameSaveSync.Current != null && !GameSaveSync.Current.Resume(ref currentDay, out resumePhase))
            return false;
        Begin(resumePhase, BootstrapSceneName);
        return true;
    }

#if UNITY_EDITOR
    internal bool TryEnterDebugItemRoom()
    {
        if (Instance != this || !isActiveAndEnabled || !hasStarted ||
            SceneManager.GetActiveScene().name != settlementSceneName)
            return false;

        RequestSceneTransition(DebugItemRoomScenePath);
        return true;
    }

    internal bool TryReturnFromDebugItemRoom()
    {
        if (Instance != this || !isActiveAndEnabled || !hasStarted ||
            SceneManager.GetActiveScene().path != DebugItemRoomScenePath)
            return false;

        // Direct Play can start the sandbox in a synthetic raid. A round trip
        // from the village already has the correct morning or evening phase.
        if (phase == DayPhase.NightRaid)
        {
            currentRaidZoneId = null;
            phase = DayPhase.MorningNest;
            OnPhaseChanged?.Invoke(phase);
        }

        RequestSceneTransition(settlementSceneName);
        return true;
    }
#endif

    private void Begin(DayPhase initialPhase, string activeSceneName)
    {
        hasStarted = true;
        currentDay = Mathf.Max(1, currentDay);
        currentRaidZoneId = null;
        lastRaidResult = null;

        if (initialPhase == DayPhase.Sleep)
        {
            Debug.LogWarning("[GameManager] Sleep is not a valid start phase; starting at MorningNest.", this);
            initialPhase = DayPhase.MorningNest;
        }

        phase = initialPhase;
        Debug.Log($"[GameManager] Start: scene '{activeSceneName}', Day {currentDay}, Phase {phase}", this);
        OnPhaseChanged?.Invoke(phase);

        switch (phase)
        {
            case DayPhase.NightRaid:
                currentRaidZoneId = activeSceneName == MansionSceneName ? MansionZoneId : DebugRaidZoneId;
                OnRaidStarted?.Invoke(currentRaidZoneId);
                RequestSceneTransition(currentRaidZoneId == MansionZoneId ? MansionSceneName : raidSceneName);
                break;
            default:
                RequestSceneTransition(settlementSceneName);
                break;
        }
    }

    public bool StartRaid(string zoneId)
    {
        if (!CheckPhase(DayPhase.MorningNest, nameof(StartRaid)))
            return false;

        if (string.IsNullOrWhiteSpace(zoneId))
        {
            Debug.LogWarning("[GameManager] StartRaid rejected: zoneId is empty.", this);
            return false;
        }

        GameSaveSync.Current?.SaveTown();
        currentRaidZoneId = zoneId;
        phase = DayPhase.NightRaid;
        Debug.Log($"[GameManager] Raid started: zone '{zoneId}', Day {currentDay}", this);
        OnPhaseChanged?.Invoke(phase);
        OnRaidStarted?.Invoke(zoneId);
        RequestSceneTransition(currentRaidZoneId == MansionZoneId ? MansionSceneName : raidSceneName);
        return true;
    }

    // NightRaid에서만. 사유만 기록한다. 압수·기절 손실 처리는 호출한 쪽이 한다.
    public bool EndRaid(RaidEndReason reason)
    {
        if (!CheckPhase(DayPhase.NightRaid, nameof(EndRaid)))
            return false;

        lastRaidResult = reason;
        currentRaidZoneId = null;
        phase = DayPhase.EveningSort;
        Debug.Log($"[GameManager] Raid ended: {reason}, Day {currentDay}", this);
        OnPhaseChanged?.Invoke(phase);
        OnRaidEnded?.Invoke(reason);
        RequestSceneTransition(settlementSceneName);
        return true;
    }

    // EveningSort에서만. Sleep을 거쳐 날짜가 1 늘고 MorningNest가 된다.
    // 마을 씬이 이미 열려 있으므로 씬을 요청하지 않는다.
    public bool RequestSleep()
    {
        if (!CheckPhase(DayPhase.EveningSort, nameof(RequestSleep)))
            return false;

        phase = DayPhase.Sleep;
        Debug.Log($"[GameManager] Sleep, Day {currentDay}", this);
        OnPhaseChanged?.Invoke(phase);

        currentDay++;
        Debug.Log($"[GameManager] Day changed: {currentDay}", this);
        OnDayChanged?.Invoke(currentDay);

        phase = DayPhase.MorningNest;
        Debug.Log($"[GameManager] Morning, Day {currentDay}", this);
        OnPhaseChanged?.Invoke(phase);
        return true;
    }

    // 디버그용. 현재 단계에서 다음 단계로 가는 API를 그대로 부른다.
    [ContextMenu("Advance Phase")]
    public void AdvancePhase()
    {
        switch (phase)
        {
            case DayPhase.MorningNest:
                StartRaid(DebugRaidZoneId);
                break;
            case DayPhase.NightRaid:
                EndRaid(RaidEndReason.Extracted);
                break;
            case DayPhase.EveningSort:
                RequestSleep();
                break;
            default:
                Debug.LogWarning($"[GameManager] AdvancePhase: no transition from {phase}.", this);
                break;
        }
    }

    private bool CheckPhase(DayPhase required, string action)
    {
        if (phase == required)
            return true;

        Debug.LogWarning($"[GameManager] {action} rejected: phase is {phase}, requires {required}.", this);
        return false;
    }

    protected virtual void RequestSceneTransition(string sceneName)
    {
        Debug.Log($"[GameManager] Scene transition requested: {sceneName}", this);
        OnSceneTransitionRequested?.Invoke(sceneName);
    }
}
