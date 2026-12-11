using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 마을(03_Settlement)과 GameManager 하루 흐름의 연결.
//   이정표 [출발](RaidSignpostController.OnRaidZoneSelected) → GameManager.StartRaid(zoneId)
//   침대 [자기](NestSleepController.OnSleepRequested) → GameManager.RequestSleep()
//   GameManager.OnDayChanged → SettlementShop.SetDay, 씬이 열릴 때 SetDay(CurrentDay)
//   씬이 열릴 때 플레이어를 BridgeSpawn으로 옮긴다(타이틀 시작·약탈 후 귀환 모두 같은 곳).
//   keepScenePlacementOnDirectPlay를 켜면 이 씬에서 바로 Play할 때는 씬에 놓인 플레이어 위치에서 시작한다.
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
    [Tooltip("마을에 들어올 때의 위치(바닥 높이). 타이틀 시작·약탈 후 귀환 모두 이곳에서 시작한다. Y 회전이 바라보는 방향이다.")]
    [SerializeField] private Transform bridgeSpawn;
    [Tooltip("지점(바닥) 위로 플레이어 중심을 올리는 높이. NestRoomController.standHeight와 같은 값.")]
    [SerializeField] private float standHeight = 1.05f;
    [Tooltip("켜져 있으면 이 씬에서 바로 Play했을 때 스폰 지점으로 옮기지 않고 씬에 놓인 플레이어 위치에서 시작한다. 다른 씬에서 넘어온 경우는 그대로 스폰 지점을 쓴다.")]
    [SerializeField] private bool keepScenePlacementOnDirectPlay = true;

    // Play를 시작한 첫 씬. 이 씬이 그 씬이면 '직접 재생'으로 본다.
    private static int startSceneHandle = -1;

    private GameManager subscribedManager;
    private TitleScreenFade raidDepartureFade;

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
            Debug.LogWarning("[TownDayFlow] GameManager.Instance가 없습니다. 날짜 동기화를 건너뛰고 스폰 지점에서 시작합니다.", this);
            PlaceOnEnter(bridgeSpawn);
            return;
        }

        // SettlementShop은 Awake에서 초기화되므로 여기서 GameManager의 날짜로 맞춘다.
        // 같은 날이면 SetDay가 재고를 리필하지 않는다.
        SyncShopDay(manager.CurrentDay);
        PlaceOnEnter(bridgeSpawn);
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
        if (raidDepartureFade != null)
        {
            raidDepartureFade.Cancel();
            raidDepartureFade = null;
        }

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

        if (TitleScreenFade.IsActive) return;
        if (!manager.TryGetComponent<SceneLoader>(out var loader) ||
            manager.CurrentPhase != DayPhase.MorningNest || string.IsNullOrWhiteSpace(zoneId))
        {
            manager.StartRaid(zoneId);
            return;
        }

        StartCoroutine(DepartForRaid(manager, loader, zoneId));
    }

    private IEnumerator DepartForRaid(GameManager manager, SceneLoader loader, string zoneId)
    {
        var fade = raidDepartureFade = TitleScreenFade.Begin();
        yield return fade.DipToBlack();
        if (fade == null) yield break;

        // The persistent overlay owns the reveal after the settlement scene unloads.
        raidDepartureFade = null;
        fade.LoadAndReveal(loader, () => manager != null && manager.StartRaid(zoneId), null, null);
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

            // 3인칭 카메라도 옮긴 다람쥐의 방향 뒤로 다시 잡는다(약탈 후 다리에서 다리 정면을 보게).
            if (townCamera.TryGetComponent(out TownThirdPersonCameraLink_TEMP thirdPersonLink))
            {
                thirdPersonLink.SnapBehindTarget();
            }
        }

        Debug.Log($"[TownDayFlow] Spawn at {point.name} {player.transform.position}", this);
    }
}
