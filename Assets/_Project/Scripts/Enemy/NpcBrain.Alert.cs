using System;
using System.Collections.Generic;
using UnityEngine;

public enum NpcAlertLevel
{
    Quiet = 1,     // 조용함
    Stirring = 2,  // 뒤척임
    Awake = 3,     // 깨어남
    Searching = 4, // 수색
}

public readonly struct NpcCaughtEvent
{
    public readonly NpcBrain Npc;
    public readonly GameObject Squirrel;
    public readonly float Time;            // UnityEngine.Time.time when caught
    public readonly NpcAlertLevel AlertLevel;
    public readonly Vector3 Position;

    public NpcCaughtEvent(NpcBrain npc, GameObject squirrel, float time, NpcAlertLevel alertLevel, Vector3 position)
    {
        Npc = npc; Squirrel = squirrel; Time = time; AlertLevel = alertLevel; Position = position;
    }
}

public sealed partial class NpcBrain
{
    [Header("Raid Alert")]
    [SerializeField] private NpcAlertLevel alertLevel = NpcAlertLevel.Quiet;
    [SerializeField, Min(0.01f), Tooltip("Total item pickup noise required to wake up.")]
    private float wakeNoiseThreshold = 12f;
    [SerializeField, Min(0.01f), Tooltip("Total item pickup noise required to start searching.")]
    private float searchNoiseThreshold = 30f;

    private ActivitySpot startingBed;
    private bool WantsToSleep => startingBed != null && startingBed.isActiveAndEnabled &&
        alertLevel < NpcAlertLevel.Awake;
    private float AwakeThreshold => Mathf.Max(0.01f, wakeNoiseThreshold);
    private float SearchThreshold => Mathf.Max(AwakeThreshold, searchNoiseThreshold);

    public NpcAlertLevel AlertLevel => alertLevel;
    public float AccumulatedPickupNoise { get; private set; }
    public bool IsSleeping => Machine?.Current is SleepState;
    public event Action<NpcBrain, NpcAlertLevel> OnAlertLevelChanged;

    // Raised for every resident in the scene; W3-9 subscribes here.
    public static event Action<NpcCaughtEvent> SquirrelCaught;
    public event Action<NpcCaughtEvent> OnCaughtSquirrel;
    public int CatchCount { get; private set; }

    public void SetAlertLevel(NpcAlertLevel level)
    {
        if (level == alertLevel) return;
        alertLevel = level;
        Note($"raid alert {level} (pickup noise {AccumulatedPickupNoise:F1})");
        OnAlertLevelChanged?.Invoke(this, level);
    }

    private ActivitySpot FindStartingBed()
    {
        if (House == null) return null;

        var beds = new List<ActivitySpot>();
        foreach (var spot in House.Spots)
        {
            if (spot == null || !spot.isActiveAndEnabled || spot.Occupied ||
                spot.ActivityId != "Sleep" || spot.Posture != NpcPosture.Lie || !spot.HasAnimationSpot)
                continue;

            if (spot.Room?.RoomId is "1F_Bedroom" or "2F_Bedroom")
                beds.Add(spot);
        }
        return beds.Count > 0 ? beds[rng.Next(beds.Count)] : null;
    }

    // True only for the pickup that first reaches the search threshold.
    private bool RecordPickupNoise(float points)
    {
        if (!(points > 0f) || float.IsInfinity(points)) return false;

        AccumulatedPickupNoise += points;
        if (alertLevel < NpcAlertLevel.Awake && AccumulatedPickupNoise >= AwakeThreshold)
            SetAlertLevel(NpcAlertLevel.Awake);

        if (alertLevel >= NpcAlertLevel.Searching || AccumulatedPickupNoise < SearchThreshold) return false;

        SetAlertLevel(NpcAlertLevel.Searching);
        return true;
    }

    private bool TryWakeForBedroomNoise(NoiseEvent noise)
    {
        if (!IsSleeping || noise.Kind is not ("Jump" or "Pickup") || Target?.Room == null ||
            !Target.Room.Contains(noise.Position + Vector3.up * 0.05f) ||
            noise.Source == null || !noise.Source.TryGetComponent(out PlayerController intruder))
            return false;

        if (squirrel != intruder || capture == null) BindSquirrel(intruder);
        RememberHiddenNoise(noise, Occlusion(transform.position + Vector3.up * 1.6f,
            noise.Position + Vector3.up * 0.15f));
        lastSeenPosition = noise.Position;
        lastSeenDirection = Vector3.zero;
        lastSeenAt = simTime;
        visibility = 1f;
        Note($"wakes for {noise.Kind} in {Target.Room.RoomId}");
        QueueNoise(noise.Position, noise.Loudness, true, precise: true);
        BeginInvestigate(); // SleepState exits to walkable ground before chasing.

        var direction = Vector3.ProjectOnPlane(noise.Position - transform.position, Vector3.up);
        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(direction);
        if (capture.CanBeCaught)
        {
            ClearInvestigationNoise();
            Machine.ChangeState<ChaseState>();
            TryCatchOnContact();
        }
        return true;
    }

    private sealed class SleepState : NpcState
    {
        private ActivitySpot bed;
        private Vector3 bedside;

        public SleepState(NpcBrain owner) : base(owner) { }
        public override string Name => "Sleep";

        public override void Enter(State<NpcBrain> previous)
        {
            var o = Owner;
            bed = o.Target;
            bedside = o.SpotGoal(bed.transform.position);
            bed.Occupied = true;
            o.transform.position = bed.AnimationPosition;
            var facing = bed.FacingDirection;
            if (facing != Vector3.zero)
                o.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
            o.SetAnimation(bed.AnimationKey, bed.Posture);
            o.Note(previous == null ? $"starts asleep in {bed.Room.RoomId}" : $"goes back to sleep in {bed.Room.RoomId}");
        }

        public override void Tick(float dt)
        {
            if (Owner.AlertLevel >= NpcAlertLevel.Awake)
            {
                Machine.ChangeState<ThinkState>();
                return;
            }

            foreach (var effect in bed.Effects)
                Owner.needs.Restore(effect.need, effect.perSecond * dt);
        }

        public override void Exit(State<NpcBrain> next)
        {
            Owner.EndActivityPresentation(bed, false);
            Owner.transform.position = bedside;
            if (bed != null) bed.Occupied = false;
            if (Owner.Target == bed) Owner.Target = null;
            bed = null;
        }
    }

    private void RaiseCaught()
    {
        CatchCount++;
        var e = new NpcCaughtEvent(this, squirrel != null ? squirrel.gameObject : null, Time.time, alertLevel,
            SquirrelPosition);
        Note($"caught the squirrel (alert {alertLevel})");
        OnCaughtSquirrel?.Invoke(e);
        SquirrelCaught?.Invoke(e);
    }
}
