using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController), typeof(PlayerInputReader))]
public partial class PlayerController : MonoBehaviour
{
    private const float BaseMoveSpeedMultiplier = 1.5f;
    private const float RaidRunThreshold = 0.65f;
    private const float RaidRunTurnBraking = 0.22f;
    private const float RaidRunAirSteering = 0.65f;
    private const float RaidRunAirBraking = 0.2f;

    [SerializeField, Min(0f), Tooltip("Run speed before the shared movement multiplier.")]
    private float moveSpeed = 5.5f;
    [SerializeField, Min(0f)] private float sneakSpeed = 3f;
    [SerializeField, Min(0f)] private float jumpHeight = 1.1f;
    [SerializeField] private float gravity = -26f;
    [SerializeField, Min(0.05f), Tooltip("Scale the player's gravity. Lower values give the same jump height more time in the air.")]
    private float gravityScale = 0.65f;
    [SerializeField, Min(0f)] private float turnSpeed = 720f;
    [SerializeField] private float groundStickVelocity = -2f;
    [SerializeField] private Transform movementReference;
    [SerializeField, Tooltip("Face the camera's horizontal direction during free movement, including while idle.")]
    private bool faceCameraDirection = true;
    [SerializeField, Min(0f), Tooltip("Maximum automatic step height in world meters. Keep this small so furniture requires a jump.")]
    private float automaticStepHeightLimit = 0.05f;

    [Header("Acceleration")]
    [SerializeField, Min(0.01f), Tooltip("Average acceleration from rest to full ground speed (m/s²).")]
    private float groundAcceleration = 46f;
    [SerializeField, Min(0.01f), Tooltip("m/s² when stopping, slowing down or reversing on the ground.")]
    private float groundDeceleration = 64f;
    [SerializeField, Min(0f), Tooltip("Minimum seconds from rest to full run speed. Zero uses ground acceleration alone.")]
    private float runUpTime = 0.6f;
    [SerializeField, Min(0f), Tooltip("Minimum seconds to coast to rest when releasing a full run.")]
    private float runStopTime = 0.18f;
    [SerializeField, Min(0.01f), Tooltip("m/s² of steering in the air.")]
    private float airAcceleration = 20f;
    [SerializeField, Min(0f), Tooltip("m/s² of horizontal braking when no direction is held in the air.")]
    private float airDeceleration = 8f;

    [Header("Jump tuning")]
    [SerializeField, Min(1f), Tooltip("Gravity multiplier while falling (snappier descent).")]
    private float fallGravityMultiplier = 1.65f;
    [SerializeField, Min(0.1f)] private float maxFallSpeed = 25f;
    [SerializeField, Range(0f, 1f), Tooltip("Upward speed is multiplied by this when Jump is released early.")]
    private float jumpCutMultiplier = 0.5f;
    [SerializeField, Min(0f), Tooltip("Seconds after walking off a ledge in which Jump still works.")]
    private float coyoteTime = 0.1f;
    [SerializeField, Min(0f), Tooltip("Seconds a Jump press is remembered before landing.")]
    private float jumpBufferTime = 0.12f;

    private CharacterController character;
    private PlayerInputReader inputReader;
    private PlayerPusher playerPusher;
    private PlayerClimber playerClimber;
    private PlayerInteractor interactor;
    private ItemEquipment equipment;
    private PlayerNoiseEmitter noiseEmitter;
    private ThirdPersonCamera raidLook;
    private Camera raidView;
    private bool carryingRaidJumpMomentum;
    private readonly RaycastHit[] groundHits = new RaycastHit[8];

    public StateMachine<PlayerController> Machine { get; private set; }

