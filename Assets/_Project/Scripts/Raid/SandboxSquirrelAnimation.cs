using UnityEngine;

// Sandbox visual driver for the squirrel. Movement stays code-driven (PlayerController); this script makes the
// animation agree with it:
//  - Stride matching: locomotion clips play at  speed / naturalSpeed, where naturalSpeed is how fast the planted
//    feet sweep back in the clip (measured offline). Feet then stop skating over the floor.
//  - Four-legged clips: a half-bound for running, a low walk for sneaking, and a short landing settle.
//  - Procedural body motion on top: lean into acceleration, bank into turns, squash on landing and stretch on
//    take-off, all on springs so they overshoot a little and settle (cf. Celeste/Mario squash, BotW lean).
[DisallowMultipleComponent]
public sealed class SandboxSquirrelAnimation : MonoBehaviour
{
    private const float MovementThreshold = 0.08f;
    private const float PickupDuration = 0.36f;
    // Applied on top of speed / naturalSpeed in every scene (not serialized, so scene values cannot undo it).
    private const float RunPlaybackScale = 2f;
    private const float WalkPlaybackScale = 1.5f;

    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Run = Animator.StringToHash("Base Layer.Run");
    private static readonly int Sneak = Animator.StringToHash("Base Layer.Sneak");
    private static readonly int Jump = Animator.StringToHash("Base Layer.Jump");
    private static readonly int Fall = Animator.StringToHash("Base Layer.Fall");
    private static readonly int Push = Animator.StringToHash("Base Layer.Push");
    private static readonly int ClimbIdle = Animator.StringToHash("Base Layer.ClimbIdle");
    private static readonly int ClimbUp = Animator.StringToHash("Base Layer.ClimbUp");
    private static readonly int ClimbDown = Animator.StringToHash("Base Layer.ClimbDown");
    private static readonly int Mantle = Animator.StringToHash("Base Layer.Mantle");
    private static readonly int Pickup = Animator.StringToHash("Base Layer.Pickup");
    private static readonly int Land = Animator.StringToHash("Base Layer.Land");

    [SerializeField] private Animator animator;
    [SerializeField] private Transform visualRoot;
    [SerializeField] private AnimationClip mantleClip;
    [SerializeField] private Transform doorGripHand;

    [Header("Locomotion playback (world m/s at playback 1)")]
    // Four-legged clips in Squirrel.fbx (Squirrel_Run 0.5 s half-bound, Squirrel_Walk 0.83 s walk).
    // The squirrel moves far faster than its tiny stride allows, so these are tuned for cadence rather than exact
    // foot planting: ~3.5 bounds/s at the 5.5 m/s run, ~1.6 steps/s at the 1.5 m/s sneak.
    // New field names on purpose, so the old per-scene hop/sneak values do not override them.
    [SerializeField, Min(0.01f)] private float runNaturalSpeed = 3.1f;
    [SerializeField, Min(0.01f)] private float walkNaturalSpeed = 1.1f;
    [SerializeField] private Vector2 locomotionPlaybackRange = new Vector2(0.35f, 3.2f);
    [SerializeField, Tooltip("Landing settle plays only when the squirrel lands slower than this (m/s).")]
    private float landMaxPlanarSpeed = 0.6f;

    [Header("Body motion")]
    [SerializeField, Tooltip("Degrees of forward lean per m/s² of acceleration.")]
    private float leanPerAcceleration = 0.28f;
    [SerializeField] private float maxLeanForward = 12f;
    [SerializeField] private float maxLeanBack = 9f;
    [SerializeField, Tooltip("Degrees of bank per (deg/s of turning) at full speed.")]
    private float bankPerTurnRate = 0.03f;
    [SerializeField] private float maxBank = 14f;
    [SerializeField, Min(0.01f)] private float leanSmoothTime = 0.07f;
    [SerializeField] private float landSquash = 0.22f;
    [SerializeField] private float jumpStretch = 0.12f;
    [SerializeField, Min(1f)] private float squashStiffness = 420f;
    [SerializeField, Range(0.05f, 1f)] private float squashDamping = 0.45f;

    private PlayerController player;
    private PlayerInteractor interactor;
    private Vector3 lastPosition;
    private Vector3 visualRestPosition;
    private Quaternion visualRestRotation;
    private Vector3 visualRestScale;
    private int lastAnimation;
    private float pickupTimeLeft;
    private float landTimeLeft;
    private bool wasAirborneLastFrame;

    private Vector3 smoothedVelocity;
    private Vector3 smoothedAcceleration;
    private float lastYaw;
    private float smoothedYawRate;
    private float pitch, pitchVelocity, roll, rollVelocity;
    private float squash, squashVelocity;
    private bool wasAirborne;
    private float lastVerticalVelocity;

