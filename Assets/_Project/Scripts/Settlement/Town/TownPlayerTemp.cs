using UnityEngine;
using UnityEngine.InputSystem;

// TEMP: 마을에서 WASD로 걸어 다니는 다람쥐. Space 점프, 왼쪽 Shift 대시(값은 재웅 PlayerController와 같다). 애니메이션은 Idle/Run뿐이다.
// 이동 방향은 카메라의 수평 방향 기준이다(W = 화면 위쪽). 나중에 재웅의 PlayerController로 교체한다.
[RequireComponent(typeof(CharacterController))]
public class TownPlayerTemp : MonoBehaviour
{
    [Tooltip("이동 방향의 기준이 되는 카메라. 비어 있으면 월드 +Z를 앞으로 본다.")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField, Min(0f)] private float moveSpeed = 5f;
    [Tooltip("이동 방향으로 회전하는 속도(도/초).")]
    [SerializeField, Min(0f)] private float rotateSpeed = 720f;
    [Tooltip("몸 방향과 이동 방향의 일치도(-1~1)가 이 값 이하면 멈춰서 돌기만 하고, 1이면 최고 속도다. 높일수록 제자리에서 더 많이 돈 뒤 출발한다.")]
    [SerializeField, Range(-1f, 0.95f)] private float turnMoveThreshold = 0.3f;
    [SerializeField] private float gravity = -20f;

    [Header("Jump (Space) — 재웅 PlayerController 값과 같다")]
    [SerializeField, Min(0f)] private float jumpHeight = 1.2f;
    [Tooltip("떨어지는 동안 중력 배율.")]
    [SerializeField, Min(1f)] private float fallGravityMultiplier = 1.6f;
    [SerializeField, Min(0.1f)] private float maxFallSpeed = 25f;
    [Tooltip("점프 버튼을 일찍 떼면 상승 속도에 곱한다.")]
    [SerializeField, Range(0f, 1f)] private float jumpCutMultiplier = 0.5f;
    [Tooltip("땅에서 떠난 뒤에도 점프가 먹히는 시간(초).")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
    [Tooltip("착지 전에 누른 점프를 기억하는 시간(초).")]
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;

    [Header("Dash (Left Shift) — 재웅 PlayerController 값과 같다")]
    [SerializeField, Min(0f)] private float dashSpeed = 10f;
    [SerializeField, Min(0.01f)] private float dashDuration = 0.2f;
    [SerializeField, Min(0f)] private float dashCooldown = 1.5f;

    [Header("Animation")]
    [Tooltip("다람쥐 모델의 Animator. 비어 있으면 애니메이션을 건드리지 않는다. 파라미터: IsMoving(bool).")]
    [SerializeField] private Animator animator;

    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

    private CharacterController controller;
    private ItemEquipment equipment;
    private float verticalVelocity;
    private bool debugLockHeld;
    private float lastGroundedTime;
    private bool coyoteAvailable;
    private bool jumpCutAvailable;
    private bool jumpAwaitingLanding;
    private float jumpBufferTimer;
    private float dashTimer;
    private float nextDashTime;
    private Vector3 dashDirection = Vector3.forward;

    // 이 시각(Time.time) 전까지는 점프 입력을 무시한다. 대화를 Space로 닫은 직후 점프가 나가지 않게 한다.
    private static float jumpBlockedUntil;

    // 지금부터 seconds 동안 점프 입력을 막는다. 이미 더 길게 막혀 있으면 그대로 둔다.
    public static void BlockJump(float seconds)
    {
        jumpBlockedUntil = Mathf.Max(jumpBlockedUntil, Time.time + Mathf.Max(0f, seconds));
    }

    // 지금 점프가 막혀 있는지. 재웅 PlayerController로 움직일 때 TownPlayerControllerLink_TEMP가 쓴다.
    public static bool IsJumpBlocked => Time.time < jumpBlockedUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetJumpBlock()
    {
        jumpBlockedUntil = 0f;
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        equipment = GetComponent<ItemEquipment>();
    }

    private void Update()
    {
        // 잠금 중에는 이동·점프·대시 입력을 모두 무시한다. 중력은 계속 적용한다.
        bool locked = TownInputLock.IsLocked;
        Vector3 direction = locked ? Vector3.zero : ReadMoveDirection();
        Keyboard keyboard = Keyboard.current;
        bool jumpPressed = !locked && Time.time >= jumpBlockedUntil && keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
        bool jumpHeld = !locked && keyboard != null && keyboard.spaceKey.isPressed;
        bool dashPressed = !locked && keyboard != null && keyboard.leftShiftKey.wasPressedThisFrame;
        float dt = Time.deltaTime;

        bool grounded = controller.isGrounded;
        if (grounded)
        {
            lastGroundedTime = Time.time;
            coyoteAvailable = true;
        }

        if (grounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
            jumpCutAvailable = false;
        }

        // 점프: 땅에서 떠난 직후(coyote)와 착지 직전(buffer) 입력도 받아 준다.
        jumpBufferTimer = jumpPressed ? jumpBufferTime : Mathf.Max(0f, jumpBufferTimer - dt);
        bool canJump = grounded || (coyoteAvailable && Time.time - lastGroundedTime <= coyoteTime);
        if (jumpBufferTimer > 0f && canJump)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * CarriedWeightEffects.JumpHeight * -2f * gravity);
            if (verticalVelocity > 0f)
            {
                jumpAwaitingLanding = true;
                JumpSounds.StartJump();
            }
            jumpBufferTimer = 0f;
            coyoteAvailable = false;
            jumpCutAvailable = true;
        }