    private PlayerPushState pushState;
    private PlayerClimbState climbState;
    private PlayerDoorHangState doorHangState;
    public MoveInput CurrentInput { get; private set; }
    public string CurrentStateName => Machine?.CurrentStateName ?? string.Empty;
    public PlayerPusher Pusher => playerPusher;
    public PlayerClimber Climber => playerClimber;
    internal bool UseRaidLocomotion { get; private set; } = true;
    internal bool SupportsRaidLocomotion => raidLook != null && raidView != null;
    internal bool IsAcornAiming => raidLook != null && raidLook.IsAcornAiming;
    internal bool IsPlayingAcornShot => raidLook != null && raidLook.IsPlayingAcornShot;
    internal Camera RaidInteractionCamera => UseRaidLocomotion && SupportsRaidLocomotion &&
        raidLook.isActiveAndEnabled && !raidLook.IsFirstPerson && !raidLook.IsPlayingAcornShot ? raidView : null;
    private float RunSpeed => moveSpeed * BaseMoveSpeedMultiplier;
    private bool IsRunning => RunSpeed > 0f && !CurrentInput.SneakHeld &&
        HorizontalVelocity.magnitude >= RunSpeed * RaidRunThreshold;
    internal bool CanGrabClimb { get; private set; }
    public bool IsQuiet => Machine?.Current is PlayerGroundedState && CurrentInput.SneakHeld;
    public bool IsGrounded => character.isGrounded || HasGroundContact();
    public float GroundedSpeed => (CurrentInput.SneakHeld ? sneakSpeed : RunSpeed) * (IsAcornAiming ? 0.5f : 1f);
    public float GroundStickVelocity => groundStickVelocity;
    internal float JumpHeight => jumpHeight;
    private float JumpGravity => gravity * gravityScale;
    internal float JumpHorizontalRange(float rise)
        => RunSpeed * JumpFlightTime(rise);

    internal float JumpFlightTime(float rise)
    {
        float acceleration = JumpGravity;
        if (rise > jumpHeight || acceleration >= 0f) return 0f;
        float upTime = Mathf.Sqrt(2f * jumpHeight / -acceleration);
        float downTime = Mathf.Sqrt(2f * Mathf.Max(0f, jumpHeight - rise) /
            (-acceleration * Mathf.Max(1f, fallGravityMultiplier)));
        return upTime + downTime;
    }
    internal float JumpRiseAt(float elapsed)
    {
        float acceleration = JumpGravity;
        float upTime = Mathf.Sqrt(2f * jumpHeight / -acceleration);
        if (elapsed <= upTime)
            return Mathf.Sqrt(-2f * acceleration * jumpHeight) * elapsed + acceleration * elapsed * elapsed * 0.5f;
        float descent = elapsed - upTime;
        return jumpHeight + acceleration * fallGravityMultiplier * descent * descent * 0.5f;
    }
    public float VerticalVelocity { get; internal set; }
    public float AirborneSpeed { get; internal set; }
    // Planar velocity carried between frames (before the equipment speed multiplier).
    public Vector3 HorizontalVelocity { get; internal set; }
    public float GroundAcceleration => groundAcceleration;
    public float GroundDeceleration => groundDeceleration;
    public float AirAcceleration => airAcceleration;
    public float AirDeceleration => airDeceleration;
    public bool HasBufferedJump => CurrentInput.JumpPressed || jumpBufferTimer > 0f;
    public bool CanCoyoteJump => coyoteAvailable && Time.time - lastGroundedTime <= coyoteTime;
    private float jumpBufferTimer;
    private float lastGroundedTime = float.NegativeInfinity;
    private bool coyoteAvailable;
    private bool jumpCutAvailable;
    private bool jumpAwaitingLanding;
    internal Vector3 WallJumpVelocity { get; set; }
    public float FeetY => character.bounds.min.y;
    // PlayerController
    public float CapsuleRadius => Mathf.Min(character.bounds.extents.x, character.bounds.extents.z);
    public float CapsuleHeight => character.bounds.size.y;
    // PlayerController.cs
    [SerializeField] private LayerMask climbObstacleMask = Physics.DefaultRaycastLayers;
    private readonly Collider[] climbHits = new Collider[16];
    public Vector3 FeetPosition
    {
        get
        {
            var bounds = character.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
    }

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
        character.stepOffset = Mathf.Min(character.stepOffset, automaticStepHeightLimit);
        inputReader = GetComponent<PlayerInputReader>();
        playerPusher = GetComponent<PlayerPusher>();
        playerClimber = GetComponent<PlayerClimber>();
        interactor = GetComponent<PlayerInteractor>();
        if (GameManager.IsRaidScene(gameObject.scene.name) && movementReference != null)
        {
            raidLook = movementReference.GetComponent<ThirdPersonCamera>();
            raidView = movementReference.GetComponent<Camera>();
        }
        if (GetComponent<PlayerDoorGripFeedback>() == null)
            gameObject.AddComponent<PlayerDoorGripFeedback>();
        equipment = GetComponent<ItemEquipment>();
        noiseEmitter = GetComponent<PlayerNoiseEmitter>();
        AirborneSpeed = RunSpeed;
        Machine = new StateMachine<PlayerController>();
        Machine.Register(new PlayerGroundedState(this));
        Machine.Register(new PlayerAirborneState(this));
        pushState = new PlayerPushState(this);
        Machine.Register(pushState);
        climbState = new PlayerClimbState(this);
        Machine.Register(climbState);
        doorHangState = new PlayerDoorHangState(this);
        Machine.Register(doorHangState);
        Machine.Register(new PlayerCapturedState(this));
        Machine.Start<PlayerGroundedState>();
        if (SupportsRaidLocomotion)
            gameObject.AddComponent<RaidAcornSling>().Initialize(this, character, raidLook, raidView);
    }

