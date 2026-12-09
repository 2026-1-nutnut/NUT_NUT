using System.Collections.Generic;
using UnityEngine;

public sealed class RaidUtilityDecoy : MonoBehaviour
{
    private const float TimerDelay = 20f;
    internal const string TimerAlarm = "TimerAlarm";
    private const float FireworkDuration = 3f;
    private const float FireworkPulseInterval = .4f;
    private const float FireworkLoudness = 26f;
    private const float AlarmLoudness = 22f;
    private static readonly List<RaidUtilityDecoy> ActiveBursts = new();
    private readonly Collider[] travelOverlaps = new Collider[8];
    private readonly RaycastHit[] travelHits = new RaycastHit[16];
    private RaidUtilityItemData data;
    private NpcBrain[] residents;
    private Transform user;
    private FireworkFlight flight;
    private Transform hand;
    private AudioSource sound;
    private ParticleSystem sparks;
    private float elapsed;
    private float nextPulse;
    private float firedAt;
    private Vector3 burstPosition;
    private bool fired;

    internal bool HasFired => fired;
    internal bool IsRingingTimer => isActiveAndEnabled && fired && !IsFirework;
    private bool IsFirework => data.kind == RaidUtilityItemData.UtilityKind.Firework;

    internal void SilenceTimer()
    {
        if (!IsRingingTimer) return;
        sound.Stop();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        enabled = false;
    }

    internal void Initialize(RaidUtilityItemData item, Vector3 velocity, Transform originator, NpcBrain[] knownResidents)
    {
        data = item;
        user = originator;
        residents = knownResidents;
        hand = transform.Find("Hand");
        sound = gameObject.AddComponent<AudioSource>();
        sound.spatialBlend = 1f;
        sound.minDistance = 1.6f;
        sound.maxDistance = 24f;
        sound.playOnAwake = false;
        SettingsAudioGain.Bind(sound, SettingsAudioChannel.Sfx);
        if (IsFirework)
        {
            flight = new FireworkFlight(transform.position, velocity, user, transform, travelOverlaps);
            transform.position = flight.BasePosition;
        }
        else if (data.fuse != null)
        {
            sound.clip = data.fuse;
            sound.loop = true;
            sound.Play();
        }
    }

    private void Update()
    {
        if (data == null || Time.deltaTime <= 0f) return;
        elapsed += Time.deltaTime;
        if (!fired)
        {
            if (IsFirework)
            {
                float remaining = Time.deltaTime;
                while (remaining > 0f && !flight.IsFinished)
                {
                    float step = Mathf.Min(remaining, FireworkFlight.StepTime);
                    flight.Advance(step, user, transform, travelHits);
                    remaining -= step;
                }
                transform.position = flight.BasePosition;
                if (flight.HasLanded) Fire();
                else if (flight.IsFinished) Destroy(gameObject);
                return;
            }

            if (hand != null)
                hand.localRotation = Quaternion.Euler(0f, 0f, -360f * Mathf.Clamp01(elapsed / TimerDelay));
            if (elapsed >= TimerDelay) Fire();
            return;
        }

        float sinceFire = Time.time - firedAt;
        if (IsFirework && sinceFire >= FireworkDuration)
        {
            sound.Stop();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            enabled = false;
            Destroy(gameObject, .55f);
            return;
        }

        if (elapsed < nextPulse) return;
        if (IsFirework)
        {
            if (data.report != null) sound.PlayOneShot(data.report, .45f);
            sparks.Emit(Random.Range(6, 12));
            Emit(FireworkLoudness, Mathf.Min(FireworkPulseInterval, FireworkDuration - sinceFire), "FireworkBurst");
            nextPulse = elapsed + FireworkPulseInterval;
        }
        else
        {
            Emit(AlarmLoudness, .5f, TimerAlarm);
            nextPulse = elapsed + .55f;
        }
    }

    internal struct FireworkFlight
    {
        internal const float StepTime = .04f;
        internal const int MaxSteps = 60;
        private const float Radius = .11f;
        private const float Clearance = .01f;
        private readonly bool blockedAtLaunch;
        private Vector3 velocity;
        private float age;

        internal Vector3 Position { get; private set; }
        internal Vector3 BasePosition => Position - Vector3.up * Radius;
        internal bool HasLanded { get; private set; }
        internal bool IsFinished => blockedAtLaunch || HasLanded || age >= StepTime * MaxSteps - .0001f;

        internal FireworkFlight(Vector3 position, Vector3 velocity, Transform owner, Transform device,
            Collider[] overlaps) : this()
        {
            Position = position;
            this.velocity = velocity;
            // A sphere cast skips obstacles already intersecting its origin.
            const int layers = Physics.DefaultRaycastLayers;
            const QueryTriggerInteraction ignoreTriggers = QueryTriggerInteraction.Ignore;
            int count = Physics.OverlapSphereNonAlloc(position, Radius, overlaps, layers, ignoreTriggers);
            if (count == overlaps.Length)
            {
                overlaps = Physics.OverlapSphere(position, Radius, layers, ignoreTriggers);
                count = overlaps.Length;
            }
            for (int i = 0; i < count; i++)
            {
                if (!IsObstacle(overlaps[i], owner, device)) continue;
                blockedAtLaunch = true;
                break;
            }
        }

