using UnityEngine;
using UnityEngine.SceneManagement;

// 마을(03_Settlement)과 GameManager 하루 흐름의 연결.
//   이정표 [출발](RaidSignpostController.OnRaidZoneSelected) → GameManager.StartRaid(zoneId)
//   침대 [자기](NestSleepController.OnSleepRequested) → GameManager.RequestSleep()
//   GameManager.OnDayChanged → SettlementShop.SetDay, 씬이 열릴 때 SetDay(CurrentDay)
//   씬이 열릴 때 단계에 맞는 스폰 지점으로 플레이어를 옮긴다(EveningSort → BridgeSpawn, 그 밖 → PlazaSpawn).
//   단, 이 씬에서 바로 Play하면 씬에 놓인 플레이어 위치에서 시작한다(keepScenePlacementOnDirectPlay).
// GameManager는 상시 서비스(Services)에 있으므로 인스펙터로 참조하지 않고 GameManager.Instance로만 접근한다.
// 잘못된 단계의 호출은 GameManager가 거부하고 경고를 남긴다(단계별 안내 UI는 아직 없다).
public class TownDayFlow : MonoBehaviour
{
    [Header("같은 씬의 마을 기능")]
    [SerializeField] private NestSleepController sleep;
    [SerializeField] private RaidSignpostController signpost;
    [Tooltip("같은 씬의 ShopLogic(SettlementShop).")]
    [SerializeField] private SettlementShop shop;

    [Header("마을에 들어올 때의 위치")]
    [SerializeField] private TownPlayerTemp player;
    [SerializeField] private TownCamera townCamera;
    [Tooltip("마을 중앙 광장(바닥 높이). 타이틀 시작·직접 재생·그 밖의 단계.")]
    [SerializeField] private Transform plazaSpawn;
    [Tooltip("약탈에서 돌아왔을 때(EveningSort)의 위치(바닥 높이). 다리가 생기기 전까지는 광장 근처 임시 위치.")]
    [SerializeField] private Transform bridgeSpawn;
    [Tooltip("지점(바닥) 위로 플레이어 중심을 올리는 높이. NestRoomController.standHeight와 같은 값.")]
    [SerializeField] private float standHeight = 1.05f;
    [Tooltip("켜져 있으면 이 씬에서 바로 Play했을 때 스폰 지점으로 옮기지 않고 씬에 놓인 플레이어 위치에서 시작한다. 다른 씬에서 넘어온 경우는 그대로 스폰 지점을 쓴다.")]
    [SerializeField] private bool keepScenePlacementOnDirectPlay = true;

    // Play를 시작한 첫 씬. 이 씬이 그 씬이면 '직접 재생'으로 본다.
    private static int startSceneHandle = -1;

    private GameManager subscribedManager;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RecordStartScene()
    {
        startSceneHandle = SceneManager.GetActiveScene().handle;
    }

    private bool IsDirectPlay => gameObject.scene.handle == startSceneHandle;

    private void OnEnable()
    {
        if (sleep != null)
        {
            sleep.OnSleepRequested += HandleSleepRequested;
        }

        if (signpost != null)
        {
            signpost.OnRaidZoneSelected += HandleRaidZoneSelected;
        }

        SubscribeGameManager();
    }

    private void Start()
    {
        // OnEnable 시점에 GameManager가 아직 없었을 수 있어 한 번 더 시도한다.
        SubscribeGameManager();

        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("[TownDayFlow] GameManager.Instance가 없습니다. 날짜 동기화를 건너뛰고 광장에서 시작합니다.", this);
            PlaceOnEnter(plazaSpawn);
            return;
        }

        // SettlementShop은 Awake에서 초기화되므로 여기서 GameManager의 날짜로 맞춘다.
        // 같은 날이면 SetDay가 재고를 리필하지 않는다.
        SyncShopDay(manager.CurrentDay);
        PlaceOnEnter(manager.CurrentPhase == DayPhase.EveningSort ? bridgeSpawn : plazaSpawn);
    }

    private void PlaceOnEnter(Transform point)
    {
        if (keepScenePlacementOnDirectPlay && IsDirectPlay)
        {
            if (townCamera != null)
            {
                townCamera.Snap();
            }

            Debug.Log($"[TownDayFlow] 직접 재생: 씬에 놓인 위치에서 시작 {(player != null ? player.transform.position.ToString() : "-")}", this);
            return;
        }

        PlaceAt(point);
    }

    private void OnDisable()
    {
        if (sleep != null)
        {
            sleep.OnSleepRequested -= HandleSleepRequested;
        }

        if (signpost != null)
        {
            signpost.OnRaidZoneSelected -= HandleRaidZoneSelected;
        }

        if (subscribedManager != null)
        {
            subscribedManager.OnDayChanged -= HandleDayChanged;
            subscribedManager = null;
        }
    }

    private void SubscribeGameManager()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager == subscribedManager)
        {
            return;
        }

        if (subscribedManager != null)
        {
            subscribedManager.OnDayChanged -= HandleDayChanged;
        }

        subscribedManager = manager;
        subscribedManager.OnDayChanged += HandleDayChanged;
    }

    private void HandleRaidZoneSelected(string zoneId)
    {
        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning($"[TownDayFlow] GameManager.Instance가 없어 출발('{zoneId}')을 처리하지 못했습니다.", this);
            return;
        }

        // 성공하면 GameManager가 약탈 씬을 요청한다. 실패(MorningNest가 아님)하면 GameManager가 경고를 남긴다.
        manager.StartRaid(zoneId);
    }

    private void HandleSleepRequested()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("[TownDayFlow] GameManager.Instance가 없어 취침을 처리하지 못했습니다.", this);
            return;
        }

        // 실패(EveningSort가 아님)해도 취침 연출(암전 → 둥지 기상)은 NestSleepController가 그대로 진행한다.
        manager.RequestSleep();
    }

    private void HandleDayChanged(int day)
    {
        SyncShopDay(day);
    }

    private void SyncShopDay(int day)
    {
        if (shop == null)
        {
            Debug.LogWarning("[TownDayFlow] SettlementShop이 연결되지 않았습니다.", this);
            return;
        }

        shop.SetDay(day);
    }

    private void PlaceAt(Transform point)
    {
        if (player == null || point == null)
        {
            Debug.LogWarning("[TownDayFlow] player 또는 스폰 지점이 연결되지 않았습니다.", this);
            return;
        }

        player.Teleport(point.position + Vector3.up * standHeight, point.rotation);
        if (townCamera != null)
        {
            townCamera.Snap();
        }

        Debug.Log($"[TownDayFlow] Spawn at {point.name} {player.transform.position}", this);
    }
}