    private void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (SupportsRaidLocomotion && Keyboard.current?.f3Key.wasPressedThisFrame == true)
            ToggleRaidLocomotion();
#endif
        TickMovement(IsPlayingAcornShot ? default : inputReader.Read(), Time.deltaTime);
    }

    private float? networkLoad;

    internal byte TickRaidInput(Vector2 input, float yaw, bool jump, bool held, bool sneak, float load, float dt)
    {
        if (movementReference == null)
        {
            movementReference = new GameObject("Network input heading").transform;
            movementReference.SetParent(transform, false);
        }
        networkLoad = load;
        movementReference.rotation = Quaternion.Euler(0f, yaw, 0f);
        TickMovement(new MoveInput { Move = input, JumpPressed = jump,
            JumpHeld = held || jump, SneakHeld = sneak }, dt);
        return Machine.Current is PlayerAirborneState ? (byte)(VerticalVelocity > 0 ? 1 : 2) : (byte)0;
    }

    private void TickMovement(MoveInput input, float dt)
    {
        CurrentInput = input;
        // Jump buffer: remember a press briefly so a press just before landing still jumps.
        UpdateDoorGripRecovery(dt);
        if (CurrentInput.JumpPressed)
            jumpBufferTimer = jumpBufferTime;
        else
            jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - dt);
        Machine.Tick(dt);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private float showRaidControlModeUntil;
    internal string RaidControlModeLabel => UseRaidLocomotion ? "조작: 새 방식 [F3]" : "조작: 기존 방식 [F3]";

    internal void ToggleRaidLocomotion()
    {
        if (!SupportsRaidLocomotion || !KeyboardBindings.AllowsDebugShortcut(Key.F3) || DebugPanel_TEMP.BlocksEscape)
            return;
        UseRaidLocomotion = !UseRaidLocomotion;
        showRaidControlModeUntil = Time.unscaledTime + 2f;
    }

    private void OnGUI()
    {
        if (Time.unscaledTime >= showRaidControlModeUntil)
            return;

        Rect safe = Screen.safeArea;
        float width = Mathf.Min(160f, safe.width);
        GUI.Box(new Rect(safe.center.x - width * 0.5f, Screen.height - safe.yMax + 12f, width, 26f), RaidControlModeLabel);
    }