        private static bool IsObstacle(Collider collider, Transform owner, Transform device) =>
            (owner == null || !collider.transform.IsChildOf(owner)) &&
            (device == null || !collider.transform.IsChildOf(device));

        internal void Advance(float seconds, Transform owner, Transform device, RaycastHit[] hits)
        {
            age += seconds;
            Vector3 gravity = Physics.gravity;
            Vector3 delta = velocity * seconds + gravity * (.5f * seconds * seconds);
            velocity += gravity * seconds;
            float distance = delta.magnitude;
            if (distance <= .00001f) return;

            Vector3 direction = delta / distance;
            const int layers = Physics.DefaultRaycastLayers;
            const QueryTriggerInteraction ignoreTriggers = QueryTriggerInteraction.Ignore;
            int count = Physics.SphereCastNonAlloc(Position, Radius, direction, hits, distance, layers, ignoreTriggers);
            if (count == hits.Length)
            {
                hits = Physics.SphereCastAll(Position, Radius, direction, distance, layers, ignoreTriggers);
                count = hits.Length;
            }

            RaycastHit closest = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || !IsObstacle(hit.collider, owner, device)) continue;
                closest = hit;
                nearest = hit.distance;
            }

            if (closest.collider == null)
            {
                Position += delta;
                return;
            }

            Position += direction * Mathf.Max(0f, nearest - Clearance);
            HasLanded = direction.y < 0f && closest.normal.y >= .55f;
            // A wall or ceiling stops the throw. The firework drops from that point to the floor.
            velocity = Vector3.zero;
        }
    }

    private void Fire()
    {
        fired = true;
        firedAt = Time.time;
        burstPosition = transform.position;
        sound.Stop();
        if (IsFirework)
        {
            ActiveBursts.Add(this);
            if (data.fuse != null)
            {
                sound.clip = data.fuse;
                sound.loop = true;
                sound.Play();
            }
            if (data.report != null) sound.PlayOneShot(data.report, .65f);
            CreateSparks();
            var emission = sparks.emission;
            emission.enabled = false;
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .48f);
            main.startSize = new ParticleSystem.MinMaxCurve(.045f, .095f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.6f, 2.3f);
            sparks.Emit(17);
            Emit(FireworkLoudness, FireworkPulseInterval, "FireworkBurst");
            nextPulse = elapsed + FireworkPulseInterval;
            return;
        }

        if (data.report != null)
        {
            sound.clip = data.report;
            sound.loop = true;
            sound.Play();
        }
        CreateSparks();
        var alarmEmission = sparks.emission;
        alarmEmission.rateOverTime = 8f;
        sparks.Emit(18);
        Emit(AlarmLoudness, .7f, TimerAlarm);
        // Repeat after a simulation tick so a resident who just woke can investigate.
        nextPulse = elapsed + .18f;
    }

    internal static bool TryGetDistraction(NpcBrain resident, out Vector3 position)
    {
        position = default;
        float closest = float.PositiveInfinity;
        foreach (var decoy in ActiveBursts)
        {
            if (decoy == null || Time.time - decoy.firedAt >= FireworkDuration ||
                System.Array.IndexOf(decoy.residents, resident) < 0) continue;
            float distance = (decoy.burstPosition - resident.transform.position).sqrMagnitude;
            if (distance >= closest || !resident.CanHearDistraction(decoy.burstPosition + Vector3.up * .16f,
                    FireworkLoudness)) continue;
            closest = distance;
            position = decoy.burstPosition;
        }
        return closest < float.PositiveInfinity;
    }

    private void OnDisable() => ActiveBursts.Remove(this);

    private void Emit(float loudness, float duration, string kind)
    {
        Vector3 position = transform.position + Vector3.up * .16f;
        foreach (var resident in residents)
        {
            if (resident == null || !resident.isActiveAndEnabled || !resident.IsSleeping) continue;
            Vector3 ear = resident.transform.position + Vector3.up * .9f;
            float intensity = loudness * Mathf.Clamp01(1f - Vector3.Distance(position, ear) / resident.CurrentHearingRange);
            if (RaidUtilityItems.BlockedBetween(position, ear, transform, resident.transform)) intensity *= .3f;
            if (intensity >= Mathf.Max(6f, resident.HearingThreshold)) resident.SetAlertLevel(NpcAlertLevel.Awake);
        }
        NoiseBus.Emit(position, loudness, duration, gameObject, kind);
    }

    private void CreateSparks()
    {
        var emitter = new GameObject(IsFirework ? "Firework Sparks" : "Alarm Sparks");
        emitter.SetActive(false);
        emitter.transform.SetParent(transform, false);
        emitter.transform.localPosition = Vector3.up * (IsFirework ? .06f : .3f);
        sparks = emitter.AddComponent<ParticleSystem>();
        var main = sparks.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.2f, .5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.15f, .75f);
        main.startSize = new ParticleSystem.MinMaxCurve(.035f, .075f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .34f, .08f), new Color(1f, .94f, .34f));
        main.gravityModifier = .14f;
        main.maxParticles = 140;
        var shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .04f;
        var emission = sparks.emission;
        emission.rateOverTime = IsFirework ? 31f : 0f;
        sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = data.sparkMaterial;
        emitter.SetActive(true);
        sparks.Play();
    }
}
