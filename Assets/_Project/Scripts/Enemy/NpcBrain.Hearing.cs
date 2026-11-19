using UnityEngine;

// Hearing: each NoiseBus event is judged on its own (nothing piles up). What he hears is
//   loudness x distance falloff (1 - d / hearingRange) x 0.5 per wall/floor in between (or around through doorways).
// At hearingThreshold or more he walks over to check; at runThreshold or more he runs. There he looks around,
// chases if he sees the squirrel, otherwise goes back to what he was doing.
public sealed partial class NpcBrain
{
    [Header("Hearing")]
    [SerializeField, Min(0.5f), Tooltip("Noise beyond this distance is not heard at all.")]
    private float hearingRange = 14f;
    [SerializeField, Min(0.01f), Tooltip("Heard loudness (after distance and walls) that makes him come and check.")]
    private float hearingThreshold = 1.5f;
    [SerializeField, Min(0.01f), Tooltip("Heard loudness that makes him run there instead of walking.")]
    private float runThreshold = 6f;
    [SerializeField, Range(0f, 1f), Tooltip("Loudness kept through each wall / floor in between.")]
    private float wallDamping = 0.5f;
    [SerializeField, Range(0f, 1f), Tooltip("Hearing while asleep (fraction).")]
    private float asleepHearing = 0.4f;
    [SerializeField, Min(0f), Tooltip("He walks to a point this far off the real noise (he only knows roughly where).")]
    private float hearingError = 0.6f;
    [SerializeField, Min(0.5f)] private float investigateLookTime = 3f;
    [SerializeField, Min(0.1f)] private float investigateSpeed = 1.7f;

    private readonly RaycastHit[] hearingHits = new RaycastHit[32];
    private float heard;        // loudness of the noise he is reacting to (0 = none)
    private Vector3 noisePosition;
    private bool hasNoise;     // a noise loud enough to react to is waiting
    private bool newNoise;     // InvestigateState should re-plan toward noisePosition
    private bool runToNoise;

    public float HeardNoise => heard;
    public bool RunsToNoise => runToNoise;
    public float HearingThreshold => hearingThreshold;
    public bool IsInvestigating => Machine?.Current is InvestigateState;
    public Vector3 NoisePosition => noisePosition;
    public int NoisesInvestigated { get; private set; }

    private void OnEnable() => NoiseBus.OnNoise += Hear;

    private void OnDisableHearing() => NoiseBus.OnNoise -= Hear;

    private void Hear(NoiseEvent e)
    {
        if (Machine == null || e.Source == gameObject) return;
        var ear = transform.position + Vector3.up * 1.6f;
        float distance = Vector3.Distance(ear, e.Position);
        if (distance >= hearingRange) return;
        // Louder of: straight through the walls, or around through the doorways (closed doors damp it).
        float straight = Falloff(distance) * Occlusion(ear, e.Position + Vector3.up * 0.15f);
        float around = AroundLoudness(e.Position);
        float perceived = e.Loudness * Mathf.Max(straight, around);
        LastPerceived = perceived;
        if (Posture == NpcPosture.Lie && Machine.Current is PerformState) perceived *= asleepHearing;
        if (perceived < hearingThreshold) return;
        // While already reacting, only a louder noise redirects him.
        if (hasNoise && perceived < heard) return;
        heard = perceived;
        runToNoise = runToNoise && hasNoise || perceived >= runThreshold;
        noisePosition = e.Position;
        hasNoise = true;
        newNoise = true;
    }

    public float LastPerceived { get; private set; }

    private float Falloff(float distance) => Mathf.Clamp01(1f - distance / hearingRange);

    private readonly float[] wallDistances = new float[32];
    private UnityEngine.AI.NavMeshPath hearingPath;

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

    private float AroundLoudness(Vector3 noise)
    {
        if (House == null) return 0f;
        if (!UnityEngine.AI.NavMesh.SamplePosition(noise, out var hit, 1.2f, UnityEngine.AI.NavMesh.AllAreas)) return 0f;
        if (hearingPath == null) hearingPath = new UnityEngine.AI.NavMeshPath();
        if (!UnityEngine.AI.NavMesh.CalculatePath(transform.position, hit.position, UnityEngine.AI.NavMesh.AllAreas, hearingPath) ||
            hearingPath.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) return 0f;
        var c = hearingPath.corners;
        float length = Vector3.Distance(hit.position, noise);
        int closed = 0;
        for (int i = 1; i < c.Length; i++)
        {
            length += Vector3.Distance(c[i - 1], c[i]);
            var door = House.DoorNear(c[i - 1], c[i]);
            if (door != null && !door.IsOpen) closed++;
        }
        if (length >= hearingRange) return 0f;
        return Falloff(length) * Mathf.Pow(wallDamping, closed);
    }

    private void UpdateHearing(float dt)
    {
        if (!hasNoise) return;
        var current = Machine.Current;
        if (current is ChaseState || current is AttackState || current is HoldState || current is RecoverState) return;
        if (current is InvestigateState) return; // it follows newNoise itself
        if (current is DoorState)
        {
            doorResume = 3;
            return;
        }
        BeginInvestigate();
    }

    private void BeginInvestigate()
    {
        ReleaseActivity();
        NoisesInvestigated++;
        Note($"heard a noise ({heard:F1}), {(runToNoise ? "running" : "going")} to check");
        doorResume = 3;
        Machine.ChangeState<InvestigateState>();
    }

    private Vector3 GuessNoiseSpot()
    {
        var offset = Random.insideUnitCircle * hearingError;
        return noisePosition + new Vector3(offset.x, 0f, offset.y);
    }

    private sealed class InvestigateState : NpcState
    {
        private float lookTime;
        private bool arrived;
        public InvestigateState(NpcBrain owner) : base(owner) { }
        public override string Name => "Investigate";

        public override void Enter(State<NpcBrain> previous)
        {
            var o = Owner;
            lookTime = 0f;
            arrived = false;
            o.hasLookBase = false;
            o.doorResume = 3;
            if (!(previous is DoorState)) o.newNoise = true; // plan a path on the first tick
            o.SetAnimation("Walk", NpcPosture.Stand);
        }

        public override void Tick(float dt)
        {
            var o = Owner;
            if (o.newNoise)
            {
                o.newNoise = false;
                var guess = o.GuessNoiseSpot();
                if (o.BuildThreatPath(guess) || o.BuildThreatPath(o.noisePosition))
                {
                    arrived = false;
                    lookTime = 0f;
                    o.hasLookBase = false;
                }
                else if (!arrived && o.corners.Count == 0)
                {
                    arrived = true; // cannot reach it: look from here
                }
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
            if (lookTime < o.investigateLookTime) return;
            o.hasNoise = false;
            o.heard = 0f;
            o.runToNoise = false;
            o.Note("found nothing, going back");
            o.ResumeDailyLife();
        }
    }
}
