using UnityEngine;
using UnityEngine.AI;

public sealed partial class NpcBrain
{
    [Header("Squirrel perception")]
    [SerializeField] private PlayerController squirrel;
    [SerializeField, Min(1f)] private float sightRange = 13f;
    [SerializeField, Range(20f, 180f)] private float sightAngle = 130f;
    [SerializeField, Range(0.1f, 1f), Tooltip("Sight range multiplier while the squirrel sneaks.")]
    private float sneakSightFactor = 0.65f;
    [SerializeField, Min(0f), Tooltip("Outside his view he still feels a squirrel MOVING this close (slowly).")]
    private float proximitySense = 1.2f;
    [SerializeField, Min(0.1f), Tooltip("Seconds of looking straight at it to be sure at max range (~3x faster up close; slower at the edge of view).")]
    private float noticeTime = 1.0f;
    [SerializeField] private AudioClip noticeCue;
    [SerializeField, Min(0f), Tooltip("After catching and throwing the squirrel he calms down this long: only reacts to it right in front of him.")]
    private float postCatchCalm = 8f;

    private float sightGain = 1f;
    private bool sightByProximity;
    private float calmUntil = float.NegativeInfinity;
    [SerializeField, Min(0.1f)] private float lostSightDelay = 1.5f;
    [SerializeField, Min(0.5f), Tooltip("Time to check nearby spots after reaching the last sighting.")]
    private float searchDuration = 5f;
    [SerializeField, Min(0.5f)] private float searchApproachTime = 6f;
    [SerializeField, Min(0f), Tooltip("Range of the follow-up search around the last sighting.")]
    private float searchWalkRange = 3.5f;
    [Header("Chase and contact capture")]
    [SerializeField, Min(0.1f)] private float chaseSpeed = 2.8f;
    [Tooltip("Highest point above his feet he can follow on furniture or mid-jump.")]
    [SerializeField, Min(0.5f)] private float grabMaxHeight = 2.1f;
    [SerializeField, Min(0f), Tooltip("Small tolerance around the NPC body capsule for contact capture.")]
    private float contactPadding = 0.02f;

    private PlayerCaptureResponse capture;
    private CharacterController squirrelCollider;
    private NpcAnimatorBridge animationBridge;
    private readonly RaycastHit[] sightHits = new RaycastHit[64];
    private readonly Collider[] grabHits = new Collider[32];
    private Vector3 lastSeenPosition;
    private Vector3 lastSeenDirection;
    private float visibility;
    private float lastSeenAt = float.NegativeInfinity;
    private int doorResume;
    private bool seesSquirrel;
    private bool visualNoticeShown;
    private float spottedUntil = float.NegativeInfinity;
    private ActivitySpot interruptedSpot; // what he was doing (or walking to) when he spotted the squirrel

    public bool SeesSquirrel => seesSquirrel;
    public float Suspicion => visibility;
    public Vector3 LastSeenPosition => lastSeenPosition;
    public Vector3 SquirrelPosition => capture != null ? capture.BodyPosition :
        squirrel != null ? squirrel.transform.position : transform.position;
    public Vector3 SquirrelVelocity => squirrelVelocity;

    private Vector3 squirrelVelocity;
    private Vector3 lastSquirrelPosition;
    private bool hasSquirrelSample;

    private void TrackSquirrel(float dt)
    {
        if (squirrel == null || capture == null || dt <= 0f) return;
        var p = SquirrelPosition;
        if (hasSquirrelSample)
        {
            var v = (p - lastSquirrelPosition) / dt;
            if (v.sqrMagnitude > 100f) v = Vector3.zero; // teleport / respawn
            squirrelVelocity = Vector3.Lerp(squirrelVelocity, v, Mathf.Clamp01(dt * 12f));
        }
        lastSquirrelPosition = p;
        hasSquirrelSample = true;
    }

