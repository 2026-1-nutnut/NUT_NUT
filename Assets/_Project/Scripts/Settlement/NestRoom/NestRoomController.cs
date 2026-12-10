using UnityEngine;
using UnityEngine.InputSystem;

// 마을 ↔ 둥지 내부(NestInterior_TEMP) 이동. 둥지 내부는 같은 03_Settlement 씬의 땅 바깥 공간이다(씬 전환 없음).
// 이동: 마을 InteractPoint_Nest의 E → 진입, 둥지 InteractPoint_NestExit의 E → 복귀, 디버그 N 키 → 토글.
// N 키는 TownInputLock이 잠겨 있으면(패널이 열려 있거나 취침 중) 무시한다.
public class NestRoomController : MonoBehaviour
{
    [SerializeField] private TownPlayerTemp player;
    [SerializeField] private TownCamera townCamera;
    [Tooltip("둥지 안 시작 위치(바닥 높이). 진입·기상 위치.")]
    [SerializeField] private Transform nestSpawn;
    [Tooltip("마을 InteractPoint_Nest 바로 앞 땅 위(NestReturnPoint). 둥지에서 나올 때 여기로 온다.")]
    [SerializeField] private Transform townReturnPoint;
    [Tooltip("마을의 InteractPoint_Nest. E로 둥지에 들어간다.")]
    [SerializeField] private TownInteractable townNestInteractable;
    [Tooltip("둥지 안 InteractPoint_NestExit. E로 마을에 돌아간다.")]
    [SerializeField] private TownInteractable exitInteractable;
    [Tooltip("지점(바닥) 위로 플레이어 중심을 올리는 높이. 캡슐 플레이어의 바닥 기준 높이와 맞춘다.")]
    [SerializeField] private float standHeight = 1.05f;

    [Header("TEMP 디버그")]
    [Tooltip("TEMP: N 키로 마을 ↔ 둥지를 토글한다.")]
    [SerializeField] private bool debugToggleKey = true;

    private bool insideNest;

    public bool IsInsideNest => insideNest;
    public Transform NestSpawnPoint => nestSpawn;

    // 둥지 안의 지정한 바닥 위치·방향에 세운다(기상). cameraInFront면 3인칭 카메라가 다람쥐 앞에서 다람쥐를 본다.
    public void EnterNestAt(Vector3 floorPosition, Quaternion rotation, bool cameraInFront)
    {
        if (Place(floorPosition, rotation, cameraInFront))
        {
            insideNest = true;
            Debug.Log("[NestRoom] Enter nest (wake)", this);
        }
    }

    public void EnterNest() => EnterNest(null);

    // faceTarget이 있으면 NestSpawn 위치에서 그쪽(수평)을 바라보게 선다(기상 시 문 쪽을 보게).
    public void EnterNest(Transform faceTarget)
    {
        Quaternion? facing = null;
        if (faceTarget != null && nestSpawn != null)
        {
            Vector3 direction = faceTarget.position - nestSpawn.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
            {
                facing = Quaternion.LookRotation(direction, Vector3.up);
            }
        }

        if (MoveTo(nestSpawn, facing))
        {
            insideNest = true;
            Debug.Log("[NestRoom] Enter nest", this);
        }
    }

    public void ExitNest()
    {
        if (MoveTo(townReturnPoint))
        {
            insideNest = false;

            Debug.Log("[NestRoom] Exit nest", this);
        }
    }

    private void OnEnable()
    {
        if (townNestInteractable != null)
        {
            townNestInteractable.OnInteracted += HandleEnterInteracted;
        }

        if (exitInteractable != null)
        {
            exitInteractable.OnInteracted += HandleExitInteracted;
        }
    }

    private void OnDisable()
    {
        if (townNestInteractable != null)
        {
            townNestInteractable.OnInteracted -= HandleEnterInteracted;
        }

        if (exitInteractable != null)
        {
            exitInteractable.OnInteracted -= HandleExitInteracted;
        }
    }

    private void Update()
    {
        if (!debugToggleKey || TownInputLock.IsLocked)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.nKey.wasPressedThisFrame && KeyboardBindings.AllowsDebugShortcut(Key.N))
        {
            if (insideNest)
            {
                ExitNest();
            }
            else
            {
                EnterNest();
            }
        }
    }

    private void HandleEnterInteracted(TownInteractable _) => EnterNest();

    private void HandleExitInteracted(TownInteractable _) => ExitNest();

    private bool MoveTo(Transform point, Quaternion? rotationOverride = null)
    {
        if (point == null)
        {
            Debug.LogWarning("[NestRoom] 이동 지점이 연결되지 않았습니다.", this);
            return false;
        }

        return Place(point.position, rotationOverride ?? point.rotation, false);
    }

    private bool Place(Vector3 floorPosition, Quaternion rotation, bool cameraInFront)
    {
        if (player == null)
        {
            Debug.LogWarning("[NestRoom] player가 연결되지 않았습니다.", this);
            return false;
        }

        player.Teleport(floorPosition + Vector3.up * standHeight, rotation);
        if (townCamera != null)
        {
            // 꺼져 있는 TownCamera의 Snap은 카메라를 쿼터뷰 자리로 옮겨 버린다(3인칭 카메라를 쓰는 동안 엉뚱한 시점이 보임).
            if (townCamera.isActiveAndEnabled)
            {
                townCamera.Snap();
            }

            // 3인칭 카메라를 옮긴 다람쥐 뒤로 바로 다시 잡는다. 취침처럼 입력이 잠긴 동안에도 잡아 두어,
            // 암전이 풀릴 때 잠들기 전 시점에서 새 위치로 튀지 않게 한다(TownDayFlow.PlaceAt과 같은 방식).
            if (townCamera.TryGetComponent(out TownThirdPersonCameraLink_TEMP thirdPersonLink))
            {
                if (cameraInFront)
                {
                    thirdPersonLink.SnapInFrontOfTarget();
                }
                else
                {
                    thirdPersonLink.SnapBehindTarget();
                }
            }
        }

        return true;
    }
}