    public float CurrentPlayback { get; private set; }

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        interactor = GetComponent<PlayerInteractor>();
        visualRestPosition = visualRoot.localPosition;
        visualRestRotation = visualRoot.localRotation;
        visualRestScale = visualRoot.localScale;
    }

    private void OnEnable()
    {
        lastPosition = transform.position;
        lastYaw = transform.eulerAngles.y;
        lastAnimation = 0;
        pickupTimeLeft = 0f;
        landTimeLeft = 0f;
        wasAirborneLastFrame = false;
        smoothedVelocity = smoothedAcceleration = Vector3.zero;
        pitch = roll = squash = 0f;
        pitchVelocity = rollVelocity = squashVelocity = 0f;
        if (interactor != null)
            interactor.OnPickedUp += OnPickedUp;
    }

    private void OnDisable()
    {
        if (interactor != null)
            interactor.OnPickedUp -= OnPickedUp;
        if (animator != null)
            animator.speed = 1f;
        if (visualRoot != null)
        {
            visualRoot.localPosition = visualRestPosition;
            visualRoot.localRotation = visualRestRotation;
            visualRoot.localScale = visualRestScale;
        }
    }

    private void OnPickedUp(ItemData item)
    {
        if (player.Machine?.Current is PlayerGroundedState)
        {
            pickupTimeLeft = PickupDuration;
            if (lastAnimation == Pickup)
                lastAnimation = 0;
        }
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || player.Machine == null)
            return;

        // --- motion sampling (smoothed so single-frame hitches do not jolt the body)
        Vector3 motion = (transform.position - lastPosition) / dt;
        lastPosition = transform.position;
        var planarMotion = new Vector3(motion.x, 0f, motion.z);
        var previousVelocity = smoothedVelocity;
        smoothedVelocity = Vector3.Lerp(smoothedVelocity, planarMotion, 1f - Mathf.Exp(-30f * dt));
        var acceleration = (smoothedVelocity - previousVelocity) / dt;
        smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, acceleration, 1f - Mathf.Exp(-14f * dt));
        float planarSpeed = planarMotion.magnitude;
        float yaw = transform.eulerAngles.y;
        float yawRate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
        lastYaw = yaw;
        smoothedYawRate = Mathf.Lerp(smoothedYawRate, yawRate, 1f - Mathf.Exp(-12f * dt));

        float playback = 1f;
        float forwardOffset = 0f;
        float blendTime = 0.09f;
        float startTime = 0f;
        bool bodyMotion = true;
        int state;
        var movementState = player.Machine.Current;
        bool airborne = movementState is PlayerAirborneState;
        // Landing settle: only for a slow touchdown on the ground; running off straight away skips it.
        if (wasAirborneLastFrame && movementState is PlayerGroundedState && planarSpeed < landMaxPlanarSpeed && HasState(Land))
            landTimeLeft = GetStateClipLength("Squirrel_Land");
        if (airborne || planarSpeed >= landMaxPlanarSpeed || !(movementState is PlayerGroundedState))
            landTimeLeft = 0f;
        wasAirborneLastFrame = airborne;

        if (movementState is PlayerDoorHangState)
        {
            bodyMotion = false;
            state = ClimbIdle;
            forwardOffset = -0.16f;
            blendTime = 0.045f;
        }
        else if (movementState is PlayerClimbState climb)
        {
            bodyMotion = false;
            float mantleDuration = climb.ActiveMantleDuration;
            forwardOffset = -0.16f;
            if (mantleDuration > 0f)
            {
                state = Mantle;
                blendTime = 0.026f;
                playback = mantleClip.length / mantleDuration;
            }
            else if (motion.y < -MovementThreshold)
                state = ClimbDown;
            else if (motion.y > MovementThreshold || planarSpeed > MovementThreshold)
            {
                state = ClimbUp;
                playback = Mathf.Clamp(Mathf.Max(Mathf.Abs(motion.y), planarSpeed) / 2f, 0.45f, 1.6f);
            }
            else
                state = ClimbIdle;
        }
        else if (movementState is PlayerPushState)
        {
            bodyMotion = false;
            state = Push;
            forwardOffset = -0.42f;
            playback = planarSpeed > MovementThreshold ? Mathf.Clamp(planarSpeed / 1.4f, 0.4f, 1.5f) : 0.2f;
        }
        else if (airborne)
        {
            state = player.VerticalVelocity > 0f ? Jump : Fall;
            blendTime = 0.05f;
        }
        else if (pickupTimeLeft > 0f && planarSpeed < 0.35f)
        {
            state = Pickup;
            blendTime = 0.04f;
        }
        else if (landTimeLeft > 0f)
        {
            state = Land;
            blendTime = 0.04f;
        }
        else if (planarSpeed > MovementThreshold)
        {
            bool sneaking = player.CurrentInput.SneakHeld;
            state = sneaking ? Sneak : Run;
            float natural = sneaking ? walkNaturalSpeed : runNaturalSpeed;
            playback = Mathf.Clamp(planarSpeed / natural, locomotionPlaybackRange.x, locomotionPlaybackRange.y)
                       * (sneaking ? WalkPlaybackScale : RunPlaybackScale);
            blendTime = lastAnimation == Idle ? 0.06f : 0.1f;
            startTime = 0.02f; // start right at the push-off so the first hop launches immediately
        }
        else
        {
            state = Idle;
            blendTime = lastAnimation == Run || lastAnimation == Sneak ? 0.12f : 0.09f;
        }

        pickupTimeLeft = Mathf.Max(0f, pickupTimeLeft - dt);
        landTimeLeft = Mathf.Max(0f, landTimeLeft - dt);
        animator.speed = playback;
        CurrentPlayback = playback;
        if (lastAnimation != state && HasState(state))
        {
            animator.CrossFadeInFixedTime(state, blendTime, 0, startTime * GetClipLength(state));
            lastAnimation = state;
        }

        UpdateBody(dt, bodyMotion, airborne, planarSpeed);

        Vector3 targetPosition = visualRestPosition + Vector3.forward * forwardOffset;
        visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, targetPosition, 1f - Mathf.Exp(-20f * dt));
        if (movementState is PlayerDoorHangState hang && doorGripHand != null && hang.TryGetGripPosition(out Vector3 grip))
        {
            Vector3 correction = Vector3.ClampMagnitude(grip - doorGripHand.position, player.CapsuleHeight * 0.5f);
            visualRoot.position += correction;
        }
    }

    private void UpdateBody(float dt, bool bodyMotion, bool airborne, float planarSpeed)
    {
        // Lean into acceleration and bank into turns (grounded locomotion only).
        float targetPitch = 0f, targetRoll = 0f;
        if (bodyMotion && !airborne)
        {
            var forward = transform.forward; forward.y = 0f; forward.Normalize();
            float forwardAccel = Vector3.Dot(smoothedAcceleration, forward);
            targetPitch = Mathf.Clamp(forwardAccel * leanPerAcceleration, -maxLeanBack, maxLeanForward);
            float speedN = Mathf.Clamp01(planarSpeed / 5.5f);
            targetRoll = Mathf.Clamp(-smoothedYawRate * bankPerTurnRate * speedN, -maxBank, maxBank);
        }
        else if (bodyMotion && airborne)
        {
            // nose up while rising, down while falling
            targetPitch = Mathf.Clamp(-player.VerticalVelocity * 1.2f, -8f, 10f);
        }

        pitch = Mathf.SmoothDamp(pitch, targetPitch, ref pitchVelocity, leanSmoothTime, Mathf.Infinity, dt);
        roll = Mathf.SmoothDamp(roll, targetRoll, ref rollVelocity, leanSmoothTime, Mathf.Infinity, dt);

        // Squash and stretch: kick the spring on take-off and landing, let it ring out.
        if (bodyMotion)
        {
            if (airborne && !wasAirborne && player.VerticalVelocity > 0.5f)
                squashVelocity += jumpStretch * 14f;
            if (!airborne && wasAirborne)
            {
                float impact = Mathf.Clamp01(-lastVerticalVelocity / 10f);
                squashVelocity -= landSquash * 18f * (0.35f + 0.65f * impact);
            }
        }

        // Sub-stepped so a long frame (hitch) cannot make the stiff spring blow up.
        float c = 2f * Mathf.Sqrt(squashStiffness) * squashDamping;
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            squashVelocity += (-squashStiffness * squash - c * squashVelocity) * h;
            squash = Mathf.Clamp(squash + squashVelocity * h, -0.35f, 0.35f);
        }
        wasAirborne = airborne;
        lastVerticalVelocity = player.VerticalVelocity;

        visualRoot.localRotation = visualRestRotation * Quaternion.Euler(pitch, 0f, roll);
        float y = 1f + squash;
        float xz = 1f - squash * 0.5f; // keep volume roughly constant
        visualRoot.localScale = new Vector3(visualRestScale.x * xz, visualRestScale.y * y, visualRestScale.z * xz);
    }

    // Controllers in other scenes may not have every state (e.g. no "Land"); never cross-fade into a missing one.
    private bool HasState(int fullPathHash) =>
        animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, fullPathHash);

    private float GetClipLength(int stateHash)
    {
        if (stateHash != Run && stateHash != Sneak)
            return 0f;
        return GetStateClipLength(stateHash == Run ? "Squirrel_Run" : "Squirrel_Walk");
    }

    private float GetStateClipLength(string clipName)
    {
        var controller = animator != null ? animator.runtimeAnimatorController : null;
        if (controller == null)
            return 0f;
        foreach (var clip in controller.animationClips)
        {
            if (clip != null && clip.name == clipName)
                return clip.length;
        }

        return 0f;
    }
}