#endif

    internal void BeginJump()
    {
        AirborneSpeed = GroundedSpeed;
        carryingRaidJumpMomentum = IsRunning && RaidInteractionCamera != null;
        VerticalVelocity = Mathf.Sqrt(jumpHeight * (networkLoad.HasValue ? 1f - .5f * networkLoad.Value : CarriedWeightEffects.JumpHeight) * -2f * JumpGravity);
        if (VerticalVelocity > 0f)
        {
            jumpAwaitingLanding = true;
            JumpSounds.StartJump();
        }
        jumpBufferTimer = 0f;
        coyoteAvailable = false;
        jumpCutAvailable = true;
        CanGrabClimb = true;
        if (VerticalVelocity > 0f && noiseEmitter != null)
            noiseEmitter.EmitJump();
    }

    // Called every grounded tick: refreshes coyote time.
    internal void MarkGrounded()
    {
        carryingRaidJumpMomentum = false;
        lastGroundedTime = Time.time;
        coyoteAvailable = true;
        jumpCutAvailable = false;
        CanGrabClimb = false;
    }

    internal void PlayLandingIfNeeded()
    {
        if (jumpAwaitingLanding)
            JumpSounds.Land();
        jumpAwaitingLanding = false;
    }

    // Releasing Jump early while still rising trims the jump (once per jump).
    internal void ApplyJumpCut()
    {
        if (!jumpCutAvailable || VerticalVelocity <= 0f || CurrentInput.JumpHeld)
            return;
        VerticalVelocity *= jumpCutMultiplier;
        jumpCutAvailable = false;
    }

    internal void SteerOnGround(Vector3 input, float deltaTime)
    {
        // Scenes set different top speeds. Scale the run-up by the active gait so
        // a slower scene still traverses the reference curve over the same time.
        float runSpeed = RunSpeed;
        bool freeRun = !CurrentInput.SneakHeld && !IsAcornAiming && runSpeed > 0f;
        float acceleration = freeRun && runUpTime > 0f
            ? Mathf.Min(groundAcceleration, runSpeed / runUpTime) : groundAcceleration;
        float braking = freeRun && runStopTime > 0f
            ? Mathf.Min(groundDeceleration, runSpeed / runStopTime) : groundDeceleration;
        float inputAmount = input.magnitude;
        if (inputAmount < 0.001f)
        {
            BrakeHorizontal(GroundedSpeed, braking * deltaTime);
            return;
        }

        var direction = input / inputAmount;
        float targetSpeed = GroundedSpeed * inputAmount;
        float along = Vector3.Dot(HorizontalVelocity, direction);
        // Keep precise low-speed control. At a run, let the old direction carry into a turn.
        float turnBraking = braking;
        if (RaidInteractionCamera != null && IsRunning)
        {
            float running = Mathf.InverseLerp(runSpeed * RaidRunThreshold, runSpeed, HorizontalVelocity.magnitude);
            turnBraking *= Mathf.Lerp(1f, RaidRunTurnBraking, running);
        }
        var sideways = HorizontalVelocity - along * direction;
        sideways = Vector3.MoveTowards(sideways, Vector3.zero, turnBraking * deltaTime);

        // Recover speed in the new direction after braking through zero on a reversal.
        float forwardTime = deltaTime;
        if (along < 0f)
        {
            float brakingTime = Mathf.Min(forwardTime, -along / turnBraking);
            along = Mathf.MoveTowards(along, 0f, turnBraking * brakingTime);
            forwardTime -= brakingTime;
        }
        if (forwardTime > 0f)
        {
            along = along < targetSpeed
                ? StepSpeedCurve(along, targetSpeed, acceleration * forwardTime)
                : Mathf.MoveTowards(along, targetSpeed, braking * forwardTime);
        }
        float speedLimit = Mathf.Max(GroundedSpeed,
            HorizontalVelocity.magnitude - braking * deltaTime);
        var nextVelocity = Vector3.ClampMagnitude(direction * along + sideways, speedLimit);
        // Limit heading changes while carrying momentum. A reversal that has already
        // braked through zero can immediately accelerate in the opposite direction.
        bool reversed = Vector3.Dot(HorizontalVelocity, direction) < 0f && Vector3.Dot(HorizontalVelocity, nextVelocity) <= 0f;
        if (!reversed && HorizontalVelocity.sqrMagnitude > 0.0001f && nextVelocity.sqrMagnitude > 0.0001f)
        {
            float speedFraction = GroundedSpeed > 0f ? HorizontalVelocity.magnitude / GroundedSpeed : 0f;
            float turnRate = speedFraction < 0.6f
                ? Mathf.Lerp(1080f, 540f, speedFraction / 0.6f)
                : Mathf.Lerp(540f, 405f, (speedFraction - 0.6f) / 0.4f);
            var heading = Vector3.RotateTowards(HorizontalVelocity.normalized, nextVelocity.normalized,
                turnRate * Mathf.Deg2Rad * deltaTime, 0f);
            nextVelocity = heading * nextVelocity.magnitude;
        }
        HorizontalVelocity = nextVelocity;
    }

    internal void BrakeHorizontal(float speedLimit, float brakeStep)
    {
        float speed = HorizontalVelocity.magnitude;
        if (speed == 0f || brakeStep <= 0f) return;

        // Momentum inherited from a faster gait can start above the curve's last key.
        float excess = Mathf.Max(0f, speed - speedLimit);
        float nextSpeed = brakeStep <= excess || speedLimit <= 0f
            ? Mathf.Max(0f, speed - brakeStep)
            : StepSpeedCurve(Mathf.Min(speed, speedLimit), speedLimit, excess - brakeStep);
        HorizontalVelocity *= nextSpeed / speed;
    }

    private static float StepSpeedCurve(float speed, float targetSpeed, float speedStep)
    {
        // At half the run-up time the reference reaches 87.5 out of 200 speed units.
        // Interpolate the three speed keys on our own scale. Recover the phase from
        // actual velocity so a collision, landing or turn cannot leave a stale timer.
        const float midpointSpeed = 87.5f / 200f;
        float fraction = Mathf.Clamp01(speed / targetSpeed);
        float phase = fraction <= midpointSpeed
            ? 0.5f * fraction / midpointSpeed
            : 0.5f + 0.5f * (fraction - midpointSpeed) / (1f - midpointSpeed);
        phase = Mathf.Clamp01(phase + speedStep / targetSpeed);
        float nextFraction = phase <= 0.5f
            ? midpointSpeed * (2f * phase)
            : Mathf.Lerp(midpointSpeed, 1f, 2f * phase - 1f);
        return targetSpeed * nextFraction;
    }

    internal void SteerInAir(Vector3 input, float deltaTime)
    {
        bool hasInput = input.sqrMagnitude > 0.0001f;
        float steering = hasInput ? AirAcceleration : AirDeceleration;
        if (carryingRaidJumpMomentum && RaidInteractionCamera != null)
            steering *= hasInput ? RaidRunAirSteering : RaidRunAirBraking;
        if (hasInput)
            HorizontalVelocity = Vector3.MoveTowards(HorizontalVelocity, input * AirborneSpeed, steering * deltaTime);
        else
            BrakeHorizontal(AirborneSpeed, steering * deltaTime);
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        bool freeMovement = Machine?.Current is PlayerGroundedState ||
                            (Machine?.Current is PlayerAirborneState && WallJumpVelocity == Vector3.zero);
        if (!freeMovement || Mathf.Abs(hit.normal.y) > 0.65f)
            return;

        // Shed the velocity into a wall, preserving the component that slides along it.
        var wallNormal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
        float intoWall = Vector3.Dot(HorizontalVelocity, wallNormal);
        if (intoWall < 0f)
            HorizontalVelocity -= wallNormal * intoWall;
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

    internal void Move(Vector3 horizontalVelocity, float deltaTime, bool applyEquipmentSpeed = true)
    {
        Move(horizontalVelocity, deltaTime, VerticalVelocity, applyEquipmentSpeed);
    }

    internal void MoveWithGravity(Vector3 horizontalVelocity, float deltaTime, bool applyEquipmentSpeed = true)
    {
        MoveWithGravity(horizontalVelocity, deltaTime, horizontalVelocity, applyEquipmentSpeed);
    }

    internal void MoveWithGravity(Vector3 horizontalVelocity, float deltaTime, Vector3 facing, bool applyEquipmentSpeed = true)
    {
        float initialVelocity = VerticalVelocity;
        float verticalDisplacement;
        float ascentGravity = JumpGravity;
        float fallGravity = ascentGravity * fallGravityMultiplier;
        if (initialVelocity > 0f && initialVelocity + ascentGravity * deltaTime < 0f)
        {
            // Apply the descent gravity for the portion of this frame after the apex.
            float ascentTime = -initialVelocity / ascentGravity;
            float descentTime = deltaTime - ascentTime;
            VerticalVelocity = Mathf.Max(fallGravity * descentTime, -maxFallSpeed);
            verticalDisplacement = (initialVelocity * ascentTime + VerticalVelocity * descentTime) * 0.5f;
        }
        else
        {
            float acceleration = initialVelocity > 0f ? ascentGravity : fallGravity;
            VerticalVelocity = Mathf.Max(initialVelocity + acceleration * deltaTime, -maxFallSpeed);
            verticalDisplacement = (initialVelocity + VerticalVelocity) * 0.5f * deltaTime;
        }
        if (deltaTime > 0f)
            Move(horizontalVelocity, deltaTime, verticalDisplacement / deltaTime, applyEquipmentSpeed, facing);
    }

    internal void Move(Vector3 horizontalVelocity, float deltaTime, Vector3 facing, bool applyEquipmentSpeed = true)
    {
        Move(horizontalVelocity, deltaTime, VerticalVelocity, applyEquipmentSpeed, facing);
    }

    private void Move(Vector3 horizontalVelocity, float deltaTime, float verticalMoveVelocity, bool applyEquipmentSpeed)
    {
        Move(horizontalVelocity, deltaTime, verticalMoveVelocity, applyEquipmentSpeed, horizontalVelocity);
    }

    private void Move(Vector3 horizontalVelocity, float deltaTime, float verticalMoveVelocity, bool applyEquipmentSpeed, Vector3 facing)
    {
        if (equipment == null) equipment = GetComponent<ItemEquipment>();
        var activeEquipment = equipment != null && equipment.isActiveAndEnabled ? equipment : null;
        if (applyEquipmentSpeed && activeEquipment != null)
            horizontalVelocity *= activeEquipment.SpeedMultiplier;
        if (applyEquipmentSpeed) horizontalVelocity *= networkLoad.HasValue ? 1f - .5f * networkLoad.Value : CarriedWeightEffects.Speed;
        var before = transform.position;
        var flags = character.Move((horizontalVelocity + Vector3.up * verticalMoveVelocity) * deltaTime);
        if (activeEquipment != null)
            activeEquipment.RecordMovement(IsGrounded && verticalMoveVelocity <= 0f && !jumpAwaitingLanding
                ? Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude : 0f);
        if ((flags & CollisionFlags.Above) != 0 && VerticalVelocity > 0f)
            VerticalVelocity = 0f;

        // Special movement states retain their own facing (push target, wall, or door).
        bool freeMovement = Machine?.Current is PlayerGroundedState ||
                            (Machine?.Current is PlayerAirborneState && WallJumpVelocity == Vector3.zero);
        if (freeMovement && IsPlayingAcornShot)
        {
            facing = Quaternion.Euler(0f, raidLook.Yaw, 0f) * Vector3.forward;
        }
        else if (freeMovement && RaidInteractionCamera != null)
        {
            var interactionFacing = interactor != null ? interactor.RaidInteractionFacing : Vector3.zero;
            if (interactionFacing.sqrMagnitude > 0.0001f)
                facing = interactionFacing;
            else if (Machine.Current is PlayerGroundedState && IsRunning)
                facing = HorizontalVelocity;
        }
        else if (faceCameraDirection && movementReference != null && freeMovement)
        {
            facing = Vector3.ProjectOnPlane(movementReference.forward, Vector3.up);
            if (facing.sqrMagnitude < 0.0001f)
                facing = Vector3.Cross(movementReference.right, Vector3.up);
        }
        facing.y = 0f;
        if (facing.sqrMagnitude > 0.0001f)
        {
            var target = Quaternion.LookRotation(facing, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * deltaTime);
        }
    }
    internal CollisionFlags MoveForClimb(Vector3 displacement)
    {
        var before = transform.position;
        var flags = character.Move(displacement);
        if (noiseEmitter != null && Machine.Current is PlayerClimbState && displacement.sqrMagnitude > 0f)
            noiseEmitter.RecordClimbMovement((transform.position - before).magnitude);
        return flags;
    }

    internal void FaceClimbWall(Vector3 inward, float deltaTime)
    {
        var facing = Quaternion.LookRotation(inward, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * deltaTime);
    }

    internal bool CanStandAt(Vector3 feet)
    {
        float radius = CapsuleRadius;
        var lowerCenter = feet + Vector3.up * radius;
        var upperCenter = feet + Vector3.up * Mathf.Max(radius, CapsuleHeight - radius);
        int mask = climbObstacleMask.value == 0 ? Physics.DefaultRaycastLayers : climbObstacleMask.value;
        int count = Physics.OverlapCapsuleNonAlloc(
            lowerCenter, upperCenter, radius, climbHits, mask, QueryTriggerInteraction.Ignore);
        if (count == climbHits.Length)
            return false;

        for (int i = 0; i < count; i++)
        {
            if (!climbHits[i].transform.IsChildOf(transform))
                return false;
        }

        return true;
    }

    internal bool TryGetHeldPush(out Pushable target, out Vector3 direction)
    {
        if (interactor != null)
            return interactor.TryGetHeldPush(out target, out direction);
        target = null;
        direction = Vector3.zero;
        return false;
    }

    internal void BeginPush(Pushable target, Vector3 direction)
    {
        pushState.SetTarget(target, direction);
        Machine.ChangeState<PlayerPushState>();
    }

    internal void BeginClimb(ClimbableSurface target, Vector3 direction)
    {
        var door = target != null ? target.GetComponentInParent<RaidDoor>() : null;
        if (door != null && !CanStartDoorGrip(door))
        {
            LeaveClimb(-direction * 0.7f, 0f);
            return;
        }
        ClearJump();
        climbState.SetTarget(target, direction);
        if (noiseEmitter != null) noiseEmitter.ResetClimbNoise();
        Machine.ChangeState<PlayerClimbState>();
    }

    internal void LeaveClimb(Vector3 outwardVelocity, float upwardVelocity)
    {
        ClearJump();
        AirborneSpeed = GroundedSpeed;
        CanGrabClimb = upwardVelocity > 0f;
        WallJumpVelocity = outwardVelocity;
        // Wall jumps specify a launch speed; scale it to preserve their clearance.
        VerticalVelocity = upwardVelocity * Mathf.Sqrt(gravityScale);
        Machine.ChangeState<PlayerAirborneState>();
        if (upwardVelocity > 0f && noiseEmitter != null)
            noiseEmitter.EmitJump();
    }

    internal void HangFromDoor(RaidDoor door, bool positiveSide)
    {
        if (!CanStartDoorGrip(door)) return;
        ClearJump();
        doorHangState.SetHandle(door, positiveSide);
        Machine.ChangeState<PlayerDoorHangState>();
    }

    internal void DropFromDoor(Vector3 outward)
    {
        ClearJump();
        VerticalVelocity = 0f;
        AirborneSpeed = GroundedSpeed;
        WallJumpVelocity = outward * 0.7f;
        Machine.ChangeState<PlayerAirborneState>();
    }

    internal void BeginCaptured()
    {
        ClearJump();
        Machine.ChangeState<PlayerCapturedState>();
    }

    private void ClearJump()
    {
        carryingRaidJumpMomentum = false;
        jumpAwaitingLanding = false;
        jumpBufferTimer = 0f;
        coyoteAvailable = false;
        jumpCutAvailable = false;
        CanGrabClimb = false;
    }

    internal void EndCaptured()
    {
        jumpBufferTimer = 0f;
        VerticalVelocity = 0f;
        HorizontalVelocity = Vector3.zero;
        WallJumpVelocity = Vector3.zero;
        Machine.ChangeState<PlayerAirborneState>();
    }
}