        // 점프 버튼을 일찍 떼면 상승을 줄인다.
        if (jumpCutAvailable && verticalVelocity > 0f && !jumpHeld)
        {
            verticalVelocity *= jumpCutMultiplier;
            jumpCutAvailable = false;
        }

        float gravityScale = verticalVelocity < 0f ? fallGravityMultiplier : 1f;
        verticalVelocity = Mathf.Max(verticalVelocity + gravity * gravityScale * dt, -maxFallSpeed);

        // 대시: 입력 방향(없으면 보는 방향)으로 짧게 돌진한다.
        if (dashPressed && dashTimer <= 0f && Time.time >= nextDashTime)
        {
            Vector3 dashDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
            dashDir.y = 0f;
            dashDirection = dashDir.sqrMagnitude > 0.0001f ? dashDir.normalized : Vector3.forward;
            dashTimer = dashDuration;
            nextDashTime = Time.time + dashCooldown;
            transform.rotation = Quaternion.LookRotation(dashDirection, Vector3.up);
        }

        bool dashing = dashTimer > 0f;
        Vector3 velocity;
        if (dashing)
        {
            dashTimer -= dt;
            velocity = dashDirection * dashSpeed;
        }
        else
        {
            // 땅에서는 몸이 가려는 방향을 충분히 향한 만큼만 앞으로 간다. 방향을 급히 꺾을 때 옆으로 미끄러지며 큰 호를 그리는 것을 막는다.
            float speedFactor = 1f;
            if (grounded && direction.sqrMagnitude > 0.0001f)
            {
                float alignment = Vector3.Dot(transform.forward, direction.normalized);
                speedFactor = Mathf.Clamp01(Mathf.InverseLerp(turnMoveThreshold, 1f, alignment));
            }

            velocity = direction * (moveSpeed * speedFactor);
        }

        ItemEquipment activeEquipment = equipment != null && equipment.isActiveAndEnabled ? equipment : null;
        if (activeEquipment != null)
            velocity *= activeEquipment.SpeedMultiplier;
        velocity *= CarriedWeightEffects.Speed;
        velocity.y = verticalVelocity;
        Vector3 before = transform.position;
        controller.Move(velocity * dt);
        bool landed = !grounded && controller.isGrounded && verticalVelocity < 0f;
        bool lightStepDown = landed && !jumpAwaitingLanding;
        if (landed && jumpAwaitingLanding) JumpSounds.Land();
        if (activeEquipment != null)
            activeEquipment.RecordMovement((grounded || lightStepDown) && controller.isGrounded && verticalVelocity <= 0f && !jumpAwaitingLanding
                ? Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude : 0f);
        if (landed) jumpAwaitingLanding = false;

        bool moving = direction.sqrMagnitude > 0.0001f || dashing;
        if (moving && !dashing)
        {
            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, rotateSpeed * Time.deltaTime);
        }

        if (animator != null)
        {
            animator.SetBool(IsMovingHash, moving);
        }
    }

    // 순간 이동(둥지 출입, 취침 후 기상). CharacterController가 켜진 채로 위치를 바꾸면 되돌아갈 수 있어
    // 잠시 끄고 옮긴 뒤 다시 켠다. 낙하 속도는 0으로 초기화한다.
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        if (controller == null)
        {
            controller = GetComponent<CharacterController>();
        }

        bool wasEnabled = controller.enabled;
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = wasEnabled;
        verticalVelocity = 0f;
        jumpAwaitingLanding = false;
        dashTimer = 0f;
        jumpBufferTimer = 0f;
        jumpCutAvailable = false;
        coyoteAvailable = false;
    }

    private void OnDisable()
    {
        // 디버그로 건 잠금이 남지 않게 한다.
        if (debugLockHeld)
        {
            debugLockHeld = false;
            TownInputLock.Unlock();
        }
    }

    private Vector3 ReadMoveDirection()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return Vector3.zero;
        }

        float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        float z = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        if (x == 0f && z == 0f)
        {
            return Vector3.zero;
        }

        Vector3 forward = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = Vector3.forward;
        }

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        Vector3 direction = forward * z + right * x;
        return direction.sqrMagnitude > 1f ? direction.normalized : direction;
    }

    // TEMP/Debug: TownInputLock 동작 확인용. 호출할 때마다 잠금을 걸거나 푼다.
    [ContextMenu("Toggle Lock (Debug)")]
    private void ToggleLockDebug()
    {
        if (debugLockHeld)
        {
            debugLockHeld = false;
            TownInputLock.Unlock();
        }
        else
        {
            debugLockHeld = true;
            TownInputLock.Lock();
        }

        Debug.Log($"[Town] Debug lock {(debugLockHeld ? "ON" : "OFF")} (IsLocked={TownInputLock.IsLocked})", this);
    }
}
