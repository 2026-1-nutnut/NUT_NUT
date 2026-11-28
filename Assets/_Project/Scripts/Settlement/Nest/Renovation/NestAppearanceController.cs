using System.Collections;
using UnityEngine;

// 둥지 외형(크기)과 가구 배치를 NestState의 업그레이드 레벨에 맞춘다.
// - 지붕 수리(roof_repair): HouseShell_TEMP 크기 = roofRepairScale^레벨. 침대·작업대 크기는 그대로.
// - 창고 확장(storage_expand): Storage_TEMP/Visuals 크기 = storageStepScale^레벨. Storage_TEMP 루트 크기는 1.
// - 크기가 바뀔 때마다 침대·창고·작업대를 벽 안쪽 면과의 간격이 기본 상태(레벨 0) 값과 같도록 다시 둔다.
// 씬 시작·재로드에서는 연기 없이 즉시 적용하고, 레벨이 구매로 바뀌면 연기 → scaleDelay → 크기 변경 순서로 적용한다.
// 개조 화면이 열려 있으면 닫힐 때까지 연기 시작을 미룬다.
public class NestAppearanceController : MonoBehaviour
{
    [Header("대상 (셋업 메뉴가 연결)")]
    [SerializeField] private Transform houseShell;
    [SerializeField] private Transform bed;
    [SerializeField] private Transform storage;
    [SerializeField] private Transform storageVisuals;
    [SerializeField] private Transform workbench;
    [SerializeField] private Transform workbenchPoint;
    [SerializeField] private RoofHideZone_TEMP roofHideZone;
    [SerializeField] private ParticleSystem houseSmoke;
    [SerializeField] private ParticleSystem storageSmoke;
    [SerializeField] private TownPlayerTemp player;
    [Tooltip("개조 화면. 열려 있으면 닫힐 때까지 연기 시작을 미룬다.")]
    [SerializeField] private RenovationController renovation;

    [Header("크기")]
    [SerializeField, Min(1f)] private float roofRepairScale = 1.3f;
    [SerializeField, Min(1f)] private float storageStepScale = 1.3f;
    [Tooltip("연기가 시작된 뒤 크기를 바꾸기까지의 시간(초).")]
    [SerializeField, Min(0f)] private float scaleDelay = 0.25f;
    [Tooltip("개조 화면이 닫힌 뒤 연기 시작까지 추가로 멈추는 시간(초). 기본 0(W2-5: 멈춤은 개조 화면이 열린 채로 한다). 값을 키우면 닫힌 뒤 지연되고 그 동안 조작이 잠긴다.")]
    [SerializeField, Min(0f)] private float smokeDelayAfterClose = 0f;
    [Tooltip("집 연기 링 반지름 = 새 바닥 반지름 × 이 값.")]
    [SerializeField, Range(0.1f, 1.2f)] private float houseSmokeRadiusRatio = 0.9f;
    [Tooltip("창고 연기 상자가 창고보다 넓은 여유(m).")]
    [SerializeField, Min(0f)] private float storageSmokePadding = 0.4f;

    [Header("배치 방식")]
    [Tooltip("켜면 침대·창고·작업대를 원형 공식으로 다시 두지 않고 씬에 놓인 위치·방향을 쓴다(실제 둥지 모델용). 지붕 수리로 집이 커지면 둥지 중심 기준 위치만 같은 배율로 넓힌다.")]
    [SerializeField] private bool keepScenePlacement;

    [Header("기본 상태(레벨 0) 값 — 셋업 메뉴가 씬에서 읽어 채운다")]
    [SerializeField] private float baseInnerRadius = 6f;        // 벽 안쪽 면 반지름
    [SerializeField] private float baseRoofHideRadius = 6.5f;
    [SerializeField] private Vector3 storageDirection = Vector3.right; // 둥지 중심 → 창고 방향(로컬 XZ). 침대는 반대쪽.
    [SerializeField] private float bedWallGap = 1.5f;
    [SerializeField] private float bedHalfDepth = 1f;
    [SerializeField] private float storageWallGap = 2f;
    [SerializeField] private float storageHalfDepth = 0.5f;
    [SerializeField] private float storageHalfWidth = 0.8f;
    [SerializeField] private Vector3 storageBodySize = new Vector3(1.6f, 1.5f, 1f);
    [SerializeField] private float workbenchWallGap = 1f;
    [SerializeField] private float workbenchHalfDepth = 0.4f;
    [SerializeField] private float workbenchBoundRadius = 0.81f;
    [SerializeField] private float workbenchSideClearance = 1.25f;
    [SerializeField] private float workbenchSideSign = 1f;
    [SerializeField] private float standHeight = 1.05f;

