using UnityEngine;
using UnityEngine.AI;

// Hearing attenuates each event by distance and intervening walls/doors before deciding whether to investigate.
public sealed partial class NpcBrain
{
    [Header("Hearing")]
    [SerializeField, Min(0.5f), Tooltip("Noise beyond this distance is not heard at all.")]
    private float hearingRange = 14f;
    [SerializeField, Min(0.5f), Tooltip("Maximum hearing distance after reaching the search phase.")]
    private float searchHearingRange = 22f;
    [SerializeField, Min(0.01f), Tooltip("Heard loudness (after distance and walls) that makes him come and check.")]
    private float hearingThreshold = 1.5f;
    [SerializeField, Min(0.01f), Tooltip("Heard loudness that makes him run there instead of walking.")]
    private float runThreshold = 6f;
    [SerializeField, Range(0f, 1f), Tooltip("Loudness kept through each wall / floor in between.")]
    private float wallDamping = 0.5f;
    [SerializeField, Min(0f), Tooltip("He walks to a point this far off the real noise (he only knows roughly where).")]
    private float hearingError = 0.6f;
    [SerializeField, Min(0.5f)] private float investigateLookTime = 3f;
    [SerializeField, Min(0.1f)] private float investigateSpeed = 1.7f;

    private const float AlarmHearingRange = 24f;
    private const float IndoorAlarmTransmission = 0.5f;
    private const float AlarmGoalRadius = 2.5f;
    private readonly RaycastHit[] hearingHits = new RaycastHit[32];
    private float heard;        // loudness of the noise he is reacting to (0 = none)
    private Vector3 noisePosition;
    private bool hasNoise;     // a noise loud enough to react to is waiting
    private bool newNoise;     // InvestigateState should re-plan toward noisePosition
    private bool runToNoise;
    private bool phaseSearchPending;
    private bool preciseNoise;
    private bool queuedRaidDecoy;
    private bool queuedAlarm;
    private RaidUtilityDecoy ringingTimer;
    private float queuedNoiseAt;
    private float weakNoiseAt = float.NegativeInfinity;
    private float weakNoiseLoudness;
    private Vector3 weakNoisePosition;
    private float listenUntil = float.NegativeInfinity;
    private float soundWarningUntil = float.NegativeInfinity;
    private bool followingDistraction;
    private bool interruptedPursuit;
    private Vector3 distractionGoal;

    public float HeardNoise => heard;
    public bool RunsToNoise => runToNoise;
    public float HearingThreshold => hearingThreshold;
    public float RunThreshold => runThreshold;
    public float CurrentHearingRange => AlertLevel == NpcAlertLevel.Searching
        ? Mathf.Max(hearingRange, searchHearingRange) : hearingRange;
    public bool IsInvestigating => Machine?.Current is InvestigateState;
    public Vector3 NoisePosition => noisePosition;
    public int NoisesInvestigated { get; private set; }

    private void OnEnable() => NoiseBus.OnNoise += Hear;

    private void OnDisableHearing() => NoiseBus.OnNoise -= Hear;

