using UnityEngine;

// TEMP: 마을에서 재웅의 PlayerController로 다람쥐를 움직일 때 마을 쪽 기능과 이어 준다.
// - TownInputLock이 걸린 동안(대화·상점·창고·개조·취침 연출)과 대화 직후 점프 막는 시간에는 PlayerInputReader를 꺼서
//   입력을 0으로 만든다(꺼진 리더는 빈 입력을 돌려준다). 중력과 감속은 PlayerController가 계속 처리한다.
// - 수평 속도와 실제 점프 상태를 마을 Animator에 전달한다.
// 순간 이동(둥지 출입·기상)은 계속 TownPlayerTemp.Teleport를 쓴다. 이 컴포넌트를 끄면 TownPlayerTemp로 돌아가도록 다시 켜 준다.
// PlayerController.Update가 입력을 읽기 전에 리더를 켜고 끄도록 먼저 실행한다.
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(PlayerController), typeof(PlayerInputReader))]
public class TownPlayerControllerLink_TEMP : MonoBehaviour
{
    [Tooltip("다람쥐 모델의 Animator. 파라미터: IsMoving(bool). 비어 있으면 애니메이션을 건드리지 않는다.")]
    [SerializeField] private Animator animator;
    [Tooltip("이 속도(m/s)보다 빠르면 달리기 애니메이션을 켠다.")]
    [SerializeField, Min(0f)] private float movingSpeedThreshold = 0.2f;
    [Tooltip("마을 임시 이동 스크립트. 이 컴포넌트가 켜져 있는 동안 꺼 둔다.")]
    [SerializeField] private TownPlayerTemp townPlayerTemp;

    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int AirPhaseHash = Animator.StringToHash("AirPhase");

    private PlayerController controller;
    private PlayerInputReader inputReader;
    private int unlockedFrame = -1;
    private bool wasBlocked;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        inputReader = GetComponent<PlayerInputReader>();
    }

    private void OnEnable()
    {
        controller.enabled = true;
        if (townPlayerTemp != null)
        {
            townPlayerTemp.enabled = false;
        }
    }

    private void OnDisable()
    {
        if (animator != null && animator.isActiveAndEnabled)
            animator.SetInteger(AirPhaseHash, 0);

        if (inputReader != null)
        {
            inputReader.enabled = true;
        }

        if (controller != null)
        {
            controller.enabled = false;
        }

        if (townPlayerTemp != null)
        {
            townPlayerTemp.enabled = true;
        }
    }

    private void Update()
    {
        bool blocked = TownInputLock.IsLocked || TownPlayerTemp.IsJumpBlocked;
        if (blocked)
        {
            wasBlocked = true;
        }
        else if (wasBlocked)
        {
            // 잠금을 푼 E/Space 입력이 같은 프레임에 점프로 읽히지 않게 한 프레임 더 막는다.
            wasBlocked = false;
            unlockedFrame = Time.frameCount;
        }

        bool allowInput = !blocked && Time.frameCount != unlockedFrame;
        if (inputReader.enabled != allowInput)
        {
            inputReader.enabled = allowInput;
        }
    }

    private void LateUpdate()
    {
        if (animator == null)
        {
            return;
        }

        Vector3 velocity = controller.HorizontalVelocity;
        velocity.y = 0f;
        animator.SetBool(IsMovingHash, velocity.sqrMagnitude > movingSpeedThreshold * movingSpeedThreshold);
        int airPhase = 0;
        if (controller.Machine.Current is PlayerAirborneState)
            airPhase = controller.VerticalVelocity > 0f ? 1 : 2;
        animator.SetInteger(AirPhaseHash, airPhase);
    }
}
