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

    public void EnterNest()
    {
        if (MoveTo(nestSpawn))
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
            // 나온 자리가 들어가기 지점 안이어도, 그 자리를 한 번 벗어나기 전에는 안내(E)가 뜨지 않게 한다.
            TownInteractor interactor = player != null ? player.GetComponent<TownInteractor>() : null;
            if (interactor != null)
            {
                interactor.SuppressUntilExit(townNestInteractable);
            }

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
        if (keyboard != null && keyboard.nKey.wasPressedThisFrame)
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

    private bool MoveTo(Transform point)
    {
        if (player == null || point == null)
        {
            Debug.LogWarning("[NestRoom] player 또는 이동 지점이 연결되지 않았습니다.", this);
            return false;
        }

        player.Teleport(point.position + Vector3.up * standHeight, point.rotation);
        if (townCamera != null)
        {
            townCamera.Snap();
        }

        return true;
    }
}