    private void Hear(NoiseEvent e)
    {
        if (IsAcornStunned) return;
        if (Machine?.Current == null || e.Source == gameObject) return;
        bool scoreOnly = e.Kind == NoiseBus.PickupComplete;
        bool bark = e.Kind == NoiseBus.DogBark;
        var decoy = e.Source != null ? e.Source.GetComponent<RaidUtilityDecoy>() : null;
        bool raidDecoy = decoy != null;
        if (raidDecoy && SquirrelTakesPriority(e.Position)) return;
        if (!scoreOnly)
        {
            LastPerceived = 0f;
            if (showNoiseDebugPanel)
            {
                displayedNoise = Mathf.Max(0f, e.Loudness);
                noiseVisibleUntil = Time.unscaledTime + e.Duration;
            }
        }
        bool timer = e.Kind == RaidUtilityDecoy.TimerAlarm && raidDecoy && decoy.IsRingingTimer;
        if (bark || timer || e.Kind == "FireworkBurst")
        {
            HearAlarm(e, bark, raidDecoy, timer ? decoy : null);
            return;
        }
        if (followingDistraction || queuedAlarm)
        {
            RecordPickupNoise(e.PickupAlertPoints);
            return;
        }

        bool startsSearching = RecordPickupNoise(e.PickupAlertPoints);
        if (!scoreOnly && TryWakeForBedroomNoise(e))
        {
            LastPerceived = Mathf.Max(0f, e.Loudness);
            return;
        }
        if (startsSearching)
        {
            // The phase transition sends him to the pickup location once, even through walls.
            QueueNoise(e.Position, 0f, false, precise: true);
            phaseSearchPending = true;
            return;
        }
        if (scoreOnly || phaseSearchPending || e.Loudness <= 0f || IsSleeping) return;

        var ear = transform.position + Vector3.up * 1.6f;
        float distance = Vector3.Distance(ear, e.Position);
        float range = CurrentHearingRange;
        if (distance >= range) return;
        // Louder of: straight through the walls, or around through the doorways (closed doors damp it).
        float directTransmission = Occlusion(ear, e.Position + Vector3.up * 0.15f);
        float straight = Falloff(distance, range) * directTransmission;
        float around = AroundLoudness(e.Position, range);
        float perceived = e.Loudness * Mathf.Max(straight, around);
        // A steady appliance covers movement noise.
        if (ActivityCoversMovementNoise && e.Kind is ("Footstep" or "Climb") &&
            e.Source != null && e.Source.TryGetComponent<PlayerNoiseEmitter>(out _))
            perceived *= 0.5f;
        LastPerceived = perceived;
        if (perceived < hearingThreshold * 0.5f) return;
        if (RememberHiddenNoise(e, directTransmission))
        {
            BeginPursuit();
            return;
        }
        if (perceived < hearingThreshold)
        {
            var oldDirection = Vector3.ProjectOnPlane(weakNoisePosition - transform.position, Vector3.up);
            var newDirection = Vector3.ProjectOnPlane(e.Position - transform.position, Vector3.up);
            bool repeated = simTime - weakNoiseAt <= 1.15f &&
                Mathf.Abs(e.Position.y - weakNoisePosition.y) <= 0.9f &&
                (e.Position - weakNoisePosition).sqrMagnitude <= 9f &&
                (oldDirection.sqrMagnitude < 0.16f || newDirection.sqrMagnitude < 0.16f ||
                 Vector3.Dot(oldDirection.normalized, newDirection.normalized) >= 0.7f);
            if (!repeated)
            {
                weakNoiseAt = simTime;
                weakNoiseLoudness = perceived;
                weakNoisePosition = e.Position;
                if (CanPauseForAttention && !hasNoise && !IsWatching)
                {
                    listenUntil = simTime + 0.65f;
                    soundWarningUntil = listenUntil;
                    PlayThreatCue(noticeCue, 0.4f);
                }
                return;
            }
            perceived += weakNoiseLoudness;
        }
        weakNoiseAt = float.NegativeInfinity;
        listenUntil = float.NegativeInfinity;
        if (e.Kind == "Pickup" && hasNoise && IsInvestigating &&
            (e.Position - noisePosition).sqrMagnitude < 0.04f)
        {
            queuedNoiseAt = simTime;
            heard = Mathf.Max(heard, perceived);
            runToNoise |= perceived >= runThreshold;
            return;
        }
        if (hasNoise && simTime - queuedNoiseAt <= 1.25f && perceived < heard) return;
        QueueNoise(e.Position, perceived, perceived >= runThreshold, raidDecoy: raidDecoy);
    }

    private void HearAlarm(NoiseEvent noise, bool bark, bool raidDecoy, RaidUtilityDecoy timer)
    {
        if (Machine.Current is HoldState or RecoverState || noise.Loudness <= 0f) return;

        var ear = transform.position + Vector3.up * 1.6f;
        float range = Mathf.Max(AlarmHearingRange, CurrentHearingRange);
        float distance = Vector3.Distance(ear, noise.Position);
        if (distance >= range) return;

        float falloff = Falloff(distance, range);
        float straight = falloff * Occlusion(ear, noise.Position + Vector3.up * 0.15f);
        float transmission = Mathf.Max(straight, AroundLoudness(noise.Position, range));
        float loudness = noise.Loudness;
        if (House != null && House.RoomAt(transform.position) != null && House.RoomAt(noise.Position) != null)
        {
            // Loud alarms travel between rooms and floors even when the direct ray crosses several walls.
            transmission = Mathf.Max(transmission, falloff * IndoorAlarmTransmission);
            if (bark) loudness *= 2f;
        }

        float perceived = loudness * transmission;
        LastPerceived = perceived;
        if (perceived < hearingThreshold) return;
        // Finish one ringing device before responding to another one's identical repeating pulse.
        if (timer != null && ringingTimer != null && ringingTimer.IsRingingTimer && timer != ringingTimer) return;
        if (queuedAlarm && ringingTimer == timer && (noise.Position - noisePosition).sqrMagnitude < 0.25f)
        {
            queuedNoiseAt = simTime;
            heard = Mathf.Max(heard, perceived);
            runToNoise |= perceived >= runThreshold;
            return;
        }
        if (queuedAlarm && perceived < heard) return;

        followingDistraction = false;
        phaseSearchPending = false;
        QueueNoise(noise.Position, perceived, perceived >= runThreshold, precise: true,
            raidDecoy: raidDecoy, alarm: true, timer: timer);
        if (!IsSleeping) return;

        if (bark) AccumulatedPickupNoise = Mathf.Max(AccumulatedPickupNoise, AwakeThreshold);
        if (AlertLevel < NpcAlertLevel.Awake) SetAlertLevel(NpcAlertLevel.Awake);
        BeginInvestigate();
    }

