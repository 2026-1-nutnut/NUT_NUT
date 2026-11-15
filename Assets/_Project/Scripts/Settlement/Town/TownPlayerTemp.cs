using UnityEngine;
using UnityEngine.InputSystem;

// TEMP: 마을에서 WASD로 걸어 다니는 캡슐. 점프·대시·애니메이션은 없다.
// 이동 방향은 카메라의 수평 방향 기준이다(W = 화면 위쪽). 나중에 재웅의 PlayerController로 교체한다.
[RequireComponent(typeof(CharacterController))]
public class TownPlayerTemp : MonoBehaviour
{
    [Tooltip("이동 방향의 기준이 되는 카메라. 비어 있으면 월드 +Z를 앞으로 본다.")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField, Min(0f)] private float moveSpeed = 5f;
    [Tooltip("이동 방향으로 회전하는 속도(도/초).")]
    [SerializeField, Min(0f)] private float rotateSpeed = 720f;
    [SerializeField] private float gravity = -20f;

    private CharacterController controller;
    private float verticalVelocity;
    private bool debugLockHeld;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        // 잠금 중에는 수평 입력만 무시한다. 중력은 계속 적용한다.
        Vector3 direction = TownInputLock.IsLocked ? Vector3.zero : ReadMoveDirection();

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = direction * moveSpeed;
        velocity.y = verticalVelocity;
        controller.Move(velocity * Time.deltaTime);

        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, rotateSpeed * Time.deltaTime);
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