    // The NPC has no physics body collider. Query the body dimensions used for navigation,
    // independently of the animated hand, facing direction and sight buildup.
    private bool TryCatchOnContact()
    {
        if (!CanCatchSquirrel() || squirrelCollider == null || !squirrelCollider.enabled) return false;
        float radius = Mathf.Max(0.1f, House.AgentRadius);
        var bottom = transform.position + Vector3.up * radius;
        var top = transform.position + Vector3.up * Mathf.Max(radius, House.AgentHeight - radius);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius + contactPadding, grabHits,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        bool touching = false;
        for (int i = 0; i < count; i++)
            if (grabHits[i] == squirrelCollider) { touching = true; break; }
        if (!touching) return false;

        var bodyPoint = transform.position + Vector3.up * Mathf.Clamp(
            SquirrelPosition.y - transform.position.y, radius, Mathf.Max(radius, House.AgentHeight - radius));
        return ClearSight(bodyPoint, SquirrelPosition) && CompleteCatch();
    }

    private bool CanCatchSquirrel() => !IsSleeping && capture != null && capture.CanBeCaught &&
        Machine.Current is not HoldState && OccupiedUtilityBox is not { IsOpenForGrab: false } &&
        !TryGetPriorityDistraction(out _);

    private bool CompleteCatch()
    {
        if (!CanCatchSquirrel() || !capture.TryCatch(this)) return false;
        ReleaseActivity();
        Machine.ChangeState<HoldState>();
        RaiseCaught();
        RaiseGrabMoment(GrabMoment.Caught, SquirrelPosition);
        return true;
    }

    public bool IsHolding => Machine?.Current is HoldState or CarryOutState || IsCarryingDefeatedPlayer;
    private bool IsCarryingDefeatedPlayer => capture != null && capture.Captor == this && capture.RemainingLives == 0;
    private const int CarryDoorResume = 4;
    public Vector3 CatchHandPosition => animationBridge != null ? animationBridge.HandPosition :
        transform.position + transform.forward * 0.6f + Vector3.up;

    private void InitializeThreatStates()
    {
        animationBridge = GetComponent<NpcAnimatorBridge>();
        Machine.Register(new ChaseState(this));
        Machine.Register(new SearchState(this));
        Machine.Register(new HoldState(this));
        Machine.Register(new CarryOutState(this));
        Machine.Register(new RecoverState(this));
        Machine.Register(new InvestigateState(this));
    }

    private void BindSquirrel(PlayerController player)
    {
        squirrel = player;
        squirrelCollider = player.GetComponent<CharacterController>();
        capture = player.GetComponent<PlayerCaptureResponse>();
        if (capture == null) capture = player.gameObject.AddComponent<PlayerCaptureResponse>();
    }

    private void UpdateAwareness(float dt)
    {
        if (squirrel == null)
            squirrel = FindFirstObjectByType<PlayerController>();
        if (squirrel == null || !squirrel.isActiveAndEnabled) return;
        if (capture == null) BindSquirrel(squirrel);
        TrackSquirrel(dt);

        // Going into a hiding spot in full view (or mid-chase) does not hide it from him.
        var box = OccupiedUtilityBox;
        bool hidden = HidingSpot.IsHidden(SquirrelPosition);
        if (box != null)
            sawSquirrelHide = hidden && box.WasSeenEnteringBy(this);
        else if (hidden && !SquirrelHidden)
            sawSquirrelHide = seesSquirrel && (visibility >= 0.6f || Machine.Current is ChaseState);
        if (!hidden) sawSquirrelHide = false;
        SquirrelHidden = hidden;

        // Asleep: sees nothing.
        seesSquirrel = !IsSleeping && capture.CanBeCaught && CanSeeSquirrel(box);
        if (seesSquirrel)
        {
            lastSeenPosition = squirrel.transform.position;
            var movement = Vector3.ProjectOnPlane(squirrelVelocity, Vector3.up);
            if (movement.sqrMagnitude > 0.25f) lastSeenDirection = movement.normalized;
            lastSeenAt = simTime;
            // Close up he is sure faster; far away it takes a moment. The edge of his view and his back are slow.
            float distance = Vector3.Distance(transform.position, SquirrelPosition);
            float time = noticeTime * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(distance / sightRange));
            float gain = sightGain;
            if (simTime < calmUntil) gain *= 0.5f;
            visibility = Mathf.MoveTowards(visibility, 1f, dt * gain / time);
            // Half-noticed and in front of him: he stops and turns to look first (a warning for the player).
            // Never spins round for something only "felt" behind him.
            if (visibility < 1f && !sightByProximity && Posture == NpcPosture.Stand && !(Machine.Current is DoorState) &&
                !(Machine.Current is ChaseState) && !(Machine.Current is HoldState))
                FacePoint(SquirrelPosition, dt);
        }
        else visibility = Mathf.MoveTowards(visibility, 0f, dt / 1.2f);

