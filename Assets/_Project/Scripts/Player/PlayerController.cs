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
    private PlayerPusher playerPusher;
    private ItemEquipment equipment;
    private float nextDashTime;
    private readonly RaycastHit[] groundHits = new RaycastHit[8];

    public StateMachine<PlayerController> Machine { get; private set; }

    private PlayerPushState pushState;
    public MoveInput CurrentInput { get; private set; }
    public string CurrentStateName => Machine?.CurrentStateName ?? string.Empty;
    public PlayerPusher Pusher => playerPusher;
    public bool IsQuiet => Machine?.Current is PlayerGroundedState && CurrentInput.SneakHeld;
    public bool IsGrounded => character.isGrounded || HasGroundContact();
    public float GroundedSpeed => CurrentInput.SneakHeld ? sneakSpeed : moveSpeed;
    public float DashSpeed => dashSpeed;
    public float DashDuration => dashDuration;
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
            if (movementReference != null) // 카메라가 보는 방향에서 위아래 성분(Y)을 제거하고, 남은 수평 방향(XZ)을 W의 이동 방향으로 쓰는 거야.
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
        playerPusher = GetComponent<PlayerPusher>();
        equipment = GetComponent<ItemEquipment>();
        AirborneSpeed = moveSpeed;
        Machine = new StateMachine<PlayerController>();
        Machine.Register(new PlayerGroundedState(this));
        Machine.Register(new PlayerAirborneState(this));
        Machine.Register(new PlayerDashState(this));
        pushState = new PlayerPushState(this);
        Machine.Register(pushState);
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

    private bool HasGroundContact()
    {
        // Skin-width separation can make isGrounded flicker between very short Move calls.
        var bounds = character.bounds;
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.z);
        var origin = bounds.center - Vector3.up * (bounds.extents.y - radius);
        float probeRadius = Mathf.Max(0.01f, radius - character.skinWidth);
        int count = Physics.SphereCastNonAlloc(origin, probeRadius, Vector3.down, groundHits,
            character.skinWidth * 2f + 0.01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float minimumUp = Mathf.Cos(character.slopeLimit * Mathf.Deg2Rad);
        for (int i = 0; i < count; i++)
        {
            if (groundHits[i].collider != character && Vector3.Dot(groundHits[i].normal, Vector3.up) >= minimumUp)
                return true;
        }

        return false;
    }

    internal void Move(Vector3 horizontalVelocity, float deltaTime)
    {
        Move(horizontalVelocity, deltaTime, VerticalVelocity);
    }

    internal void MoveWithGravity(Vector3 horizontalVelocity, float deltaTime)
    {
        float initialVelocity = VerticalVelocity;
        VerticalVelocity += gravity * deltaTime;
        Move(horizontalVelocity, deltaTime, (initialVelocity + VerticalVelocity) * 0.5f);
    }

    private void Move(Vector3 horizontalVelocity, float deltaTime, float verticalMoveVelocity)
    {
        if (equipment == null) equipment = GetComponent<ItemEquipment>();
        var activeEquipment = equipment != null && equipment.isActiveAndEnabled ? equipment : null;
        if (activeEquipment != null) horizontalVelocity *= activeEquipment.SpeedMultiplier;
        var before = transform.position;
        var flags = character.Move((horizontalVelocity + Vector3.up * verticalMoveVelocity) * deltaTime);
        if (activeEquipment != null)
            activeEquipment.RecordMovement(Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude);
        if ((flags & CollisionFlags.Above) != 0 && VerticalVelocity > 0f)
            VerticalVelocity = 0f;

        if (horizontalVelocity.sqrMagnitude > 0.0001f)
        {
            var target = Quaternion.LookRotation(horizontalVelocity, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * deltaTime);
        }
    }

    internal void PreparePush(Pushable target, Vector3 direction){
        pushState.SetTarget(target, direction);
    }
}