    private void QueueNoise(Vector3 position, float perceived, bool run, bool precise = false,
        bool raidDecoy = false, bool alarm = false, RaidUtilityDecoy timer = null)
    {
        heard = perceived;
        runToNoise = run;
        noisePosition = position;
        preciseNoise = precise;
        queuedRaidDecoy = raidDecoy;
        queuedAlarm = alarm;
        ringingTimer = timer;
        hasNoise = true;
        newNoise = true;
        queuedNoiseAt = simTime;
    }

    private void ClearInvestigationNoise()
    {
        heard = 0f;
        hasNoise = false;
        queuedRaidDecoy = false;
        queuedAlarm = false;
        ringingTimer = null;
        runToNoise = false;
        newNoise = false;
        weakNoiseAt = float.NegativeInfinity;
        listenUntil = float.NegativeInfinity;
    }

    private bool CanPauseForAttention => Posture == NpcPosture.Stand &&
        Machine?.Current is ThinkState or MoveState or ArriveState or PerformState;

    internal bool IsPausingForAttention => CanPauseForAttention && (IsWatching || simTime < listenUntil);

    private bool PauseForAttention(float dt)
    {
        if (!IsPausingForAttention) return false;
        if (!IsWatching) FacePoint(weakNoisePosition, dt);
        return true;
    }

    public float LastPerceived { get; private set; }

    private static float Falloff(float distance, float range) => Mathf.Clamp01(1f - distance / range);

    private readonly float[] wallDistances = new float[32];
    private NavMeshPath hearingPath;

    private float Occlusion(Vector3 from, Vector3 to)
    {
        var direction = to - from;
        float length = direction.magnitude;
        if (length < 0.01f) return 1f;
        int count = Physics.RaycastNonAlloc(from, direction / length, hearingHits, length,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        int n = 0;
        for (int i = 0; i < count; i++)
        {
            var c = hearingHits[i].collider;
            if (c.transform.IsChildOf(transform)) continue;
            if (squirrel != null && c.transform.IsChildOf(squirrel.transform)) continue;
            if (House != null && !House.BlocksSound(c)) continue;
            wallDistances[n++] = hearingHits[i].distance;
        }
        // Back-to-back room shells (and a door in its frame) are one wall: merge hits closer than 0.4 m.
        System.Array.Sort(wallDistances, 0, n);
        int walls = 0;
        float lastWall = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            if (wallDistances[i] - lastWall > 0.4f) walls++;
            lastWall = wallDistances[i];
        }
        return Mathf.Pow(wallDamping, Mathf.Min(walls, 4));
    }

    private float AroundLoudness(Vector3 noise, float range)
    {
        if (House == null) return 0f;
        if (!NavMesh.SamplePosition(noise, out var hit, 1.2f, NavMesh.AllAreas)) return 0f;
        if (hearingPath == null) hearingPath = new NavMeshPath();
        if (!NavMesh.CalculatePath(transform.position, hit.position, NavMesh.AllAreas, hearingPath) ||
            hearingPath.status != NavMeshPathStatus.PathComplete) return 0f;
        var c = hearingPath.corners;
        float length = Vector3.Distance(hit.position, noise);
        int closed = 0;
        for (int i = 1; i < c.Length; i++)
        {
            length += Vector3.Distance(c[i - 1], c[i]);
            var door = House.DoorNear(c[i - 1], c[i]);
            if (door != null && !door.IsOpen) closed++;
        }
        if (length >= range) return 0f;
        return Falloff(length, range) * Mathf.Pow(wallDamping, closed);
    }