        if (visibility < 0.12f) visualNoticeShown = false;
        if (Machine.Current is HoldState || Machine.Current is RecoverState)
            return;
        if (!seesSquirrel || Machine.Current is ChaseState ||
            (Machine.Current is DoorState && doorResume == 1)) return;
        if (!visualNoticeShown && visibility >= 0.22f)
        {
            visualNoticeShown = true;
            PlayThreatCue(noticeCue, 0.55f);
        }
        if (visibility < 1f) return;
        BeginPursuit();
    }

    private void BeginPursuit()
    {
        spottedUntil = simTime + 0.55f;
        if (!phaseSearchPending) ClearInvestigationNoise();
        doorResume = 1;
        if (Machine.Current is DoorState or ChaseState) return;
        ReleaseActivity();
        Machine.ChangeState<ChaseState>();
    }

    private bool IsWatching => visualNoticeShown && seesSquirrel && visibility < 1f &&
        Machine?.Current is not (ChaseState or HoldState or RecoverState or DoorState);

    private void PlayThreatCue(AudioClip cue, float volume)
    {
        if (cue != null && Application.isPlaying) AudioSource.PlayClipAtPoint(cue, transform.position, volume);
    }

    private RaidUtilityHideBox OccupiedUtilityBox => RaidUtilityItems.Current?.GetOccupiedBox(squirrel);

    internal bool CanWitnessBoxEntry(PlayerController entering)
    {
        if (squirrel != entering || capture == null || !capture.CanBeCaught || IsSleeping ||
            (visibility < 1f && Machine?.Current is not ChaseState))
            return false;
        return CanSeeSquirrel(null, directSightOnly: true);
    }

    private bool CanSeeSquirrel(RaidUtilityHideBox box, bool directSightOnly = false)
    {
        if (box != null && !box.IsOpenForGrab)
        {
            sightByProximity = false;
            sightGain = 1f;
            return box.WasSeenEnteringBy(this);
        }
        Vector3 eye = animationBridge != null ? animationBridge.EyePosition :
            transform.position + Vector3.up * 1.55f;
        Vector3 target = SquirrelPosition;
        Vector3 delta = target - eye;
        float range = squirrel.IsQuiet ? sightRange * sneakSightFactor : sightRange;
        var flat = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        float angle = flat.sqrMagnitude > 0.0001f ? Vector3.Angle(transform.forward, flat) : 0f;
        bool calm = simTime < calmUntil;
        if (calm) range = Mathf.Min(range, 5f); // just let it go: only something right in front of him
        if (delta.sqrMagnitude > range * range) return false;
        // A sighting or a nearby sound can give away the space beneath the furniture.
        if (!directSightOnly && SquirrelHidden && KnowsHiddenSquirrel && !calm)
        {
            sightByProximity = false;
            sightGain = 1f;
            return true;
        }
        // Hidden under furniture: invisible unless he saw it go in, or it moves right next to him.
        if (!directSightOnly && SquirrelHidden && !KnowsHiddenSquirrel &&
            (flat.sqrMagnitude > hiddenRevealDistance * hiddenRevealDistance || squirrelVelocity.magnitude < 0.5f))
            return false;
        float halfAngle = calm ? 35f : sightAngle * 0.5f;
        sightByProximity = false;
        if (angle > halfAngle)
        {
            // Outside his view: only a squirrel moving right next to him is felt (never while calming down).
            if (directSightOnly || calm || flat.sqrMagnitude > proximitySense * proximitySense || squirrelVelocity.magnitude < 1f)
                return false;
            sightByProximity = true;
        }
        if (!ClearSight(eye, target) && !ClearSight(eye, capture.HeadPosition)) return false;
        // Centre of view: full speed; towards the edge: slower; felt behind: slowest.
        sightGain = sightByProximity ? 0.25f :
            Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(35f, Mathf.Max(36f, halfAngle), angle));
        return true;
    }

    private bool ClearSight(Vector3 from, Vector3 to)
    {
        var direction = to - from;
        float length = direction.magnitude;
        if (length < 0.01f) return true;
        int count = Physics.RaycastNonAlloc(from, direction / length, sightHits, length,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == sightHits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var collider = sightHits[i].collider;
            if (collider.transform.IsChildOf(transform) || collider.transform.IsChildOf(squirrel.transform)) continue;
            return false;
        }
        return true;
    }

    // Sweep the head/body left-right around ONE fixed direction. (Sweeping around the current forward made the
    // target turn with him every frame, so he spun in place.)
    private Vector3 lookBase;
    private bool hasLookBase;

    private void LookAround(float time, float amplitude, float speed, Vector3 preferred, float dt)
    {
        if (!hasLookBase)
        {
            preferred.y = 0f;
            var forward = transform.forward;
            forward.y = 0f;
            lookBase = preferred.sqrMagnitude > 0.04f ? preferred.normalized : forward.normalized;
            hasLookBase = true;
        }
        var direction = Quaternion.Euler(0f, Mathf.Sin(time * speed) * amplitude, 0f) * lookBase;
        FacePoint(transform.position + direction, dt);
    }

    private void ReleaseActivity()
    {
        if (Target != null)
        {
            if (interruptedSpot == null) interruptedSpot = Target;
            Target.Occupied = false;
        }
        Target = null;
        pendingChain = false;
        pendingPrevious = null;
    }

    // Lost the squirrel (or dealt with it): go back to what he was doing; Think if that is no longer possible.
    private void ResumeDailyLife()
    {
        visibility = 0f;
        visualNoticeShown = false;
        lastSeenDirection = Vector3.zero;
        doorResume = 0;
        if (!phaseSearchPending) ClearInvestigationNoise();
        var spot = WantsToSleep ? startingBed : interruptedSpot;
        interruptedSpot = null;
        if ((!WantsToSleep && spot == startingBed) || !TryResumeActivity(spot))
            Machine.ChangeState<ThinkState>();
    }

    private bool TryResumeActivity(ActivitySpot spot)
    {
        if (spot == null || spot.Occupied || !BuildPath(spot.transform.position)) return false;

        Target = spot;
        spot.Occupied = true;
        Note($"back to {spot.Room.RoomId}/{spot.ActivityId}");
        Machine.ChangeState<MoveState>();
        return true;
    }

    // A squirrel under a table sits on an island of NavMesh (or none): walk to the closest reachable floor around
    // it instead, close enough to reach in.
    private bool BuildEdgePath(Vector3 position)
    {
        if (edgePath == null) edgePath = new NavMeshPath();
        Vector3 best = default;
        float bestLength = float.PositiveInfinity;
        foreach (float radius in new[] { 0.9f, 1.3f, 1.7f })
        {
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                var probe = position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                if (!NavMesh.SamplePosition(probe, out var hit, 0.35f, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y - position.y) > 0.4f) continue;
                if (!NavMesh.CalculatePath(transform.position, hit.position, NavMesh.AllAreas, edgePath) ||
                    edgePath.status != NavMeshPathStatus.PathComplete) continue;
                float length = 0f;
                var c = edgePath.corners;
                for (int k = 1; k < c.Length; k++) length += Vector3.Distance(c[k - 1], c[k]);
                if (length < bestLength) { bestLength = length; best = hit.position; }
            }
            if (!float.IsPositiveInfinity(bestLength)) break; // prefer the closest ring
        }
        return !float.IsPositiveInfinity(bestLength) && BuildPath(best);
    }

    private NavMeshPath edgePath;

    private bool BuildThreatPath(Vector3 position, bool allowHiddenEdge = true)
    {
        if (allowHiddenEdge && SquirrelHidden && OccupiedUtilityBox == null && BuildEdgePath(position)) return true;
        if (NavMesh.SamplePosition(position, out var destination, 0.8f, NavMesh.AllAreas) &&
            Mathf.Abs(destination.position.y - position.y) <= 0.7f)
            return BuildPath(destination.position);
        // Squirrel up on furniture or mid-jump: go to the floor beside it (and grab upward from there).
        if (Physics.Raycast(position + Vector3.up * 0.1f, Vector3.down, out var floor, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            NavMesh.SamplePosition(floor.point, out var below, 1.2f, NavMesh.AllAreas) &&
            position.y - below.position.y < grabMaxHeight + 0.3f && position.y >= below.position.y - 0.3f)
            return BuildPath(below.position);
        return false;
    }

    private bool FollowThreatPath(float dt, float speed, int resume)
    {
        if (resume != 1 && resume != CarryDoorResume && PathStale && !BuildThreatPath(pathGoal)) return true;
        if (cornerIndex >= corners.Count) return true;
        var from = cornerIndex > 0 ? corners[cornerIndex - 1] : transform.position;
        var door = House.DoorNear(from, corners[cornerIndex]);
        if (door != null)
        {
            pendingDoor = door;
            pendingDoorStart = from;
            pendingDoorEnd = corners[cornerIndex];
            doorResume = resume;
            Machine.ChangeState<DoorState>();
            return false;
        }
        if (SkipPassedCorner()) return cornerIndex >= corners.Count;
        if (StepTowards(corners[cornerIndex], dt, 0.01f, speed)) cornerIndex++;
        return cornerIndex >= corners.Count;
    }

    private void BeginSearch()
    {
        doorResume = 2;
        Machine.ChangeState<SearchState>();
    }

    // ---- Grab feedback hooks (GrabFeedback turns these into hit-stop, shake, slow motion, warnings).
    public enum GrabMoment { Windup, Caught, Thrown, NearMiss, Missed }

    // npc, moment, world point (grab target / squirrel)
    public static event System.Action<NpcBrain, GrabMoment, Vector3> GrabMomentRaised;

    public float GrabWindupTime => ReachGrabWindup;

    [SerializeField, Min(0f), Tooltip("A hidden squirrel that moves this close to him is noticed anyway.")]
    private float hiddenRevealDistance = 1f;
    [SerializeField, Min(0f), Tooltip("Distance at which an audible sound can give away a hiding place.")]
    private float hiddenNoiseRevealDistance = 2.5f;
    private const float HiddenNoiseMemory = 3f;
    private bool sawSquirrelHide;
    private HidingSpot heardHidingSpot;
    private float heardHidingSpotUntil;
    public bool SquirrelHidden { get; private set; }
    public bool SawSquirrelHide => sawSquirrelHide;
    internal bool KnowsHiddenSquirrel => sawSquirrelHide ||
        (heardHidingSpot != null && heardHidingSpot.isActiveAndEnabled &&
            simTime < heardHidingSpotUntil && heardHidingSpot.Contains(SquirrelPosition));

    private bool RememberHiddenNoise(NoiseEvent noise, float directTransmission)
    {
        if (directTransmission < 1f || noise.Loudness <= 0f || noise.Source == null ||
            Machine.Current is HoldState or RecoverState || simTime < calmUntil ||
            (noise.Position - transform.position).sqrMagnitude > hiddenNoiseRevealDistance * hiddenNoiseRevealDistance ||
            !noise.Source.TryGetComponent(out PlayerController intruder)) return false;

        if (squirrel != intruder || capture == null) BindSquirrel(intruder);
        if (!capture.CanBeCaught) return false;
        if (OccupiedUtilityBox is { IsOpenForGrab: false }) return false;
        var spot = HidingSpot.At(SquirrelPosition);
        if (spot == null) return false;

        heardHidingSpot = spot;
        heardHidingSpotUntil = simTime + HiddenNoiseMemory;
        lastSeenPosition = intruder.transform.position;
        lastSeenDirection = Vector3.zero;
        lastSeenAt = simTime;
        visibility = 1f;
        return true;
    }

    private void RaiseGrabMoment(GrabMoment moment, Vector3 point) => GrabMomentRaised?.Invoke(this, moment, point);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGrabEvents() => GrabMomentRaised = null;

    private void ReleaseCaughtPlayer(Vector3? direction = null, bool expelled = false)
    {
        if (capture != null && capture.Captor == this)
        {
            RaiseGrabMoment(GrabMoment.Thrown, SquirrelPosition);
            capture.Throw(direction ?? transform.forward, expelled);
            // Dealt with it: give the player a real chance to get away before he reacts again.
            calmUntil = simTime + postCatchCalm;
            visibility = 0f;
        }
    }

    private sealed class ChaseState : NpcState
    {
        private float repath;
        private float reachTimer;
        private float blockedTime;
        private Vector3 excludedGoal;
        private Vector3 blockedTarget;
        private bool hasExcludedGoal;
        private Vector3 plannedTarget;
        private bool hasPlan;
        private bool bypassing;
        private int bypassAttempts;
        public ChaseState(NpcBrain owner) : base(owner) { }
        public override string Name => "Chase";
        public override void Enter(State<NpcBrain> previous)
        {
            Owner.ReleaseActivity(); // also covers a chase that started mid-door (target was kept until then)
            Owner.SetAnimation("Run", NpcPosture.Stand);
            repath = 0f;
            reachTimer = 0f;
            blockedTime = 0f;
            hasExcludedGoal = false;
            hasPlan = bypassing = false;
            bypassAttempts = 0;
        }
        public override void Tick(float dt)
        {
            var o = Owner;
            if (o.capture == null || !o.capture.CanBeCaught)
            {
                o.Machine.ChangeState<RecoverState>();
                return;
            }
            if (o.simTime - o.lastSeenAt >= o.lostSightDelay) { o.BeginSearch(); return; }
            if (reachTimer > 0f)
            {
                o.FacePoint(o.SquirrelPosition, dt);
                reachTimer -= dt;
                if (reachTimer > 0f) return;
                if (o.IsKnownReachTarget() && o.CanReachGrab(o.transform.position, o.SquirrelPosition) && o.CompleteCatch()) return;
                o.RaiseGrabMoment(GrabMoment.Missed, o.SquirrelPosition);
                repath = 0f;
                hasPlan = bypassing = false;
                return;
            }
            if (o.CanCatchSquirrel() && o.IsKnownReachTarget() && o.CanReachGrab(o.transform.position, o.SquirrelPosition))
            {
                if (!o.FaceDirection(o.SquirrelPosition - o.transform.position, dt, 30f))
                {
                    o.SetAnimation("Idle", NpcPosture.Stand);
                    return;
                }
                o.SetAnimation("Attack", NpcPosture.Stand);
                o.RaiseGrabMoment(GrabMoment.Windup, o.SquirrelPosition);
                reachTimer = o.GrabWindupTime;
                return;
            }

            var target = o.seesSquirrel ? o.SquirrelPosition : o.lastSeenPosition + (o.SquirrelPosition - o.squirrel.transform.position);
            repath -= dt;
            bool navChanged = o.PathStale;
            if (navChanged || hasPlan && repath <= 0f && (target - plannedTarget).sqrMagnitude > 0.28f * 0.28f)
            {
                hasPlan = bypassing = false;
                bypassAttempts = 0;
                blockedTime = 0f;
                repath = 0f;
                if (navChanged) hasExcludedGoal = false;
            }
            if (hasExcludedGoal && (target - blockedTarget).sqrMagnitude > 0.55f * 0.55f) hasExcludedGoal = false;
            bool stalled = blockedTime >= 0.55f;
            if (stalled)
            {
                if (o.corners.Count != 0)
                {
                    excludedGoal = o.corners[o.corners.Count - 1];
                    blockedTarget = target;
                    hasExcludedGoal = true;
                }
                blockedTime = 0f;
                repath = 0f;
                hasPlan = bypassing = false;
                if (bypassAttempts < 2 && o.BuildLocalBypass(target))
                {
                    plannedTarget = target;
                    bypassAttempts++;
                    hasPlan = bypassing = true;
                }
            }
            o.SetAnimation("Run", NpcPosture.Stand);
            if (!hasPlan && repath <= 0f)
            {
                repath = 0.35f;
                plannedTarget = target;
                hasPlan = o.BuildPursuitPath(target, hasExcludedGoal ? excludedGoal : (Vector3?)null);
                if (!hasPlan && stalled)
                {
                    o.BeginSearch();
                    return;
                }
            }
            bool arrived = o.FollowThreatPath(dt, o.chaseSpeed, 1);
            if (!(Machine.Current is ChaseState)) return;
            if (arrived && bypassing)
            {
                hasPlan = bypassing = false;
                repath = blockedTime = 0f;
                return;
            }
            if (arrived || o.Speed < 0.1f) blockedTime += dt;
            else blockedTime = 0f;
            if (arrived) o.SetAnimation("LookAround", NpcPosture.Stand);
        }
    }

    private sealed class SearchState : NpcState
    {
        private readonly Vector3[] checkedSpots = new Vector3[2];
        private Vector3 destination;
        private float until;
        private float lookTime;
        private int checkedCount;
        private bool goingToSighting;
        private bool travelling;
        public SearchState(NpcBrain owner) : base(owner) { }
        public override string Name => "Search";
        public override void Enter(State<NpcBrain> previous)
        {
            var o = Owner;
            if (!(previous is DoorState))
            {
                checkedCount = 0;
                goingToSighting = true;
                until = o.simTime + o.searchApproachTime;
                destination = o.lastSeenPosition;
            }
            travelling = o.BuildThreatPath(destination);
            if (travelling) o.SetAnimation("Walk", NpcPosture.Stand);
            else Arrive();
        }
        public override void Tick(float dt)
        {
            var o = Owner;
            if (o.simTime >= until)
            {
                if (goingToSighting) Arrive();
                else { o.ResumeDailyLife(); return; }
            }
            if (travelling)
            {
                if (o.FollowThreatPath(dt, goingToSighting ? o.chaseSpeed : o.walkSpeed, 2)) Arrive();
                return;
            }

            lookTime += dt;
            Vector3 direction = destination - o.transform.position;
            if (direction.sqrMagnitude < 0.25f) direction = o.lastSeenDirection;
            o.LookAround(lookTime, 65f, 2f, direction, dt);
            if (lookTime < 0.7f || checkedCount == checkedSpots.Length) return;
            if (!TryPlanCheck(out var next))
            {
                checkedCount = checkedSpots.Length;
                return;
            }
            checkedSpots[checkedCount++] = next;
            destination = next;
            travelling = o.BuildThreatPath(destination);
            if (travelling) o.SetAnimation("Walk", NpcPosture.Stand);
            else Arrive();
        }

        private void Arrive()
        {
            var o = Owner;
            if (goingToSighting)
            {
                goingToSighting = false;
                until = o.simTime + o.searchDuration;
            }
            travelling = false;
            lookTime = 0f;
            o.hasLookBase = false;
            o.SetAnimation("LookAround", NpcPosture.Stand);
        }

        private bool TryPlanCheck(out Vector3 next)
        {
            var o = Owner;
            var sighting = o.lastSeenPosition;
            var room = o.House.RoomAt(sighting + Vector3.up * 0.1f);
            Vector3 best = default;
            float bestScore = float.PositiveInfinity;
            foreach (var door in o.House.Doors)
            {
                bool positive = door.IsPositiveSide(sighting);
                if (room != null && room != door.PositiveRoom && room != door.NegativeRoom) continue;
                Consider(door.EndPoint(positive), -0.4f);
                Consider(door.EndPoint(!positive), 0f);
            }
            foreach (var spot in o.House.Spots)
                if (spot.Room == room) Consider(spot.transform.position, 0.5f);
            if (o.House.TryGetStairRoute(sighting, sighting + Vector3.up * 3f, out var up, out _)) Consider(up, -0.2f);
            if (o.House.TryGetStairRoute(sighting, sighting - Vector3.up * 3f, out var down, out _)) Consider(down, -0.2f);
            next = best;
            return !float.IsPositiveInfinity(bestScore);

            void Consider(Vector3 point, float bias)
            {
                var delta = point - sighting;
                if (Mathf.Abs(delta.y) > 0.8f || delta.sqrMagnitude > o.searchWalkRange * o.searchWalkRange ||
                    delta.sqrMagnitude < 0.64f || (point - o.transform.position).sqrMagnitude < 0.36f) return;
                for (int i = 0; i < checkedCount; i++)
                    if ((checkedSpots[i] - point).sqrMagnitude < 0.64f) return;
                float distance = o.PathLength(o.transform.position, point, out _);
                if (distance < 0f || distance > o.searchWalkRange * 1.6f) return;
                float score = distance + bias - Vector3.Dot(delta.normalized, o.lastSeenDirection) * 0.8f;
                if (score >= bestScore) return;
                best = point;
                bestScore = score;
            }
        }
    }

    private sealed class HoldState : NpcState
    {
        private float elapsed;
        private bool thrown;
        public HoldState(NpcBrain owner) : base(owner) { }
        public override string Name => "Hold";
        public override void Enter(State<NpcBrain> previous)
        {
            elapsed = 0f;
            thrown = false;
            Owner.SetAnimation("HoldSquirrel", NpcPosture.Stand);
        }
        public override void Tick(float dt)
        {
            elapsed += dt;
            if (!thrown && elapsed >= 0.85f)
            {
                if (Owner.IsCarryingDefeatedPlayer)
                {
                    var extraction = FindFirstObjectByType<RaidExtraction>();
                    if (extraction != null && extraction.HasFrontDoor)
                    {
                        Machine.ChangeState<CarryOutState>();
                        return;
                    }
                }
                Owner.SetAnimation("ThrowSquirrel", NpcPosture.Stand);
                Owner.ReleaseCaughtPlayer();
                thrown = true;
            }
            if (elapsed >= 1.3f) Machine.ChangeState<RecoverState>();
        }
        public override void Exit(State<NpcBrain> next)
        {
            if (!thrown && next is not CarryOutState) Owner.ReleaseCaughtPlayer();
        }
    }

    private sealed class CarryOutState : NpcState
    {
        private RaidExtraction exit;
        private float deadline;
        private bool hasPath;
        private bool insideReached;
        private bool released;
        private float releaseTime;

        public CarryOutState(NpcBrain owner) : base(owner) { }
        public override string Name => "CarryOut";

        public override void Enter(State<NpcBrain> previous)
        {
            var o = Owner;
            exit = FindFirstObjectByType<RaidExtraction>();
            if (previous is not DoorState) deadline = Time.time + 30f;
            insideReached = false;
            released = false;
            hasPath = exit != null && o.BuildThreatPath(exit.InsideApproach, allowHiddenEdge: false);
            o.SetAnimation("HoldSquirrel", NpcPosture.Stand);
        }

        public override void Tick(float dt)
        {
            var o = Owner;
            if (released)
            {
                if (Time.time - releaseTime >= 0.42f) Machine.ChangeState<RecoverState>();
                return;
            }
            if (exit == null || !o.IsCarryingDefeatedPlayer || Time.time >= deadline)
            {
                Finish(o.transform.forward);
                return;
            }
            if (!insideReached)
            {
                if (!hasPath || o.PathStale)
                {
                    hasPath = o.BuildThreatPath(exit.InsideApproach, allowHiddenEdge: false);
                    if (!hasPath) return;
                }
                o.SetAnimation("Walk", NpcPosture.Stand);
                if (!o.FollowThreatPath(dt, o.walkSpeed, CarryDoorResume)) return;
                insideReached = true;
            }

            if (!exit.IsDoorOpen)
            {
                if (!o.FaceDirection(exit.Outward, dt, 8f)) return;
                o.SetAnimation("OpenDoor", NpcPosture.Stand);
                exit.OpenDoor(o.transform.position);
                return;
            }

            o.SetAnimation("Walk", NpcPosture.Stand);
            Vector3 position = o.transform.position;
            Vector3 remaining = exit.OutsideThrowPoint - position;
            remaining.y = 0f;
            float length = remaining.magnitude;
            if (length > 0.05f)
            {
                if (!o.FaceDirection(remaining, dt, 12f)) return;
                Vector3 movement = remaining / length * Mathf.Min(length, o.walkSpeed * dt);
                float step = movement.magnitude;
                if (step <= 0f) return;
                float allowed = o.SweepAllowed(position, movement, step, out _);
                o.transform.position = position + movement * (allowed / step);
                o.Speed = allowed / dt;
                return;
            }

            if (o.FaceDirection(exit.Outward, dt, 8f)) Finish(exit.Outward, expelled: true);
        }

        private void Finish(Vector3 direction, bool expelled = false)
        {
            released = true;
            releaseTime = Time.time;
            Owner.SetAnimation("ThrowSquirrel", NpcPosture.Stand);
            Owner.ReleaseCaughtPlayer(direction, expelled);
        }

        public override void Exit(State<NpcBrain> next)
        {
            if (!released && next is not DoorState) Owner.ReleaseCaughtPlayer();
        }
    }

    private sealed class RecoverState : NpcState
    {
        private float elapsed;
        public RecoverState(NpcBrain owner) : base(owner) { }
        public override string Name => "Recover";
        public override void Enter(State<NpcBrain> previous)
        {
            elapsed = 0f;
            Owner.SetAnimation("Idle", NpcPosture.Stand);
        }
        public override void Tick(float dt)
        {
            elapsed += dt;
            if (elapsed < 2.5f) return;
            Owner.ResumeDailyLife();
        }
    }
}
