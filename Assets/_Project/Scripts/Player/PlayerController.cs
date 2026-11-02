using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(PlayerInputReader))]
public class PlayerController : MonoBehaviour
{
    [SerializeField, Min(0f)] private float moveSpeed = 5.5f;
    [SerializeField, Min(0f)] private float sneakSpeed = 3f;
    [SerializeField, Min(0f)] private float dashSpeed = 10f;
    [SerializeField, Min(0.01f)] private float dashDuration = 0.2f;
    [SerializeField, Min(0f)] private float dashCooldown = 1.5f;
    [SerializeField, Min(0f)] private float jumpHeight = 1f;
    [SerializeField] private float gravity = -20f;
    [SerializeField, Min(0f)] private float turnSpeed = 720f;
    [SerializeField] private float groundStickVelocity = -2f;
    [SerializeField] private Transform movementReference;

    private CharacterController character;
    private PlayerInputReader inputReader;
    private float nextDashTime;

    public StateMachine<PlayerController> Machine { get; private set; }
    public MoveInput CurrentInput { get; private set; }
    public string CurrentStateName => Machine?.CurrentStateName ?? string.Empty;
    public bool IsQuiet => Machine?.Current is PlayerGroundedState && CurrentInput.SneakHeld;
    public bool IsGrounded => character.isGrounded;
    public float GroundedSpeed => CurrentInput.SneakHeld ? sneakSpeed : moveSpeed;
    public float DashSpeed => dashSpeed;
    public float DashDuration => dashDuration;
    public float Gravity => gravity;
    public float GroundStickVelocity => groundStickVelocity;
    public bool CanDash => Time.time >= nextDashTime;
    public float DashCooldownRemaining => Mathf.Max(0f, nextDashTime - Time.time);
    public float VerticalVelocity { get; internal set; }
    public float AirborneSpeed { get; internal set; }

    public Vector3 MoveDirection
    {
        get
        {
            var forward = Vector3.forward;
            if (movementReference != null)
            {
                forward = Vector3.ProjectOnPlane(movementReference.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.0001f)
                    forward = Vector3.Cross(movementReference.right, Vector3.up);
                forward.Normalize();
            }

            var right = Vector3.Cross(Vector3.up, forward);
            return Vector3.ClampMagnitude(right * CurrentInput.Move.x + forward * CurrentInput.Move.y, 1f);
        }
    }

    private void Awake()
    {
        character = GetComponent<CharacterController>();
        inputReader = GetComponent<PlayerInputReader>();
        AirborneSpeed = moveSpeed;
        Machine = new StateMachine<PlayerController>();
        Machine.Register(new PlayerGroundedState(this));
        Machine.Register(new PlayerAirborneState(this));
        Machine.Register(new PlayerDashState(this));
        Machine.Start<PlayerGroundedState>();
    }

    private void Update()
    {
        CurrentInput = inputReader.Read();
        Machine.Tick(Time.deltaTime);
    }

    internal void BeginJump()
    {
        AirborneSpeed = GroundedSpeed;
        VerticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
    }

    internal void BeginDash()
    {
        nextDashTime = Time.time + dashCooldown;
        AirborneSpeed = dashSpeed;
        VerticalVelocity = groundStickVelocity;
    }

    internal void Move(Vector3 horizontalVelocity, float deltaTime)
    {
        var flags = character.Move((horizontalVelocity + Vector3.up * VerticalVelocity) * deltaTime);
        if ((flags & CollisionFlags.Above) != 0 && VerticalVelocity > 0f)
            VerticalVelocity = 0f;

        if (horizontalVelocity.sqrMagnitude > 0.0001f)
        {
            var target = Quaternion.LookRotation(horizontalVelocity, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * deltaTime);
        }
    }
}