    private void UpdateHearing()
    {
        if (IsSleeping || !hasNoise) return;
        var current = Machine.Current;
        if (current is ChaseState || current is HoldState || current is RecoverState) return;
        if (current is DoorState && doorResume == 1 && simTime - lastSeenAt < lostSightDelay) return;
        if (queuedRaidDecoy && SquirrelTakesPriority(noisePosition))
        {
            ClearInvestigationNoise();
            if (current is InvestigateState || current is DoorState && doorResume == 3)
                ResumeDailyLife(keepAwareness: true);
            return;
        }
        if (current is InvestigateState) return; // it follows newNoise itself
        if (!phaseSearchPending && simTime - queuedNoiseAt > 2f &&
            !(current is DoorState && doorResume == 3))
        {
            ClearInvestigationNoise();
            return;
        }
        if (current is DoorState)
        {
            doorResume = 3;
            return;
        }
        BeginInvestigate();
    }

    internal bool CanHearDistraction(Vector3 position, float loudness)
    {
        Vector3 ear = transform.position + Vector3.up * 1.6f;
        float distance = Vector3.Distance(ear, position);
        float range = CurrentHearingRange;
        float threshold = IsSleeping ? Mathf.Max(6f, hearingThreshold) : hearingThreshold;
        return distance < range && loudness * Falloff(distance, range) * Occlusion(ear, position) >= threshold;
    }

    private bool TryGetDistraction(out Vector3 position)
    {
        bool hasBurst = RaidUtilityDecoy.TryGetDistraction(this, out position);
        if (!PlacedInteriorItem.TryGetJackDistraction(this, out Vector3 jack)) return hasBurst;
        if (!hasBurst || (jack - transform.position).sqrMagnitude < (position - transform.position).sqrMagnitude)
            position = jack;
        return true;
    }

    private bool TryGetKnownSquirrelPosition(out Vector3 position)
    {
        position = default;
        if (squirrel == null || !squirrel.isActiveAndEnabled || capture == null || !capture.CanBeCaught) return false;
        if (seesSquirrel)
        {
            position = squirrel.transform.position;
            return true;
        }

        // A briefly lost target is compared at the last sighting, not through obstacles.
        if (simTime - lastSeenAt >= lostSightDelay ||
            !(visibility >= .22f || Machine.Current is ChaseState || doorResume == 1 ||
              followingDistraction && interruptedPursuit)) return false;
        position = lastSeenPosition;
        return true;
    }

    private bool SquirrelTakesPriority(Vector3 distraction) => TryGetKnownSquirrelPosition(out Vector3 known) &&
        (known - transform.position).sqrMagnitude <= (distraction - transform.position).sqrMagnitude;

    private bool TickDistraction(float dt)
    {
        if (Machine.Current is HoldState or RecoverState) return false;
        if (ringingTimer != null && !SquirrelTakesPriority(noisePosition))
        {
            if (Machine.Current is DoorState) doorResume = 3;
            else if (!IsInvestigating) BeginInvestigate();
            Machine.Tick(dt);
            return true;
        }
        if (queuedAlarm) return false;
        if (TryGetDistraction(out var position) && !SquirrelTakesPriority(position))
        {
            if (!followingDistraction || distractionGoal != position)
            {
                if (!followingDistraction) interruptedPursuit = Machine.Current is ChaseState || doorResume == 1;
                followingDistraction = true;
                distractionGoal = position;
                if (IsSleeping) SetAlertLevel(NpcAlertLevel.Awake);
                phaseSearchPending = false;
                QueueNoise(position, Mathf.Max(runThreshold, hearingThreshold), true, precise: true);
                BeginInvestigate();
            }
            Machine.Tick(dt);
            return true;
        }
        if (followingDistraction)
        {
            bool resumePursuit = interruptedPursuit && TryGetKnownSquirrelPosition(out _);
            followingDistraction = false;
            if (resumePursuit) BeginPursuit();
            else ResumeDailyLife(keepAwareness: true);
        }
        return false;
    }

    private void BeginInvestigate()
    {
        ReleaseActivity();
        NoisesInvestigated++;
        soundWarningUntil = simTime + 0.55f;
        PlayThreatCue(noticeCue, 0.4f);
        Note(phaseSearchPending ? "searching the pickup location" :
            $"heard a noise ({heard:F1}), {(runToNoise ? "running" : "going")} to check");
        doorResume = 3;
        Machine.ChangeState<InvestigateState>();
    }

