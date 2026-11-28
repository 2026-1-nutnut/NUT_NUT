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
    [Header("Chase and attack")]
    [SerializeField, Min(0.1f)] private float chaseSpeed = 2.8f;
    [Tooltip("Start a grab when the squirrel is this close horizontally.")]
    [SerializeField, Min(0.2f)] private float attackRange = 1.5f;
    [Tooltip("Highest point above his feet he can snatch from (a squirrel mid-jump or on a shelf).")]
    [SerializeField, Min(0.5f)] private float grabMaxHeight = 2.1f;
    [Tooltip("Contact radius around the animated hand.")]
    [SerializeField, Min(0.05f)] private float grabRadius = 0.12f;
    [SerializeField, Min(0.02f)] private float grabWindup = 0.4f;
    [SerializeField, Min(0.05f)] private float grabStrike = 0.18f;
    [SerializeField, Min(0.1f)] private float grabRecovery = 0.75f;
    [SerializeField] private AudioClip grabCue;
    [Tooltip("Forward lunge speed during the strike.")]
    [SerializeField, Min(0f)] private float lungeSpeed = 3.4f;
    [Tooltip("Seconds ahead he aims, from the squirrel's current velocity.")]
    [SerializeField, Range(0f, 0.8f)] private float leadTime = 0.12f;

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
    public float AttackProgress { get; private set; }
    // 0..1 how far the grab is extended (bridge drives the arm / crouch from it).
    public float GrabReach { get; private set; }
    public Vector3 GrabTarget { get; private set; }
    internal float GrabPreparation { get; private set; }
    internal bool GrabContactActive { get; private set; }
    private Vector3 previousGrabHand;
    private bool hasGrabHandSample;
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

    private Vector3 PredictedSquirrel(float ahead)
    {
        var v = squirrelVelocity;
        var p = SquirrelPosition + v * ahead;
        // don't predict through the floor
        if (p.y < transform.position.y + 0.05f) p.y = transform.position.y + 0.05f;
        return p;
    }

    // Height window + horizontal reach only (cheap). CanReachNow adds the "nothing in the way" checks.
    private bool InGrabWindow(Vector3 target, float horizontalRange)
    {
        var local = target - transform.position;
        if (local.y < -0.3f || local.y > grabMaxHeight) return false;
        return new Vector2(local.x, local.z).magnitude <= horizontalRange;
    }

    // Arm can get there: a clear line from the chest, or (crouching) from low in front of him - under a table.
    private bool ClearReach(Vector3 target)
    {
        var chest = transform.position + Vector3.up * 1.2f;
        if (ClearSight(chest, target)) return true;
        var low = transform.position + Vector3.up * 0.45f + transform.forward * 0.25f;
        return ClearSight(low, target);
    }

    private float reachCheckAt = float.NegativeInfinity;
    private bool reachCheckResult;
    private NavMeshPath reachPath;

    // Only lunge when he can actually get his hand on it from about here: a clear reach AND no detour around
    // furniture (walking distance to below the squirrel close to the straight distance). Otherwise keep
    // chasing so the path takes him around the sofa / table instead of grabbing at air from behind it.
    private bool CanReachNow(Vector3 target)
    {
        if (OccupiedUtilityBox is { IsOpenForGrab: false }) return false;
        if (!InGrabWindow(target, attackRange)) return false;
        if (!ClearReach(target)) return false;
        if (simTime - reachCheckAt < 0.15f) return reachCheckResult;
        reachCheckAt = simTime;
        reachCheckResult = false;
        var flat = target - transform.position;
        flat.y = 0f;
        if (flat.magnitude <= 0.9f) return reachCheckResult = true; // right in front of him
        // Hiding under a table he saw it dive under: reach in from the edge (no walkable floor under it).
        if (SquirrelHidden && sawSquirrelHide) return reachCheckResult = true;
        if (!NavMesh.SamplePosition(new Vector3(target.x, transform.position.y, target.z), out var ground, 0.6f, NavMesh.AllAreas) ||
            Mathf.Abs(ground.position.y - transform.position.y) > 0.3f)
            return reachCheckResult = true; // on furniture / no floor right under it: reach from where he stands
        if (reachPath == null) reachPath = new NavMeshPath();
        if (!NavMesh.CalculatePath(transform.position, ground.position, NavMesh.AllAreas, reachPath) ||
            reachPath.status != NavMeshPathStatus.PathComplete) return false;
        float walk = 0f;
        var c = reachPath.corners;
        for (int i = 1; i < c.Length; i++) walk += Vector3.Distance(c[i - 1], c[i]);
        return reachCheckResult = walk <= attackRange + 0.6f && walk <= flat.magnitude * 1.35f + 0.3f;
    }
    public bool IsGrabbing => Machine?.Current is AttackState;
    public bool IsHolding => Machine?.Current is HoldState;
    public Vector3 CatchHandPosition => animationBridge != null ? animationBridge.HandPosition :
        transform.position + transform.forward * 0.6f + Vector3.up;

    private void InitializeThreatStates()
    {
        animationBridge = GetComponent<NpcAnimatorBridge>();
        Machine.Register(new ChaseState(this));
        Machine.Register(new SearchState(this));
        Machine.Register(new AttackState(this));
        Machine.Register(new HoldState(this));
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
            sawSquirrelHide = seesSquirrel && (visibility >= 0.6f || Machine.Current is ChaseState || Machine.Current is AttackState);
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
                !(Machine.Current is ChaseState) && !(Machine.Current is AttackState) && !(Machine.Current is HoldState))
                FacePoint(SquirrelPosition, dt);
        }
        else visibility = Mathf.MoveTowards(visibility, 0f, dt / 1.2f);

        if (visibility < 0.12f) visualNoticeShown = false;
        if (Machine.Current is AttackState || Machine.Current is HoldState || Machine.Current is RecoverState)
            return;
        if (!seesSquirrel || Machine.Current is ChaseState ||
            (Machine.Current is DoorState && doorResume == 1)) return;
        if (!visualNoticeShown && visibility >= 0.22f)
        {
            visualNoticeShown = true;
            PlayThreatCue(noticeCue, 0.55f);
        }
        if (visibility < 1f) return;
        spottedUntil = simTime + 0.55f;
        if (!phaseSearchPending) ClearInvestigationNoise();
        if (Machine.Current is DoorState)
        {
            doorResume = 1;
            return;
        }
        ReleaseActivity();
        doorResume = 1;
        Machine.ChangeState<ChaseState>();
    }

    private bool IsWatching => visualNoticeShown && seesSquirrel && visibility < 1f &&
        Machine?.Current is not (ChaseState or AttackState or HoldState or RecoverState or DoorState);

    private void PlayThreatCue(AudioClip cue, float volume)
    {
        if (cue != null && Application.isPlaying) AudioSource.PlayClipAtPoint(cue, transform.position, volume);
    }

    private RaidUtilityHideBox OccupiedUtilityBox => RaidUtilityItems.Current?.GetOccupiedBox(squirrel);

    internal bool CanWitnessBoxEntry(PlayerController entering)
    {
        if (squirrel != entering || capture == null || !capture.CanBeCaught || IsSleeping ||
            (visibility < 1f && Machine?.Current is not (ChaseState or AttackState)))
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
        // He watched it dive under the furniture: he knows where it is even though the table top is in the way.
        if (!directSightOnly && SquirrelHidden && sawSquirrelHide && !calm)
        {
            sightByProximity = false;
            sightGain = 1f;
            return true;
        }
        // Hidden under furniture: invisible unless he saw it go in, or it moves right next to him.
        if (!directSightOnly && SquirrelHidden && !sawSquirrelHide &&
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

    private bool BuildThreatPath(Vector3 position)
    {
        if (SquirrelHidden && BuildEdgePath(position)) return true;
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

    [SerializeField, Min(0f), Tooltip("A missed grab that ended this close to the squirrel counts as a near miss.")]
    private float nearMissDistance = 0.9f;

    public float GrabWindupTime => grabWindup;

    [SerializeField, Min(0f), Tooltip("A hidden squirrel that moves this close to him is noticed anyway.")]
    private float hiddenRevealDistance = 1f;
    [SerializeField, Min(0f), Tooltip("Seconds he glares at a squirrel he saw hide but cannot reach before giving up.")]
    private float hiddenStareTime = 4f;
    private bool sawSquirrelHide;
    // The squirrel is inside a HidingSpot; SawSquirrelHide = he saw it go in (so it is not hidden from him).
    public bool SquirrelHidden { get; private set; }
    public bool SawSquirrelHide => sawSquirrelHide;

    private void RaiseGrabMoment(GrabMoment moment, Vector3 point) => GrabMomentRaised?.Invoke(this, moment, point);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGrabEvents() => GrabMomentRaised = null;

    private void ReleaseCaughtPlayer()
    {
        if (capture != null && capture.Captor == this)
        {
            RaiseGrabMoment(GrabMoment.Thrown, SquirrelPosition);
            capture.Throw(transform.forward);
            // Dealt with it: give the player a real chance to get away before he reacts again.
            calmUntil = simTime + postCatchCalm;
            visibility = 0f;
        }
    }

    private sealed class ChaseState : NpcState
    {
        private float repath;
        private float stare;
        public ChaseState(NpcBrain owner) : base(owner) { }
        public override string Name => "Chase";
        public override void Enter(State<NpcBrain> previous)
        {
            Owner.ReleaseActivity(); // also covers a chase that started mid-door (target was kept until then)
            Owner.SetAnimation("Run", NpcPosture.Stand);
            repath = 0f;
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
            if (o.seesSquirrel && o.CanReachNow(o.SquirrelPosition))
            {
                stare = 0f;
                o.Machine.ChangeState<AttackState>();
                return;
            }
            // It dived under a table in front of him and his arm cannot get in: he glares from the edge for a
            // while, then gives up on that spot and searches around (the squirrel got away by hiding).
            var gap = o.SquirrelPosition - o.transform.position; gap.y = 0f;
            if (o.SquirrelHidden && o.sawSquirrelHide && gap.magnitude <= o.attackRange && o.OccupiedUtilityBox == null)
            {
                o.SetAnimation("LookAround", NpcPosture.Stand);
                o.FacePoint(o.SquirrelPosition, dt);
                stare += dt;
                if (stare < o.hiddenStareTime) return;
                stare = 0f;
                o.sawSquirrelHide = false;
                o.visibility = 0f;
                o.Note("can't reach it under the furniture, gives up");
                o.BeginSearch();
                return;
            }
            stare = 0f;
            o.SetAnimation("Run", NpcPosture.Stand);
            if ((repath -= dt) <= 0f)
            {
                repath = 0.35f;
                o.BuildThreatPath(o.lastSeenPosition);
            }
            o.FollowThreatPath(dt, o.chaseSpeed, 1);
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

    private sealed class AttackState : NpcState
    {
        private float elapsed;
        private Vector3 strikeDirection;
        public AttackState(NpcBrain owner) : base(owner) { }
        public override string Name => "Attack";
        public override void Enter(State<NpcBrain> previous)
        {
            elapsed = 0f;
            strikeDirection = Vector3.zero;
            Owner.AttackProgress = 0f;
            Owner.GrabReach = 0f;
            Owner.GrabPreparation = 0f;
            Owner.GrabContactActive = false;
            Owner.hasGrabHandSample = false;
            Owner.GrabTarget = Owner.SquirrelPosition;
            Owner.SetAnimation("Attack", NpcPosture.Stand);
            Owner.PlayThreatCue(Owner.grabCue, 0.65f);
            Owner.RaiseGrabMoment(GrabMoment.Windup, Owner.GrabTarget);
        }

        public override void Exit(State<NpcBrain> next)
        {
            Owner.GrabReach = 0f;
            Owner.GrabPreparation = 0f;
            Owner.GrabContactActive = false;
            Owner.hasGrabHandSample = false;
        }

        public override void Tick(float dt)
        {
            var o = Owner;
            float previous = elapsed;
            elapsed += dt;
            float strikeEnd = o.grabWindup + o.grabStrike;
            o.AttackProgress = Mathf.Clamp01(elapsed / (strikeEnd + o.grabRecovery));
            float aimUntil = o.grabWindup * 0.7f;
            if (strikeDirection == Vector3.zero)
            {
                if (o.seesSquirrel) o.GrabTarget = o.PredictedSquirrel(o.leadTime);
                o.FacePointFast(o.GrabTarget, Mathf.Clamp(aimUntil - previous, 0f, dt), 2.5f);
                if (elapsed >= aimUntil)
                {
                    strikeDirection = o.transform.forward;
                    float distance = Mathf.Clamp(Vector3.Dot(o.GrabTarget - o.transform.position, strikeDirection), 0.45f, o.attackRange);
                    float height = Mathf.Clamp(o.GrabTarget.y - o.transform.position.y, 0.05f, o.grabMaxHeight);
                    o.GrabTarget = o.transform.position + strikeDirection * distance + Vector3.up * height;
                }
            }
            if (elapsed < o.grabWindup)
            {
                o.GrabPreparation = Mathf.SmoothStep(0f, 1f, elapsed / o.grabWindup);
                return;
            }

            o.GrabContactActive = previous < strikeEnd;
            if (o.GrabContactActive)
            {
                float strikeTime = Mathf.Min(elapsed, strikeEnd) - Mathf.Max(previous, o.grabWindup);
                float reach = Mathf.Clamp01((elapsed - o.grabWindup) / (o.grabStrike * 0.7f));
                o.GrabReach = Mathf.SmoothStep(0f, 1f, reach);
                o.GrabPreparation = 1f - o.GrabReach;
                float remaining = Vector3.Dot(o.GrabTarget - o.transform.position, strikeDirection) - 0.45f;
                if (remaining > 0.01f && strikeTime > 0f && o.lungeSpeed > 0f)
                    o.StepTowards(o.transform.position + strikeDirection * remaining, strikeTime, 0.01f, o.lungeSpeed);
                return;
            }

            if (previous < strikeEnd && o.Machine.Current == this)
            {
                // The swing is over and he did not get it (a catch switches to HoldState).
                float miss = Vector3.Distance(o.GrabTarget, o.SquirrelPosition);
                bool near = miss <= o.nearMissDistance;
                o.RaiseGrabMoment(near ? GrabMoment.NearMiss : GrabMoment.Missed, o.SquirrelPosition);
                if (near) o.Note($"just missed the squirrel ({miss:F2} m)");
            }
            o.GrabReach = 1f - Mathf.SmoothStep(0f, 1f, (elapsed - strikeEnd) / o.grabRecovery);
            if (elapsed < strikeEnd + o.grabRecovery) return;
            if (o.seesSquirrel || o.simTime - o.lastSeenAt < o.lostSightDelay)
                Machine.ChangeState<ChaseState>();
            else o.BeginSearch();
        }
    }

    // Called after the Animator and the arm solver have posed the hand for this frame.
    internal void SampleGrabHand(Vector3 elbow, Vector3 hand)
    {
        if (!IsGrabbing) return;
        Vector3 from = hasGrabHandSample ? previousGrabHand : hand;
        previousGrabHand = hand;
        hasGrabHandSample = true;
        if (!GrabContactActive || capture == null || !capture.CanBeCaught || squirrelCollider == null ||
            OccupiedUtilityBox is { IsOpenForGrab: false }) return;

        int count = Physics.OverlapCapsuleNonAlloc(from, hand, grabRadius, grabHits,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == grabHits.Length) return;
        bool overlapsSquirrel = false;
        for (int i = 0; i < count; i++)
        {
            var hit = grabHits[i];
            if (hit == squirrelCollider) overlapsSquirrel = true;
            else if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(squirrel.transform)) return;
        }
        if (!overlapsSquirrel || !ClearSight(elbow, hand) || !capture.TryCatch(this)) return;
        Machine.ChangeState<HoldState>();
        RaiseCaught();
        RaiseGrabMoment(GrabMoment.Caught, SquirrelPosition);
    }

    private void FacePointFast(Vector3 point, float dt, float multiplier)
    {
        var dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation,
            Quaternion.LookRotation(dir, Vector3.up), turnSpeed * multiplier * dt);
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
                Owner.SetAnimation("ThrowSquirrel", NpcPosture.Stand);
                Owner.ReleaseCaughtPlayer();
                thrown = true;
            }
            if (elapsed >= 1.3f) Machine.ChangeState<RecoverState>();
        }
        public override void Exit(State<NpcBrain> next)
        {
            if (!thrown) Owner.ReleaseCaughtPlayer();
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
