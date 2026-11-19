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
    [SerializeField, Min(0f), Tooltip("After catching and throwing the squirrel he calms down this long: only reacts to it right in front of him.")]
    private float postCatchCalm = 8f;

    private float sightGain = 1f;
    private bool sightByProximity;
    private float calmUntil = float.NegativeInfinity;
    [SerializeField, Min(0.1f)] private float lostSightDelay = 1.5f;
    [SerializeField, Min(0.5f), Tooltip("Look around at the last seen spot this long, then go back to the interrupted activity.")]
    private float searchDuration = 3.5f;
    [SerializeField, Min(0f), Tooltip("Only walk to the last seen spot when it is this close; otherwise look around in place.")]
    private float searchWalkRange = 4f;
    [Header("Chase and attack")]
    [SerializeField, Min(0.1f)] private float chaseSpeed = 2.8f;
    [Tooltip("Start a grab when the (predicted) squirrel is this close horizontally.")]
    [SerializeField, Min(0.2f)] private float attackRange = 2.0f;
    [Tooltip("Highest point above his feet he can snatch from (a squirrel mid-jump or on a shelf).")]
    [SerializeField, Min(0.5f)] private float grabMaxHeight = 2.1f;
    [Tooltip("Radius of the grab zone around his reaching hand / in front of his chest.")]
    [SerializeField, Min(0.05f)] private float grabRadius = 0.5f;
    [SerializeField, Min(0.02f)] private float grabWindup = 0.15f;
    [SerializeField, Min(0.05f)] private float grabStrike = 0.35f;
    [SerializeField, Min(0.1f)] private float attackDuration = 0.75f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.4f;
    [Tooltip("Forward lunge speed during the strike.")]
    [SerializeField, Min(0f)] private float lungeSpeed = 3.4f;
    [Tooltip("Seconds ahead he aims, from the squirrel's current velocity.")]
    [SerializeField, Range(0f, 0.8f)] private float leadTime = 0.3f;

    private PlayerCaptureResponse capture;
    private NpcAnimatorBridge animationBridge;
    private readonly RaycastHit[] sightHits = new RaycastHit[64];
    private Vector3 lastSeenPosition;
    private float visibility;
    private float lastSeenAt = float.NegativeInfinity;
    private float nextAttackAt;
    private float searchUntil;
    private float searchRepathAt;
    private int searchPoint;
    private int doorResume;
    private bool seesSquirrel;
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
        if (!InGrabWindow(target, attackRange)) return false;
        if (simTime - reachCheckAt < 0.15f) return reachCheckResult;
        reachCheckAt = simTime;
        reachCheckResult = false;
        if (!ClearReach(target)) return false;
        var flat = target - transform.position;
        flat.y = 0f;
        if (flat.magnitude <= 0.9f) return reachCheckResult = true; // right in front of him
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
    public bool IsSeated => Machine?.Current is PerformState && Posture == NpcPosture.Sit;
    public Vector3 SeatPosition => Target != null ? Target.SeatPosition : transform.position;
    public bool HasSeat => IsSeated && Target != null && Target.HasSeat;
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

    private void UpdateAwareness(float dt)
    {
        if (squirrel == null)
            squirrel = FindFirstObjectByType<PlayerController>();
        if (squirrel == null || !squirrel.isActiveAndEnabled) return;
        if (capture == null) capture = squirrel.GetComponent<PlayerCaptureResponse>();
        if (capture == null) capture = squirrel.gameObject.AddComponent<PlayerCaptureResponse>();
        TrackSquirrel(dt);

        // Asleep: sees nothing.
        bool asleep = Posture == NpcPosture.Lie && Machine.Current is PerformState;
        seesSquirrel = !asleep && capture.CanBeCaught && CanSeeSquirrel();
        if (seesSquirrel)
        {
            lastSeenPosition = squirrel.transform.position;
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

        if (Machine.Current is AttackState || Machine.Current is HoldState || Machine.Current is RecoverState)
            return;
        if (!seesSquirrel || visibility < 1f || Machine.Current is ChaseState) return;
        if (Machine.Current is DoorState)
        {
            doorResume = 1;
            return;
        }
        ReleaseActivity();
        doorResume = 1;
        Machine.ChangeState<ChaseState>();
    }

    private bool CanSeeSquirrel()
    {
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
        float halfAngle = calm ? 35f : sightAngle * 0.5f;
        sightByProximity = false;
        if (angle > halfAngle)
        {
            // Outside his view: only a squirrel moving right next to him is felt (never while calming down).
            if (calm || flat.sqrMagnitude > proximitySense * proximitySense || squirrelVelocity.magnitude < 1f)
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
        doorResume = 0;
        heard = 0f;
        hasNoise = false;
        runToNoise = false;
        var spot = interruptedSpot;
        interruptedSpot = null;
        if (spot != null && !spot.Occupied && BuildPath(spot.transform.position))
        {
            Target = spot;
            spot.Occupied = true;
            Note($"back to {spot.Room.RoomId}/{spot.ActivityId}");
            Machine.ChangeState<MoveState>();
            return;
        }
        Machine.ChangeState<ThinkState>();
    }

    private bool BuildThreatPath(Vector3 position)
    {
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
        if (StepTowards(corners[cornerIndex], dt, 0.01f, speed)) cornerIndex++;
        return cornerIndex >= corners.Count;
    }

    private void BeginSearch()
    {
        searchUntil = simTime + searchDuration;
        searchRepathAt = 0f;
        searchPoint = 0;
        doorResume = 2;
        Machine.ChangeState<SearchState>();
    }

    private void ReleaseCaughtPlayer()
    {
        if (capture != null && capture.Captor == this)
        {
            capture.Throw(transform.forward);
            // Dealt with it: give the player a real chance to get away before he reacts again.
            calmUntil = simTime + postCatchCalm;
            visibility = 0f;
        }
    }

    private sealed class ChaseState : NpcState
    {
        private float repath;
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
            // Snatch early: aim where the squirrel is heading, on the ground or in the air.
            if (o.seesSquirrel && o.simTime >= o.nextAttackAt &&
                (o.CanReachNow(o.SquirrelPosition) ||
                 (o.InGrabWindow(o.PredictedSquirrel(o.leadTime), o.attackRange) &&
                  o.CanReachNow(o.PredictedSquirrel(o.leadTime)))))
            {
                o.Machine.ChangeState<AttackState>();
                return;
            }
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
        private float lookTime;
        public SearchState(NpcBrain owner) : base(owner) { }
        public override string Name => "Search";
        public override void Enter(State<NpcBrain> previous)
        {
            Owner.SetAnimation("Walk", NpcPosture.Stand);
            lookTime = 0f;
            Owner.hasLookBase = false;
        }
        public override void Tick(float dt)
        {
            var o = Owner;
            if (o.simTime >= o.searchUntil)
            {
                o.ResumeDailyLife();
                return;
            }
            // One short walk to where the squirrel was last seen (if near), then just look around there.
            if (o.searchPoint == 0 && o.simTime >= o.searchRepathAt)
            {
                o.searchPoint = 1;
                var flat = Vector3.ProjectOnPlane(o.lastSeenPosition - o.transform.position, Vector3.up);
                if (flat.magnitude > o.searchWalkRange || !o.BuildThreatPath(o.lastSeenPosition))
                {
                    o.corners.Clear();
                    o.cornerIndex = 0;
                }
            }
            if (o.FollowThreatPath(dt, o.walkSpeed, 2))
            {
                o.SetAnimation("LookAround", NpcPosture.Stand);
                lookTime += dt;
                o.LookAround(lookTime, 80f, 1.6f, o.lastSeenPosition - o.transform.position, dt);
            }
            else o.SetAnimation("Walk", NpcPosture.Stand);
        }
    }

    // Titan-style snatch: a short wind-up turning onto where the squirrel is going, then a lunge with the arm
    // thrown at it. The grab zone follows the squirrel's height (floor, mid-jump, shelf) so jumping is no escape
    // unless it is out of reach; ends in a short recovery before he can try again.
    private sealed class AttackState : NpcState
    {
        private float elapsed;
        public AttackState(NpcBrain owner) : base(owner) { }
        public override string Name => "Attack";
        public override void Enter(State<NpcBrain> previous)
        {
            elapsed = 0f;
            Owner.AttackProgress = 0f;
            Owner.GrabReach = 0f;
            Owner.GrabTarget = Owner.PredictedSquirrel(Owner.leadTime);
            Owner.SetAnimation("Attack", NpcPosture.Stand);
        }

        public override void Exit(State<NpcBrain> next)
        {
            Owner.GrabReach = 0f;
        }

        public override void Tick(float dt)
        {
            var o = Owner;
            elapsed += dt;
            o.AttackProgress = Mathf.Clamp01(elapsed / o.attackDuration);
            float strikeEnd = o.grabWindup + o.grabStrike;
            // Keep re-aiming at where it will be by the time the hand gets there.
            float timeToHand = Mathf.Max(0f, strikeEnd * 0.6f - elapsed);
            o.GrabTarget = o.PredictedSquirrel(Mathf.Min(o.leadTime, timeToHand + 0.1f));

            if (elapsed < o.grabWindup)
            {
                o.GrabReach = 0.35f * (elapsed / o.grabWindup);
                o.FacePointFast(o.GrabTarget, dt, 2.5f);
                return;
            }

            if (elapsed < strikeEnd)
            {
                float s = (elapsed - o.grabWindup) / o.grabStrike;
                o.GrabReach = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(s * 2.2f));
                o.FacePointFast(o.GrabTarget, dt, 2.5f);
                // Lunge toward it, stopping a little short so the arm (not the body) does the catching.
                var flat = o.GrabTarget - o.transform.position;
                flat.y = 0f;
                if (flat.magnitude > 0.55f)
                    o.StepTowards(o.transform.position + flat.normalized * Mathf.Min(flat.magnitude - 0.5f, 1f), dt, 0.01f, o.lungeSpeed);
                if (o.TryGrabNow())
                {
                    Machine.ChangeState<HoldState>();
                    return;
                }
                return;
            }

            o.GrabReach = Mathf.MoveTowards(o.GrabReach, 0f, dt / Mathf.Max(0.05f, o.attackDuration - strikeEnd));
            if (elapsed < o.attackDuration) return;
            o.nextAttackAt = o.simTime + o.attackCooldown;
            Machine.ChangeState<ChaseState>();
        }
    }

    private bool TryGrabNow()
    {
        if (capture == null || !capture.CanBeCaught) return false;
        var body = SquirrelPosition;
        if (!InGrabWindow(body, attackRange)) return false;
        // Either the reaching hand gets it, or it is inside the zone the arm sweeps in front of him at its height.
        var sweep = transform.position + transform.forward * 0.6f;
        sweep.y = Mathf.Clamp(body.y, transform.position.y + 0.05f, transform.position.y + grabMaxHeight);
        bool touch = Vector3.Distance(CatchHandPosition, body) <= grabRadius ||
                     Vector3.Distance(sweep, body) <= grabRadius + 0.1f;
        if (!touch) return false;
        if (!ClearReach(body)) return false; // not through a wall / sofa back / table top
        if (!capture.TryCatch(this)) return false;
        RaiseCaught();
        return true;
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