    private Vector3 GuessNoiseSpot()
    {
        var offset = Random.insideUnitCircle * hearingError;
        Vector3 estimated = noisePosition + new Vector3(offset.x, 0f, offset.y);
        var room = House.RoomAt(noisePosition + Vector3.up * 0.1f);
        return room == null || room.Contains(estimated + Vector3.up * 0.1f) ? estimated : noisePosition;
    }

    private bool BuildAlarmPath(Vector3 position)
    {
        var room = House.RoomAt(position);
        if (TryAlarmGoal(position, AlarmGoalRadius, position, room)) return true;

        // A clock on furniture can be more than one metre above the floor beside its support.
        float sampleRange = ringingTimer != null ? grabMaxHeight : 0.8f;
        for (float radius = 0.75f; radius < AlarmGoalRadius; radius += 0.75f)
        {
            for (int side = 0; side < 12; side++)
            {
                float angle = side * Mathf.PI / 6f;
                var probe = position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (TryAlarmGoal(probe, sampleRange, position, room)) return true;
            }
        }
        return false;
    }

    private bool TryAlarmGoal(Vector3 probe, float sampleRange, Vector3 source, RoomZone room)
    {
        return NavMesh.SamplePosition(probe, out var hit, sampleRange, NavMesh.AllAreas) &&
            (hit.position - source).sqrMagnitude <= AlarmGoalRadius * AlarmGoalRadius &&
            (ringingTimer != null
                ? CanReachGrab(hit.position, source)
                : Mathf.Abs(hit.position.y - source.y) <= 1.2f && (room == null || House.RoomAt(hit.position) == room)) &&
            BuildPath(hit.position);
    }

    private sealed class InvestigateState : NpcState
    {
        private float lookTime;
        private bool arrived;
        private bool replanAfterDoor;
        private Vector3 destination;
        public InvestigateState(NpcBrain owner) : base(owner) { }
        public override string Name => "Investigate";

        public override void Enter(State<NpcBrain> previous)
        {
            var o = Owner;
            lookTime = 0f;
            arrived = false;
            o.hasLookBase = false;
            o.doorResume = 3;
            replanAfterDoor = previous is DoorState;
            if (!replanAfterDoor) o.newNoise = true;
            o.SetAnimation("Walk", NpcPosture.Stand);
        }

        public override void Tick(float dt)
        {
            var o = Owner;
            if (o.ringingTimer != null)
            {
                if (!o.ringingTimer.IsRingingTimer)
                {
                    o.ResumeDailyLife(keepAwareness: true);
                    return;
                }
                if (o.CanReachGrab(o.transform.position, o.noisePosition))
                {
                    o.FacePoint(o.noisePosition, dt);
                    o.ringingTimer.SilenceTimer();
                    o.Note("switched off the timer");
                    o.ResumeDailyLife(keepAwareness: true);
                    return;
                }
            }
            if (o.newNoise || replanAfterDoor)
            {
                if (o.newNoise)
                {
                    o.newNoise = false;
                    o.phaseSearchPending = false;
                    destination = o.preciseNoise ? o.noisePosition : o.GuessNoiseSpot();
                }
                replanAfterDoor = false;
                arrived = o.queuedAlarm ? !o.BuildAlarmPath(destination) : !o.BuildThreatPath(destination);
                if (arrived && destination != o.noisePosition)
                {
                    destination = o.noisePosition;
                    arrived = !o.BuildThreatPath(destination);
                }
                lookTime = 0f;
                o.hasLookBase = false;
            }
            if (!arrived)
            {
                float speed = o.runToNoise ? o.chaseSpeed : o.investigateSpeed;
                if (o.FollowThreatPath(dt, speed, 3)) arrived = true;
                else
                {
                    o.SetAnimation(o.runToNoise ? "Run" : "Walk", NpcPosture.Stand);
                    return;
                }
            }
            o.SetAnimation("LookAround", NpcPosture.Stand);
            lookTime += dt;
            o.LookAround(lookTime, 75f, 1.8f, o.noisePosition - o.transform.position, dt);
            if (o.followingDistraction || lookTime < o.investigateLookTime) return;
            o.Note("found nothing, going back");
            o.ResumeDailyLife();
        }
    }
}