    [Header("TEMP: Set Levels (컨텍스트 메뉴, Play 중에만)")]
    [SerializeField, Range(0, 2)] private int debugStorageLevel;
    [SerializeField, Range(0, 1)] private int debugRoofLevel;

    private NestState subscribedState;
    private Coroutine sequence;
    private bool pendingHouseSmoke;
    private bool pendingStorageSmoke;
    private bool holdsLock;
    private bool baseCaptured;
    private Vector3 bedBasePosition;
    private Vector3 storageBasePosition;
    private Vector3 workbenchBasePosition;

    public float HouseScale { get; private set; } = 1f;
    public float StorageScale { get; private set; } = 1f;

    private void OnEnable()
    {
        Subscribe(NestStateProvider.Current);
        ApplyCurrentLevels();
    }

    private void Start()
    {
        ApplyCurrentLevels();
    }

    private void OnDisable()
    {
        if (sequence != null)
        {
            StopCoroutine(sequence);
            sequence = null;
        }

        pendingHouseSmoke = false;
        pendingStorageSmoke = false;
        ReleaseLock();
        Subscribe(null);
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

    private void Subscribe(NestState state)
    {
        if (ReferenceEquals(subscribedState, state))
        {
            return;
        }

        if (subscribedState != null)
        {
            subscribedState.OnUpgradeLevelChanged -= HandleLevelChanged;
        }

        subscribedState = state;
        if (subscribedState != null)
        {
            subscribedState.OnUpgradeLevelChanged += HandleLevelChanged;
        }
    }

    private void HandleLevelChanged(string id, int level)
    {
        if (id == NestUpgradeIds.RoofRepair)
        {
            pendingHouseSmoke = true;
        }
        else if (id == NestUpgradeIds.StorageExpand)
        {
            pendingStorageSmoke = true;
        }
        else
        {
            return;
        }

        // 구매 뒤 화면을 닫는 설정이고 개조 화면이 열려 있으면: 화면이 닫힐 때까지 → smokeDelayAfterClose 멈춤 → 연기.
        // 이 연출 동안 조작을 잠근다(받은 즉시 한 번만 걸고, 크기가 바뀐 직후 한 번만 푼다).
        // 설정이 꺼져 있으면 기존처럼 지연·잠금 없이 바로 연기를 시작한다.
        bool staged = renovation != null && renovation.CloseScreenOnUpgrade && renovation.IsOpen;
        if (staged)
        {
            AcquireLock();
        }

        // 재생 중에 또 바뀌면 연기를 다시 시작하고 최신 레벨로 적용한다(잠금은 이미 걸려 있으면 그대로 하나).
        if (sequence != null)
        {
            StopCoroutine(sequence);
        }

        sequence = StartCoroutine(PlaySequence(staged));
    }

    private IEnumerator PlaySequence(bool staged)
    {
        if (staged)
        {
            while (renovation != null && renovation.IsOpen)
            {
                yield return null;
            }

            Debug.Log($"[NestAppearance] Screen closed t={Time.time:0.000}", this);
            if (smokeDelayAfterClose > 0f)
            {
                yield return new WaitForSeconds(smokeDelayAfterClose);
            }
        }

        NestState state = NestStateProvider.Current;
        int roofLevel = state.GetLevel(NestUpgradeIds.RoofRepair);
        int storageLevel = state.GetLevel(NestUpgradeIds.StorageExpand);

        bool house = pendingHouseSmoke;
        bool storageFx = pendingStorageSmoke;
        pendingHouseSmoke = false;
        pendingStorageSmoke = false;

        if (house)
        {
            ConfigureHouseSmoke(Mathf.Pow(roofRepairScale, roofLevel));
            Restart(houseSmoke);
        }

        if (storageFx)
        {
            ConfigureStorageSmoke(Mathf.Pow(storageStepScale, storageLevel));
            Restart(storageSmoke);
        }

        Debug.Log($"[NestAppearance] Smoke start t={Time.time:0.000} (house={house}, storage={storageFx})", this);
        yield return new WaitForSeconds(scaleDelay);

        ApplyCurrentLevels();
        Debug.Log($"[NestAppearance] Apply t={Time.time:0.000} house x{HouseScale:0.###}, storage x{StorageScale:0.###}", this);
        sequence = null;
        ReleaseLock();
    }

    private void ApplyCurrentLevels()
    {
        NestState state = NestStateProvider.Current;
        Apply(state.GetLevel(NestUpgradeIds.StorageExpand), state.GetLevel(NestUpgradeIds.RoofRepair));
    }

    // 외형만 즉시 적용한다(연기 없음).
    private void Apply(int storageLevel, int roofLevel)
    {
        HouseScale = Mathf.Pow(roofRepairScale, Mathf.Max(0, roofLevel));
        StorageScale = Mathf.Pow(storageStepScale, Mathf.Max(0, storageLevel));
        float innerRadius = baseInnerRadius * HouseScale;

        if (houseShell != null)
        {
            houseShell.localScale = Vector3.one * HouseScale;
        }

        if (roofHideZone != null)
        {
            roofHideZone.Radius = baseRoofHideRadius * HouseScale;
        }

        if (storageVisuals != null)
        {
            storageVisuals.localScale = Vector3.one * StorageScale;
        }

        if (keepScenePlacement)
        {
            ApplyScenePlacement();
            Physics.SyncTransforms();
            UnstickPlayer(innerRadius);
            return;
        }

        Vector3 dir = Flat(storageDirection);

        // 침대와 창고: 중심을 지나는 한 직선 위에서 서로 마주 본다. 벽 안쪽 면과의 간격은 기본값 유지.
        if (bed != null)
        {
            bed.localPosition = SetXZ(bed.localPosition, -dir * (innerRadius - bedWallGap - bedHalfDepth));
            bed.localRotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        if (storage != null)
        {
            storage.localPosition = SetXZ(storage.localPosition, dir * (innerRadius - storageWallGap - storageHalfDepth * StorageScale));
            storage.localRotation = Quaternion.LookRotation(-dir, Vector3.up);
        }

        // 작업대: 창고 옆 벽 쪽. 벽 간격은 기본값 유지, 창고(현재 크기)와는 옆으로 비켜 둔다.
        if (workbench != null)
        {
            Vector3 side = Vector3.Cross(Vector3.up, dir) * workbenchSideSign;
            float distance = innerRadius - workbenchWallGap - workbenchHalfDepth;
            float offset = storageHalfWidth * StorageScale + workbenchBoundRadius + workbenchSideClearance;
            float along = Mathf.Sqrt(Mathf.Max(0f, distance * distance - offset * offset));
            Vector3 position = dir * along + side * offset;
            workbench.localPosition = SetXZ(workbench.localPosition, position);
            workbench.localRotation = Quaternion.LookRotation(-position.normalized, Vector3.up);
        }

        Physics.SyncTransforms();
        UnstickPlayer(innerRadius);
    }

    // 씬 배치 유지: 처음 적용할 때의 로컬 위치(레벨 0 배치)를 기억해 두고, XZ만 집 배율로 넓힌다. 방향은 건드리지 않는다.
    private void ApplyScenePlacement()
    {
        if (!baseCaptured)
        {
            baseCaptured = true;
            bedBasePosition = bed != null ? bed.localPosition : Vector3.zero;
            storageBasePosition = storage != null ? storage.localPosition : Vector3.zero;
            workbenchBasePosition = workbench != null ? workbench.localPosition : Vector3.zero;
        }

        if (bed != null)
        {
            bed.localPosition = SetXZ(bed.localPosition, bedBasePosition * HouseScale);
        }

        if (storage != null)
        {
            storage.localPosition = SetXZ(storage.localPosition, storageBasePosition * HouseScale);
        }

        if (workbench != null)
        {
            workbench.localPosition = SetXZ(workbench.localPosition, workbenchBasePosition * HouseScale);
        }
    }

    // 플레이어 캡슐이 가구·벽에 끼었거나 벽 밖에 있으면 작업대 앞으로 옮긴다.
    private void UnstickPlayer(float innerRadius)
    {
        if (player == null || workbenchPoint == null)
        {
            return;
        }

        var controller = player.GetComponent<CharacterController>();
        if (controller == null)
        {
            return;
        }

        Vector3 nestLocal = NestRoot.InverseTransformPoint(player.transform.position);
        float flatDistance = new Vector2(nestLocal.x, nestLocal.z).magnitude;
        // 둥지 근처가 아니면(마을에 있으면) 무시한다.
        if (flatDistance > innerRadius + 3f || Mathf.Abs(nestLocal.y) > 5f)
        {
            return;
        }

        bool stuck = flatDistance > innerRadius - controller.radius;
        if (!stuck)
        {
            Vector3 center = player.transform.TransformPoint(controller.center);
            float half = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
            Vector3 top = center + Vector3.up * half;
            Vector3 bottom = center - Vector3.up * half + Vector3.up * 0.1f; // 바닥 접촉은 제외
            Collider[] hits = Physics.OverlapCapsule(bottom, top, controller.radius * 0.95f, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider hit in hits)
            {
                if (hit.transform.IsChildOf(player.transform))
                {
                    continue;
                }

                stuck = true;
                break;
            }
        }

        if (!stuck)
        {
            return;
        }

        Vector3 target = workbenchPoint.position;
        Vector3 look = workbench != null ? workbench.position - target : Vector3.forward;
        look.y = 0f;
        Quaternion rotation = look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look, Vector3.up) : player.transform.rotation;
        player.Teleport(target + Vector3.up * standHeight, rotation);
        Debug.Log("[NestAppearance] 플레이어가 가구·벽에 끼어 작업대 앞으로 옮겼습니다.", this);
    }

    private Transform NestRoot => houseShell != null && houseShell.parent != null ? houseShell.parent : transform;

    private void ConfigureHouseSmoke(float houseScale)
    {
        if (houseSmoke == null)
        {
            return;
        }

        ParticleSystem.ShapeModule shape = houseSmoke.shape;
        shape.radius = baseInnerRadius * houseScale * houseSmokeRadiusRatio;
    }

    private void ConfigureStorageSmoke(float storageScale)
    {
        if (storageSmoke == null)
        {
            return;
        }

        ParticleSystem.ShapeModule shape = storageSmoke.shape;
        Vector3 size = storageBodySize * storageScale;
        shape.scale = new Vector3(size.x + storageSmokePadding, size.y, size.z + storageSmokePadding);
        shape.position = new Vector3(0f, size.y * 0.5f, 0f);
    }

    private static void Restart(ParticleSystem system)
    {
        if (system == null)
        {
            return;
        }

        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        system.Play(true);
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.right;
    }

    private static Vector3 SetXZ(Vector3 original, Vector3 xz)
    {
        return new Vector3(xz.x, original.y, xz.z);
    }

    // TEMP: NestState를 거치지 않고 외형만 즉시 적용한다(연기 없음). 씬의 기본 배치를 지키기 위해 Play 중에만 동작한다.
    [ContextMenu("TEMP: Set Levels")]
    private void DebugSetLevels()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[NestAppearance] TEMP: Set Levels는 Play 중에만 동작합니다(씬의 기본 배치를 바꾸지 않게).", this);
            return;
        }

        Apply(debugStorageLevel, debugRoofLevel);
        Debug.Log($"[NestAppearance] TEMP Set Levels: storage {debugStorageLevel}, roof {debugRoofLevel}", this);
    }
}
