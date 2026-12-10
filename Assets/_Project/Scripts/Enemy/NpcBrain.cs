using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Daily-life NPC for the house (middle-aged resident).
//
//  Sleep    -> starts in a bedroom, can react to a nearby intruder, and stays awake at the raid alert threshold
//  Think    -> scores routine ActivitySpots (needs x room preference / travel, a little randomness, cooldowns)
//  Move     -> follows a NavMesh path; a NavMesh link across a doorway hands over to DoorTraverse
//  Door     -> face the door, open it if closed, walk through, then close it or leave it open
//              (entering a room uses the room's enter policy, leaving into a hall uses the exit policy)
//  Arrive   -> turn to face the activity
//  Perform  -> stay for the activity's duration, restoring needs; maybe chain another activity in the room
//
// Movement is a plain path follower driven by Tick(dt) so it can be simulated without the player loop.
// Interrupt hooks for W3-8 (hearing/sight/chase) go in front of Think.
[DisallowMultipleComponent]
public sealed partial class NpcBrain : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float walkSpeed = 1.35f;
    [SerializeField, Min(30f)] private float turnSpeed = 300f;
    [SerializeField, Min(0f), Tooltip("Within this distance of a path corner he heads for the next one when the way is straight.")]
    private float cornerSkipDistance = 0.35f;

    [Header("Decision")]
    [SerializeField] private NpcNeeds needs = new NpcNeeds();
    [SerializeField, Range(0f, 0.5f)] private float randomness = 0.15f;
    [SerializeField, Min(0f), Tooltip("Score divisor per metre of walking.")]
    private float distanceCost = 0.06f;
    [SerializeField, Min(0f), Tooltip("Extra metres counted for changing floors.")]
    private float floorChangeCost = 1f;
    [SerializeField, Min(0f), Tooltip("Other floor's score multiplier right after changing floors (low = he stays a while first).")]
    private float otherFloorBase = 0.25f;
    [SerializeField, Min(0f), Tooltip("Extra other-floor multiplier gained per minute spent on the same floor.")]
    private float floorBoredomPerMinute = 3f;
    [SerializeField, Range(0f, 1f)] private float recentRoomPenalty = 0.8f;
    [SerializeField, Range(0f, 1f), Tooltip("Extra penalty for picking another spot in the room he is already in.")]
    private float currentRoomPenalty = 0.7f;
    [SerializeField, Range(0.1f, 2f), Tooltip("Multiplies every activity's duration (lower = changes activity more often).")]
    private float activityTimeScale = 0.4f;
    [SerializeField, Min(0f), Tooltip("Activities last at least this long (seconds), so short ones still read.")]
    private float minActivityTime = 5f;
    [SerializeField, Min(3f), Tooltip("No activity lasts longer than this (seconds).")]
    private float maxActivityTime = 22f;
    [SerializeField, Range(0f, 1f), Tooltip("Multiplies each spot's chance to chain another activity in the same room.")]
    private float chainScale = 0.4f;
    [SerializeField, Range(0f, 2f), Tooltip("Multiplies room close chances: tidy people close more doors.")]
    private float tidiness = 1f;
    [SerializeField] private int randomSeed = 0;

    [Header("Debug (TEMP)")]
    [SerializeField] private bool showDebugHud;
    [SerializeField] private bool showNoiseDebugPanel;
    [SerializeField] private bool logDecisions;

    private System.Random rng;
    private readonly List<Vector3> corners = new List<Vector3>();
    private NavMeshPath scratchPath;
    private int cornerIndex;
    private readonly Queue<RoomZone> recentRooms = new Queue<RoomZone>();
    private float simTime;
    private float floorSince;
    private RoomZone lastActivityRoom;
    private readonly RaycastHit[] movementHits = new RaycastHit[64];

    public StateMachine<NpcBrain> Machine { get; private set; }
    public NpcNeeds Needs => needs;
    public ActivitySpot Target { get; private set; }
    public RoomZone CurrentRoom { get; private set; }
    public string AnimationKey { get; private set; } = "Idle";
    public NpcPosture Posture { get; private set; } = NpcPosture.Stand;
    public float Speed { get; private set; }
    private float acornStunRemaining;
    internal bool IsAcornStunned => acornStunRemaining > 0f;
    public float SimTime => simTime;
    public string StateName => Machine?.CurrentStateName ?? "";
    internal System.Func<ActivitySpot, float> RoutineWeight { get; set; }
    internal ActivitySpot RoutineBed { get; set; }
    internal System.Func<RoomZone, RoomZone, ActivitySpot, DoorPolicy?> RoutineDoorPolicy { get; set; }
    internal bool StartWithRoutineActivity { get; set; }
    internal bool IsInStartingRoutineActivity =>
        StartWithRoutineActivity && Machine is { Current: PerformState, Previous: null };

    // Verification counters / log.
    public readonly List<string> Log = new List<string>();
    public readonly Dictionary<string, int> RoomVisits = new Dictionary<string, int>();
    public readonly Dictionary<string, int> ActivityCounts = new Dictionary<string, int>();
    public int DoorsOpened, DoorsClosed, DoorsLeftOpen, DoorCloseSkipped, StuckCount, FloorChanges;

    public event System.Action<string> OnAnimationKeyChanged;
    internal event System.Action<ActivitySpot, bool> OnActivityPresentationEnded;
    internal ActivitySpot PresentationActivity =>
        isActiveAndEnabled && (Machine?.Current is PerformState || IsSleeping) ? Target : null;
    internal float ActivitySecondsRemaining => Machine?.Current is PerformState activity ? activity.SecondsRemaining : 0f;
    internal bool ActivityCoversMovementNoise => AlertLevel < NpcAlertLevel.Searching &&
        ThreatLevel == ThreatLevel.None && !IsPausingForAttention &&
        PresentationActivity is { IsPresenting: true, CanCoverMovementNoise: true };

    private void EndActivityPresentation(ActivitySpot spot, bool completed)
    {
        if (spot != null) OnActivityPresentationEnded?.Invoke(spot, completed);
    }

    internal bool AlignActivityHips => (IsSleeping || Machine?.Current is PerformState) && Target != null &&
        Target.HasAnimationSpot && (Posture == NpcPosture.Sit || Posture == NpcPosture.Lie);
    internal bool IsArrivingAtActivity => Machine?.Current is ArriveState;

    internal bool IsFollowingUp(ActivitySpot spot) => spot != null && (pendingFollowUp == spot || Target == spot);

    private HouseNavigation House => HouseNavigation.Current;

    private void Awake()
    {
        rng = new System.Random(randomSeed != 0 ? randomSeed : System.Environment.TickCount);
        scratchPath = new NavMeshPath();
        needs.Reset(rng);
        Machine = new StateMachine<NpcBrain>();
        Machine.Register(new SleepState(this));
        Machine.Register(new ThinkState(this));
        Machine.Register(new MoveState(this));
        Machine.Register(new DoorState(this));
        Machine.Register(new ArriveState(this));
        Machine.Register(new PerformState(this));
        InitializeThreatStates();
    }

    private void Start()
    {
        ThreatHud.Register(this, gameObject);
        if (StartWithRoutineActivity && TryStartRoutineActivity())
            return;

#if UNITY_EDITOR
        startingBed = RaidDebugStart.Enabled && GameManager.IsRaidScene(gameObject.scene.name)
            ? null : ResolveStartingBed();
#else
        startingBed = ResolveStartingBed();
#endif
        if (startingBed != null)
        {
            SetAlertLevel(NpcAlertLevel.Quiet);
            Target = startingBed;
            Machine.Start<SleepState>();
            return;
        }

        SnapToNavMesh();
        SetAlertLevel(NpcAlertLevel.Awake);
        Machine.Start<ThinkState>();
    }

    private bool TryStartRoutineActivity()
    {
        var house = House;
        var scene = gameObject.scene;
        if (RoutineWeight == null || house == null || !house.IsBuilt || house.gameObject.scene != scene)
            return false;

        var candidates = new List<(ActivitySpot spot, Vector3 walkingPosition)>();
        foreach (var spot in house.Spots)
        {
            if (spot == null || !spot.isActiveAndEnabled || spot.gameObject.scene != scene ||
                spot.Room == null || spot.Occupied || spot.FollowUpOnly || spot.ActivityId == "Sleep" ||
                RoutineWeight(spot) <= 0f)
                continue;

            var position = spot.transform.position;
            if (NavMesh.SamplePosition(position, out var hit, 0.6f, NavMesh.AllAreas) &&
                Mathf.Abs(hit.position.y - position.y) < 0.4f)
                candidates.Add((spot, hit.position));
        }

        if (candidates.Count == 0) return false;

        var (selected, walkingPosition) = candidates[rng.Next(candidates.Count)];
        transform.position = walkingPosition;
        var facing = selected.FacingDirection;
        if (facing.sqrMagnitude >= 0.0001f)
            transform.rotation = Quaternion.LookRotation(facing, Vector3.up);

        Target = selected;
        selected.Occupied = true;
        SetAlertLevel(NpcAlertLevel.Awake);
        Machine.Start<PerformState>();
        return true;
    }

    private ActivitySpot ResolveStartingBed()
    {
        if (RoutineWeight == null) return FindStartingBed();

        var bed = RoutineBed;
        return bed != null && bed.gameObject.scene == gameObject.scene && bed.Room != null &&
            bed.isActiveAndEnabled && !bed.Occupied && bed.ActivityId == "Sleep" &&
            bed.Posture == NpcPosture.Lie && bed.HasAnimationSpot ? bed : null;
    }

    private void Update() => Tick(Time.deltaTime);

    internal bool TryStunWithAcorn(float duration)
    {
        if (!isActiveAndEnabled || Machine?.Current == null || IsHolding) return false;
        acornStunRemaining = Mathf.Max(acornStunRemaining, duration);
        Speed = 0f;
        return true;
    }

    public void Tick(float dt)
    {
        if (dt <= 0f || Machine == null) return;
        if (IsAcornStunned)
        {
            acornStunRemaining = Mathf.Max(0f, acornStunRemaining - dt);
            return;
        }
        if (House == null || !House.IsBuilt) return;
        simTime += dt;
        needs.Decay(dt);
        Speed = 0f;
        if (IsCarryingDefeatedPlayer)
        {
            Machine.Tick(dt);
        }
        else
        {
            UpdateAwareness(dt);
            if (!TryCatchOnContact())
            {
                if (!TickDistraction(dt)) TickNormalBehaviour(dt);
                TryCatchOnContact(); // Include contact made by this frame's movement.
            }
        }
        var room = House.RoomAt(transform.position);
        if (room != null && room != CurrentRoom)
        {
            if (CurrentRoom != null && room.Floor != CurrentRoom.Floor)
            {
                FloorChanges++;
                floorSince = simTime;
            }
            CurrentRoom = room;
            RoomVisits[room.RoomId] = RoomVisits.TryGetValue(room.RoomId, out int v) ? v + 1 : 1;
        }
    }

    private void TickNormalBehaviour(float dt)
    {
        ReactToSquirrel(dt);
        UpdateHearing();
        if (startingBed != null && Target == startingBed && AlertLevel >= NpcAlertLevel.Awake &&
            (Machine.Current is MoveState || Machine.Current is ArriveState))
        {
            startingBed.Occupied = false;
            Target = null;
            Machine.ChangeState<ThinkState>();
        }
        if (!PauseForAttention(dt)) Machine.Tick(dt);
    }

    // ---------------------------------------------------------------- helpers
    private float Rand() => (float)rng.NextDouble();

    private void SetAnimation(string key, NpcPosture posture)
    {
        Posture = posture;
        if (key == AnimationKey) return;
        AnimationKey = key;
        OnAnimationKeyChanged?.Invoke(key);
    }

    private void Note(string message)
    {
        string line = $"[{simTime,7:F1}s] {message}";
        Log.Add(line);
        if (Log.Count > 400) Log.RemoveAt(0);
        if (logDecisions) Debug.Log("[NpcBrain] " + line, this);
    }

    public void SnapToNavMesh()
    {
        if (NavMesh.SamplePosition(transform.position, out var hit, 0.6f, NavMesh.AllAreas) &&
            Mathf.Abs(hit.position.y - transform.position.y) < 0.4f)
            transform.position = hit.position;
    }

    private bool FacePoint(Vector3 point, float dt) => FaceDirection(point - transform.position, dt, 4f);

    private bool FaceDirection(Vector3 direction, float dt, float tolerance)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return true;
        var target = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * dt);
        return Quaternion.Angle(transform.rotation, target) <= tolerance;
    }

    // Moves towards point on the NavMesh; returns true when reached.
    // Close to the current corner and the next one is in a straight, walkable line (no door in between): move on.
    // Corners are reached within 1 cm, and a corner just off the walkable surface (the top of the stairs) or one
    // re-added behind him by a repath made him circle it ("spinning at the top of the stairs").
    private bool SkipPassedCorner()
    {
        if (cornerIndex + 1 >= corners.Count) return false;
        var pos = transform.position;
        var corner = corners[cornerIndex];
        var next = corners[cornerIndex + 1];
        var flat = corner - pos; flat.y = 0f;
        if (flat.magnitude > cornerSkipDistance || Mathf.Abs(corner.y - pos.y) > 0.3f) return false;
        if (House.DoorNear(corner, next) != null || House.DoorNear(pos, next) != null ||
            House.DoorOnSegment(pos, next) != null) return false;
        if (NavMesh.Raycast(pos, next, out _, NavMesh.AllAreas)) return false; // not a straight walk
        if (!ClearBodySegment(pos, next)) return false;
        cornerIndex++;
        return true;
    }

    private bool StepTowards(Vector3 point, float dt, float arriveDistance = 0.08f, float speed = -1f)
    {
        var pos = transform.position;
        if (!(Machine.Current is DoorState))
        {
            var passage = House.DoorOnSegment(pos, point);
            if (passage != null)
            {
                bool positive = passage.IsPositiveSide(pos);
                pendingDoor = passage;
                pendingDoorStart = passage.EndPoint(positive);
                pendingDoorEnd = passage.EndPoint(!positive);
                if (Machine.Current is ChaseState) doorResume = 1;
                else if (Machine.Current is SearchState) doorResume = 2;
                else if (Machine.Current is InvestigateState) doorResume = 3;
                Machine.ChangeState<DoorState>();
                return false;
            }
        }
        var flat = point - pos; flat.y = 0f;
        float dist = flat.magnitude;
        if (dist <= arriveDistance && Mathf.Abs(point.y - pos.y) < 0.3f) return true;
        if (dist < 0.00001f) return false;
        var dir = flat / dist;
        float step = Mathf.Min(dist, (speed > 0f ? speed : walkSpeed) * dt, 0.12f);
        // Turn while walking; slow down for sharp turns so corners look natural.
        var targetRot = Quaternion.LookRotation(dir, Vector3.up);
        float angle = Quaternion.Angle(transform.rotation, targetRot);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);
        float slow = Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(30f, 120f, angle));
        var next = pos + dir * step * slow;
        bool crossing = Machine.Current is DoorState && pendingDoor != null && pendingDoor.IsOpen;
        if (!crossing)
        {
            // Project each short step onto the path surface. Raycasting from an exact
            // polygon corner can report that same corner as blocked indefinitely.
            // The capsule sweep below remains authoritative for walls and furniture.
            // On a slope (stairs) a long step (low frame rate) lands more than the sample radius above the mesh:
            // halve the step until it projects instead of refusing to move at all.
            var stepVector = next - pos;
            NavMeshHit hit = default;
            bool projected = false;
            for (int attempt = 0; attempt < 4 && !projected; attempt++, stepVector *= 0.5f)
                projected = NavMesh.SamplePosition(pos + stepVector, out hit, 0.08f, NavMesh.AllAreas) &&
                            Mathf.Abs(hit.position.y - pos.y) <= 0.25f;
            if (!projected) return false;
            next = hit.position;
        }
        else
            next.y = Mathf.Lerp(pos.y, point.y, Mathf.Clamp01(step / dist));
        Vector3 delta = next - pos;
        float length = delta.magnitude;
        if (length < 0.0001f) return false;
        float allowed = SweepAllowed(pos, delta, length, out var blockNormal);
        if (allowed < length * 0.5f && blockNormal != Vector3.zero)
        {
            // Path corners can hug furniture / an open leaf a few cm closer than this capsule: slide along the
            // obstacle instead of stopping dead in front of it.
            var slide = Vector3.ProjectOnPlane(delta, blockNormal);
            slide.y = 0f;
            float slideLength = slide.magnitude;
            if (slideLength > 0.002f)
            {
                float slideAllowed = SweepAllowed(pos, slide, slideLength, out _);
                var slid = pos + slide * (slideAllowed / slideLength);
                if (NavMesh.SamplePosition(slid, out var slideHit, 0.12f, NavMesh.AllAreas) &&
                    Mathf.Abs(slideHit.position.y - pos.y) < 0.25f &&
                    (slideHit.position - slid).sqrMagnitude <= 0.035f * 0.035f &&
                    ClearBodySegment(pos, slideHit.position))
                {
                    transform.position = slideHit.position;
                    Speed = Vector3.Distance(pos, slideHit.position) / dt;
                    return false;
                }
            }
        }
        next = pos + delta * (allowed / length);
        transform.position = next;
        Speed = Vector3.Distance(pos, next) / dt;
        return false;
    }

    // Distance the body capsule can move along delta before hitting something that blocks him.
    private float SweepAllowed(Vector3 pos, Vector3 delta, float length, out Vector3 blockNormal)
    {
        blockNormal = Vector3.zero;
        float radius = Mathf.Max(0.1f, House.AgentRadius - 0.025f);
        var bottom = pos + Vector3.up * (radius + 0.36f);
        var top = pos + Vector3.up * (House.AgentHeight - radius);
        int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, delta / length, movementHits,
            length + 0.01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float allowed = count == movementHits.Length ? 0f : length;
        for (int i = 0; i < count; i++)
        {
            var obstacle = movementHits[i];
            if (!House.BlocksMovement(obstacle.collider) || obstacle.normal.y > 0.65f) continue;
            // Already overlapping (e.g. a door leaf swung onto him): a zero-distance hit would pin him forever,
            // so let him walk out of it.
            if (obstacle.distance <= 0.0001f) continue;
            float d = Mathf.Max(0f, obstacle.distance - 0.01f);
            if (d < allowed)
            {
                allowed = d;
                blockNormal = new Vector3(obstacle.normal.x, 0f, obstacle.normal.z).normalized;
            }
        }
        return allowed;
    }

    private readonly Collider[] overlapHits = new Collider[32];

    private bool ClearBodySegment(Vector3 from, Vector3 to)
    {
        var delta = to - from;
        float distance = delta.magnitude;
        return distance < 0.001f || SweepAllowed(from, delta, distance, out _) >= distance - 0.002f;
    }

    private bool BodyOverlapsObstacle(Vector3 feet)
    {
        float radius = Mathf.Max(0.1f, House.AgentRadius - 0.025f);
        int count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (radius + 0.36f),
            feet + Vector3.up * (House.AgentHeight - radius), radius, overlapHits,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (House.BlocksMovement(overlapHits[i])) return true;
        return false;
    }

    // Spots sit right against furniture, often just outside the walkable mesh. Without this the nearest mesh
    // point can be the floor *below* (2F dining table -> 1F), making the spot look unreachable. Walk to the
    // nearest point on the spot's own floor instead; ArriveState covers the last step.
    private Vector3 SpotGoal(Vector3 spot)
    {
        if (NavMesh.SamplePosition(spot, out var hit, 1.6f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - spot.y) < 0.5f)
            return hit.position;
        return spot;
    }

    private float PathLength(Vector3 from, Vector3 to, out int doorCount)
    {
        to = SpotGoal(to);
        // Measure the same route BuildPath walks: across floors that is via the stairs, in three legs.
        if (House.TryGetStairRoute(from, to, out var entry, out var exit))
        {
            doorCount = 0;
            float up = LegLength(from, entry, out int doorsBefore);
            if (up < 0f) return -1f;
            float stairs = LegLength(entry, exit, out _);
            if (stairs < 0f) return -1f;
            float after = LegLength(exit, to, out int doorsAfter);
            if (after < 0f) return -1f;
            doorCount = doorsBefore + doorsAfter;
            return up + stairs + after;
        }
        return LegLength(from, to, out doorCount);
    }

    private float LegLength(Vector3 from, Vector3 to, out int doorCount)
    {
        doorCount = 0;
        if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, scratchPath) || scratchPath.status != NavMeshPathStatus.PathComplete)
            return -1f;
        float len = 0f;
        var c = scratchPath.corners;
        for (int i = 1; i < c.Length; i++)
        {
            len += Vector3.Distance(c[i - 1], c[i]);
            if (House.DoorNear(c[i - 1], c[i]) != null) doorCount++;
        }
        return len;
    }

    private Vector3 pathGoal;
    private int pathRevision;
    private bool PathStale => pathRevision != House.Revision;

    private bool BuildPath(Vector3 to)
    {
        corners.Clear();
        cornerIndex = 0;
        pathGoal = to;
        pathRevision = House.Revision;
        var from = transform.position;
        to = SpotGoal(to);
        if (House.TryGetStairRoute(from, to, out var entry, out var exit))
        {
            if (!AppendPath(from, entry) || !AppendPath(entry, exit) || !AppendPath(exit, to))
            {
                corners.Clear();
                return false;
            }
        }
        else if (!AppendPath(from, to)) return false;
        cornerIndex = corners.Count > 0 && (corners[0] - transform.position).sqrMagnitude > 0.000001f ? 0 : 1;
        return true;
    }

    private bool AppendPath(Vector3 from, Vector3 to)
    {
        if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, scratchPath) ||
            scratchPath.status != NavMeshPathStatus.PathComplete) return false;
        foreach (var corner in scratchPath.corners)
            if (corners.Count == 0 || (corners[corners.Count - 1] - corner).sqrMagnitude > 0.000001f)
                corners.Add(corner);
        return true;
    }

    private void Remember(RoomZone room)
    {
        if (room == null) return;
        lastActivityRoom = room;
        recentRooms.Enqueue(room);
        while (recentRooms.Count > 3) recentRooms.Dequeue();
    }

    // ---------------------------------------------------------------- decision
    private ActivitySpot Choose(bool sameRoomOnly, ActivitySpot exclude)
    {
        var candidates = new List<(ActivitySpot spot, float score)>();
        var here = transform.position;
        int myFloor = CurrentRoom != null ? CurrentRoom.Floor : 1;
        foreach (var spot in House.Spots)
        {
            if (spot == null || spot == exclude || spot.Occupied || spot.Room == null ||
                spot.FollowUpOnly || spot.ActivityId == "Sleep")
                continue;
            if (sameRoomOnly && spot.Room != CurrentRoom) continue;
            if (spot.IsCoolingDown(simTime)) continue;
            float routineWeight = RoutineWeight?.Invoke(spot) ?? 1f;
            if (routineWeight <= 0f) continue;
            float len = PathLength(here, spot.transform.position, out int doors);
            if (len < 0f) continue;
            if (spot.Room.Floor != myFloor) len += floorChangeCost;
            len += doors * 1.5f;
            float value = spot.NeedValue(needs) + 0.04f;
            value *= spot.Room.Preference;
            if (spot.Room.Floor != myFloor)
                value *= otherFloorBase + floorBoredomPerMinute * (simTime - floorSince) / 60f;
            // Only the room he just did something in counts (not one he is merely passing, e.g. the stair landing).
            if (!sameRoomOnly && spot.Room == lastActivityRoom) value *= 1f - currentRoomPenalty;
            else if (!sameRoomOnly && recentRooms.Contains(spot.Room)) value *= 1f - recentRoomPenalty;
            float score = value / (1f + len * distanceCost) * routineWeight;
            score *= 1f + (Rand() * 2f - 1f) * randomness;
            candidates.Add((spot, score));
        }
        if (candidates.Count == 0) return null;
        candidates.Sort((a, b) => b.score.CompareTo(a.score));
        int top = Mathf.Min(3, candidates.Count);
        float sum = 0f;
        for (int i = 0; i < top; i++) sum += Mathf.Max(0.0001f, candidates[i].score);
        float pick = Rand() * sum;
        for (int i = 0; i < top; i++)
        {
            pick -= Mathf.Max(0.0001f, candidates[i].score);
            if (pick <= 0f) return candidates[i].spot;
        }
        return candidates[0].spot;
    }

    // ================================================================ states
    private abstract class NpcState : State<NpcBrain>
    {
        protected NpcState(NpcBrain owner) : base(owner) { }
    }

    private sealed class ThinkState : NpcState
    {
        private float wait;
        private bool ChainNext;
        private ActivitySpot Previous;
        public ThinkState(NpcBrain o) : base(o) { }
        public override string Name => "Think";

        public override void Enter(State<NpcBrain> previous)
        {
            wait = 0.2f + Owner.Rand() * 0.4f; // a short pause between things
            ChainNext = Owner.pendingChain;
            Previous = Owner.pendingPrevious;
            Owner.pendingChain = false;
            Owner.pendingPrevious = null;
            Owner.SetAnimation("Idle", NpcPosture.Stand);
        }

        public override void Tick(float dt)
        {
            var followUp = Owner.pendingFollowUp;
            Owner.pendingFollowUp = null;
            if (followUp != null && !Owner.WantsToSleep && Owner.TryResumeActivity(followUp, asFollowUp: true))
                return;

            wait -= dt;
            if (wait > 0f) return;
            if (Owner.WantsToSleep)
            {
                if (!Owner.TryResumeActivity(Owner.startingBed)) wait = 1f;
                return;
            }
            var spot = Owner.Choose(ChainNext, Previous);
            if (spot == null && ChainNext) spot = Owner.Choose(false, Previous);
            ChainNext = false;
            if (spot == null) { wait = 2f; return; }
            if (!Owner.BuildPath(spot.transform.position))
            {
                spot.MarkUsed(Owner.simTime); // unreachable for now
                wait = 0.5f;
                return;
            }
            Owner.Target = spot;
            spot.Occupied = true;
            Owner.Note($"goes to {spot.Room.RoomId}/{spot.ActivityId} (needs: {Owner.needs.Describe()})");
            Machine.ChangeState<MoveState>();
        }
    }

    private sealed class MoveState : NpcState
    {
        private float stuckTimer, lastDistance;
        private int repaths;
        public MoveState(NpcBrain o) : base(o) { }
        public override string Name => "Move";

        public override void Enter(State<NpcBrain> previous)
        {
            stuckTimer = 0f; lastDistance = float.MaxValue;
            if (!(previous is DoorState)) repaths = 0;
            Owner.SetAnimation("Walk", NpcPosture.Stand);
        }

        public override void Tick(float dt)
        {
            var o = Owner;
            if (o.PathStale && (o.Target == null || !o.BuildPath(o.Target.transform.position)))
            {
                o.AbortMovement();
                return;
            }
            if (o.cornerIndex >= o.corners.Count) { Machine.ChangeState<ArriveState>(); return; }
            // Door ahead? (current corner = link start, next corner = link end)
            if (o.cornerIndex < o.corners.Count)
            {
                var from = o.cornerIndex > 0 ? o.corners[o.cornerIndex - 1] : o.transform.position;
                var door = o.House.DoorNear(from, o.corners[o.cornerIndex]);
                if (door != null)
                {
                    o.pendingDoor = door;
                    o.pendingDoorStart = from;
                    o.pendingDoorEnd = o.corners[o.cornerIndex];
                    Machine.ChangeState<DoorState>();
                    return;
                }
            }

            if (o.SkipPassedCorner())
            {
                lastDistance = float.MaxValue; stuckTimer = 0f;
                return;
            }
            var target = o.corners[o.cornerIndex];
            if (o.StepTowards(target, dt, 0.01f))
            {
                o.cornerIndex++;
                lastDistance = float.MaxValue; stuckTimer = 0f;
                return;
            }

            float d = Vector3.Distance(o.transform.position, target);
            if (d < lastDistance - 0.02f) { lastDistance = d; stuckTimer = 0f; }
            else if ((stuckTimer += dt) > 3f)
            {
                o.StuckCount++;
                o.Note("stuck, repath");
                o.ReportStuck(target);
                stuckTimer = 0f; lastDistance = float.MaxValue;
                if (++repaths > 2 || !o.BuildPath(o.Target.transform.position))
                {
                    o.SnapToNavMesh(); // pushed off the mesh (door leaf, furniture): start clean
                    o.Target.Occupied = false;
                    o.Target.MarkUsed(o.simTime);
                    o.Target = null;
                    Machine.ChangeState<ThinkState>();
                }
            }
        }
    }

    // Set by MoveState right before switching to DoorState.
    private DoorPassage pendingDoor;
    private Vector3 pendingDoorStart, pendingDoorEnd;

    private sealed class DoorState : NpcState
    {
        private enum Phase { Approach, Face, Open, WaitOpen, Cross, TurnBack, Close, StepBack, WaitClose, Done }
        private Phase phase;
        private float timer;
        private DoorPassage door;
        private Vector3 start, end;
        private RoomZone fromRoom, toRoom;
        private bool wasOpen;
        private Vector3[] crossingCorners;
        private int crossingIndex;
        private bool steppedBack;
        private Vector3 stepBackTarget;

        public DoorState(NpcBrain o) : base(o) { }
        public override string Name => "Door";

        public override void Enter(State<NpcBrain> previous)
        {
            door = Owner.pendingDoor; start = Owner.pendingDoorStart; end = Owner.pendingDoorEnd;
            bool startPositive = door.IsPositiveSide(start);
            fromRoom = startPositive ? door.PositiveRoom : door.NegativeRoom;
            toRoom = startPositive ? door.NegativeRoom : door.PositiveRoom;
            phase = Phase.Approach; timer = 0f;
            crossingCorners = null; crossingIndex = 0;
            steppedBack = false;
        }

        // The leaf's swing arc covers the link end; back off along the door normal so it can close past him.
        private bool TryPlanStepBack()
        {
            var o = Owner;
            var away = door.Normal * (door.IsPositiveSide(o.transform.position) ? 1f : -1f);
            var lateral = Vector3.Cross(Vector3.up, away);
            foreach (float extra in new[] { 0.6f, 0.45f, 0.8f })
            foreach (float side in new[] { 0f, 0.3f, -0.3f })
            {
                var p = o.transform.position + away * extra + lateral * side;
                if (!NavMesh.SamplePosition(p, out var hit, 0.25f, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y - o.transform.position.y) > 0.2f) continue;
                if (o.BodyOverlapsObstacle(hit.position)) continue; // not into the open leaf or furniture
                stepBackTarget = hit.position;
                return true;
            }
            return false;
        }

        public override void Tick(float dt)
        {
            var o = Owner;
            if ((phase is Phase.TurnBack or Phase.Close or Phase.StepBack) && ShouldSkipRoutineClose())
            {
                phase = Phase.Done;
                o.DoorsLeftOpen++;
            }

            switch (phase)
            {
                case Phase.Approach:
                    o.SetAnimation("Walk", NpcPosture.Stand);
                    if (o.StepTowards(start, dt, 0.01f)) { phase = Phase.Face; timer = 0f; }
                    else if ((timer += dt) > 4f) { o.AbortMovement(); return; }
                    break;
                case Phase.Face:
                    o.SetAnimation("Idle", NpcPosture.Stand);
                    if (o.FacePoint(door.Center, dt))
                    {
                        wasOpen = door.IsOpen && !door.IsMoving;
                        phase = wasOpen ? Phase.Cross : Phase.Open;
                        timer = 0f;
                    }
                    break;
                case Phase.Open:
                    if (door.IsClosing) break; // wait for someone else's close to finish
                    o.SetAnimation("OpenDoor", NpcPosture.Stand);
                    timer += dt;
                    if (timer >= 0.35f) // hand reaches the handle
                    {
                        if (door.RequestOpen(o.transform.position)) { o.DoorsOpened++; o.Note($"opens door {Describe()}"); }
                        phase = Phase.WaitOpen; timer = 0f;
                    }
                    break;
                case Phase.WaitOpen:
                    timer += dt;
                    if (door.IsOpen && !door.IsMoving) { phase = Phase.Cross; timer = 0f; }
                    else if (timer > 3f) { o.AbortMovement(); return; }
                    break;
                case Phase.Cross:
                    o.SetAnimation("Walk", NpcPosture.Stand);
                    if (crossingCorners == null)
                    {
                        o.House.Refresh();
                        end = door.EndPoint(!door.IsPositiveSide(start));
                        var path = new NavMeshPath();
                        if (!NavMesh.CalculatePath(o.transform.position, end, NavMesh.AllAreas, path) ||
                            path.status != NavMeshPathStatus.PathComplete)
                        {
                            o.AbortMovement(); return;
                        }
                        crossingCorners = path.corners;
                        crossingIndex = crossingCorners.Length > 1 ? 1 : 0;
                    }
                    if (crossingIndex < crossingCorners.Length &&
                        o.StepTowards(crossingCorners[crossingIndex], dt, 0.01f)) crossingIndex++;
                    if (crossingIndex >= crossingCorners.Length)
                    {
                        phase = DecideClose() ? Phase.TurnBack : Phase.Done;
                        if (phase == Phase.Done) o.DoorsLeftOpen++;
                    }
                    else if ((timer += dt) > 6f) { o.AbortMovement(); return; }
                    break;
                case Phase.TurnBack:
                    o.SetAnimation("Idle", NpcPosture.Stand);
                    if (o.FacePoint(door.Center, dt)) { phase = Phase.Close; timer = 0f; }
                    break;
                case Phase.Close:
                    o.SetAnimation("CloseDoor", NpcPosture.Stand);
                    timer += dt;
                    if (timer >= 0.3f)
                    {
                        if (door.BeginClose(o.transform)) { o.DoorsClosed++; o.Note($"closes door {Describe()}"); phase = Phase.WaitClose; }
                        else if (!steppedBack && door.IsOpen && TryPlanStepBack()) { steppedBack = true; phase = Phase.StepBack; }
                        else { o.DoorCloseSkipped++; o.Note($"leaves door open (blocked) {Describe()}"); phase = Phase.Done; }
                        timer = 0f;
                    }
                    break;
                case Phase.StepBack:
                    o.SetAnimation("Walk", NpcPosture.Stand);
                    timer += dt;
                    // Back up while still facing the door, then turn and try once more.
                    var back = stepBackTarget - o.transform.position; back.y = 0f;
                    if (back.magnitude > 0.04f && timer < 1.5f)
                    {
                        o.transform.position = Vector3.MoveTowards(o.transform.position, stepBackTarget, o.walkSpeed * 0.6f * dt);
                        o.Speed = o.walkSpeed * 0.6f;
                        break;
                    }
                    phase = Phase.TurnBack; timer = 0f;
                    break;
                case Phase.WaitClose:
                    timer += dt;
                    if (!door.IsClosing || timer > 2f) { o.House.Refresh(); phase = Phase.Done; }
                    break;
                case Phase.Done:
                    // Opening/closing changed the corridor; discard the old corners.
                    if (o.doorResume == 0 && (o.Target == null || !o.BuildPath(o.Target.transform.position)))
                    {
                        o.AbortMovement();
                        return;
                    }
                    if (o.doorResume == 1) Machine.ChangeState<ChaseState>();
                    else if (o.doorResume == 2) Machine.ChangeState<SearchState>();
                    else if (o.doorResume == 3) Machine.ChangeState<InvestigateState>();
                    else Machine.ChangeState<MoveState>();
                    break;
            }
        }

        private bool DecideClose()
        {
            if (Owner.doorResume != 0 || ShouldSkipRoutineClose()) return false;
            DoorPolicy policy;
            float chance;
            if (door.HasPolicyOverride) { policy = door.PolicyOverride; chance = 0.5f; }
            else if (Owner.RoutineDoorPolicy?.Invoke(fromRoom, toRoom, Owner.Target) is DoorPolicy routinePolicy)
            {
                policy = routinePolicy;
                chance = 0.5f;
            }
            else if (toRoom != null && !toRoom.IsHall) { policy = toRoom.EnterPolicy; chance = toRoom.CloseChance; }
            else if (fromRoom != null) { policy = fromRoom.ExitPolicy; chance = fromRoom.CloseChance; }
            else { policy = DoorPolicy.LeaveOpen; chance = 0f; }
            bool close = policy == DoorPolicy.Close || (policy == DoorPolicy.Chance && Owner.Rand() < Mathf.Clamp01(chance * Owner.tidiness));
            Owner.Note($"door policy {policy} ({(toRoom != null && !toRoom.IsHall ? "enter " + toRoom.RoomId : "exit " + (fromRoom != null ? fromRoom.RoomId : "?"))}) -> {(close ? "close" : "leave open")}");
            return close;
        }

        private bool ShouldSkipRoutineClose() => Owner.RoutineDoorPolicy != null &&
            (Owner.doorResume != 0 || Owner.ThreatLevel != ThreatLevel.None);

        private string Describe() => $"{(fromRoom != null ? fromRoom.RoomId : "?")} -> {(toRoom != null ? toRoom.RoomId : "?")}";
    }

    private sealed class ArriveState : NpcState
    {
        private float timer;
        public ArriveState(NpcBrain o) : base(o) { }
        public override string Name => "Arrive";
        public override void Enter(State<NpcBrain> previous) { timer = 0f; Owner.SetAnimation("Idle", NpcPosture.Stand); }

        public override void Tick(float dt)
        {
            var o = Owner;
            timer += dt;
            bool goingToSleep = o.WantsToSleep && o.Target == o.startingBed;
            var destination = goingToSleep ? o.SpotGoal(o.Target.transform.position) : o.Target.transform.position;
            if (!o.StepTowards(destination, dt, 0.08f))
            {
                if (timer > 4f) o.AbortMovement();
                return;
            }
            if (!o.FaceDirection(o.Target.FacingDirection, dt, 0f)) return;
            if (goingToSleep) Machine.ChangeState<SleepState>();
            else Machine.ChangeState<PerformState>();
        }
    }

    private sealed class PerformState : NpcState
    {
        private float remaining;
        private Vector3 arrivalPosition;
        private bool hasPosePlacement;
        private ActivitySpot performedSpot;
        private bool completed;
        public PerformState(NpcBrain o) : base(o) { }
        public override string Name => "Perform";
        internal float SecondsRemaining => remaining;

        public override void Enter(State<NpcBrain> previous)
        {
            var o = Owner; var spot = o.Target;
            performedSpot = spot;
            completed = false;
            arrivalPosition = o.transform.position;
            hasPosePlacement = spot.HasAnimationSpot;
            if (hasPosePlacement)
                o.transform.position = spot.AnimationPosition;
            var r = spot.DurationRange;
            remaining = Mathf.Clamp(Mathf.Lerp(r.x, r.y, o.Rand()) * o.activityTimeScale,
                Mathf.Min(o.minActivityTime, r.x), o.maxActivityTime);
            o.SetAnimation(spot.AnimationKey, spot.Posture);
            o.ActivityCounts[spot.ActivityId] = o.ActivityCounts.TryGetValue(spot.ActivityId, out int c) ? c + 1 : 1;
            o.Note($"starts {spot.Room.RoomId}/{spot.ActivityId} for {remaining:F0}s");
        }

        public override void Exit(State<NpcBrain> next)
        {
            Owner.EndActivityPresentation(performedSpot, completed);
            performedSpot = null;
            // Return to walkable ground even when sight or noise interrupts the pose.
            if (hasPosePlacement)
                Owner.transform.position = arrivalPosition;
            hasPosePlacement = false;
        }

        public override void Tick(float dt)
        {
            var o = Owner; var spot = o.Target;
            foreach (var e in spot.Effects) o.needs.Restore(e.need, e.perSecond * dt);
            remaining -= dt;
            if (remaining > 0f) return;
            completed = true;
            spot.Occupied = false;
            spot.MarkUsed(o.simTime);
            o.Remember(spot.Room);
            bool chain = o.Rand() < spot.ChainChance * o.chainScale;
            o.Target = null;
            o.pendingFollowUp = spot.FollowUpActivity;
            o.pendingChain = chain;
            o.pendingPrevious = spot;
            Machine.ChangeState<ThinkState>();
        }
    }

    private bool pendingChain;
    private ActivitySpot pendingPrevious;
    private ActivitySpot pendingFollowUp;

    // ---------------------------------------------------------------- debug
    private float displayedNoise;
    private float noiseVisibleUntil = float.NegativeInfinity;
    private GUIStyle noisePanelLabel;
    private GUIStyle noisePanelValue;
    private GUIStyle noisePanelTitle;

    private float NoiseAt(float time) => time < noiseVisibleUntil ? displayedNoise : 0f;

    private void OnGUI()
    {
        if (showNoiseDebugPanel && !RaidMediaDebug.CoversRightHud) DrawNoiseDebugPanel();
        if (!showDebugHud) return;
        GUI.Box(new Rect(10, 140, 520, 100),
            $"TEMP NPC  state {StateName}  room {(CurrentRoom != null ? CurrentRoom.RoomId : "-")}\n" +
            $"target {(Target != null ? Target.Room.RoomId + "/" + Target.ActivityId : "-")}  anim {AnimationKey}\n" +
            $"alert {AlertLevel}  pickup noise {AccumulatedPickupNoise:F1}  hearing {CurrentHearingRange:F0} m\n" +
            $"{needs.Describe()}\n" +
            $"doors opened {DoorsOpened} closed {DoorsClosed} left open {DoorsLeftOpen}  heard {heard:F1}/{hearingThreshold:F1}");
    }

    private void DrawNoiseDebugPanel()
    {
        const float margin = 12f;
        const float rowHeight = 22f;
        var safeArea = Screen.safeArea;
        float width = Mathf.Min(268f, safeArea.width - 2f * margin);
        if (width <= 2f * margin) return;

        noisePanelLabel ??= new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleLeft };
        noisePanelValue ??= new GUIStyle(noisePanelLabel) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
        noisePanelTitle ??= new GUIStyle(noisePanelLabel) { fontStyle = FontStyle.Bold, fontSize = 15 };
        float innerWidth = width - 2f * margin;
        float top = Screen.height - safeArea.yMax + (safeArea.width < 660f ? 48f : margin);
        var panel = new Rect(safeArea.xMax - width - margin, top, width, 178f);
        GUI.Box(panel, GUIContent.none);
        GUI.BeginGroup(panel);
        GUI.Label(new Rect(margin, 7f, innerWidth, 24f), "소음 디버그", noisePanelTitle);
        float now = Time.unscaledTime;
        DrawNoiseRow("발생 소음", NoiseAt(now).ToString("0.###"), new Rect(margin, 32f, innerWidth, rowHeight));
        DrawNoiseRow("NPC가 들은 소음", (now < noiseVisibleUntil ? LastPerceived : 0f).ToString("0.###"),
            new Rect(margin, 54f, innerWidth, rowHeight));
        DrawNoiseRow("누적 줍기 소음", $"{AccumulatedPickupNoise:0.##} / {SearchThreshold:0.##}",
            new Rect(margin, 76f, innerWidth, rowHeight));

        var bar = new Rect(margin, 102f, innerWidth, 6f);
        var originalColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.18f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = new Color(0.47f, 0.80f, 0.94f);
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(AccumulatedPickupNoise / SearchThreshold),
            bar.height), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.75f, 0.36f);
        float marker = bar.x + (bar.width - 2f) * AwakeThreshold / SearchThreshold;
        GUI.DrawTexture(new Rect(marker, bar.y - 1f, 2f, bar.height + 2f), Texture2D.whiteTexture);
        GUI.color = originalColor;

        DrawNoiseRow("NPC 상태", $"{NoisePanelState} · {NoisePanelAlert}", new Rect(margin, 115f, innerWidth, rowHeight));
        DrawNoiseRow("시야 의심도", $"{Suspicion:P0}", new Rect(margin, 140f, innerWidth, rowHeight));
        GUI.EndGroup();
    }

    private void DrawNoiseRow(string label, string value, Rect row)
    {
        GUI.Label(row, label, noisePanelLabel);
        GUI.Label(row, value, noisePanelValue);
    }

    private string NoisePanelState => Machine?.Current switch
    {
        SleepState => "수면",
        _ when IsWatching => "의심",
        _ when IsPausingForAttention => "소리 확인",
        ThinkState => "대기",
        MoveState or ArriveState when WantsToSleep && Target == startingBed => "침대 복귀",
        MoveState => "이동",
        DoorState => "문 통과",
        ArriveState => "도착",
        PerformState => "일상 행동",
        InvestigateState => "소음 조사",
        ChaseState => "추격",
        SearchState => "수색",
        HoldState => "붙잡음",
        RecoverState => "회복",
        _ => "준비"
    };

    private string NoisePanelAlert => AlertLevel switch
    {
        NpcAlertLevel.Awake => "기상",
        NpcAlertLevel.Searching => "경계 수색",
        NpcAlertLevel.Stirring => "뒤척임",
        _ => "기상 전"
    };

    // Dev diagnostics: where he got stuck, where he was heading and what was in the way (last 32).
    public readonly List<string> StuckReports = new List<string>();

    private void ReportStuck(Vector3 corner)
    {
        if (StuckReports.Count >= 32) StuckReports.RemoveAt(0);
        var p = transform.position;
        var dir = Vector3.ProjectOnPlane(corner - p, Vector3.up);
        string blocker = "-";
        if (dir.sqrMagnitude > 0.0001f &&
            Physics.SphereCast(p + Vector3.up * 0.6f, 0.22f, dir.normalized, out var hit, 0.6f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(transform))
            blocker = (hit.collider.transform.parent != null ? hit.collider.transform.parent.name + "/" : "") + hit.collider.name;
        bool onMesh = NavMesh.SamplePosition(p, out var nh, 0.15f, NavMesh.AllAreas);
        StuckReports.Add($"{simTime:F0}s pos {p:F2} -> {corner:F2} room {(CurrentRoom != null ? CurrentRoom.RoomId : "-")} " +
                         $"target {(Target != null ? Target.Room.RoomId + "/" + Target.ActivityId : "-")} blocker {blocker} onMesh {onMesh}");
    }

    private void AbortMovement()
    {
        if (Target != null)
        {
            Target.Occupied = false;
            Target.MarkUsed(simTime);
            Target = null;
        }
        pendingDoor = null;
        if (doorResume == 1) Machine.ChangeState<ChaseState>();
        else if (doorResume == 2) Machine.ChangeState<SearchState>();
        else if (doorResume == 3) Machine.ChangeState<InvestigateState>();
        else Machine.ChangeState<ThinkState>();
    }

    private void OnDisable()
    {
        acornStunRemaining = 0f;
        pendingFollowUp = null;
        EndActivityPresentation(Target, false);
        OnDisableHearing();
        if (Target != null) Target.Occupied = false;
        ReleaseCaughtPlayer();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        for (int i = Mathf.Max(1, cornerIndex); i < corners.Count; i++)
            Gizmos.DrawLine(corners[i - 1] + Vector3.up * 0.1f, corners[i] + Vector3.up * 0.1f);
    }
}
