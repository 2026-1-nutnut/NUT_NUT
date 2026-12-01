using System.Collections.Generic;
using UnityEngine;

public sealed class RaidUtilityDecoy : MonoBehaviour
{
    private const float TimerDelay = 20f;
    private const float FireworkDelay = 3f;
    private const float DistractionDuration = 1f;
    private const float FireworkLoudness = 26f;
    private const float AlarmLoudness = 22f;
    private const float TravelSpeed = 5.5f;
    private const float FireworkRadius = .075f;
    private static readonly List<RaidUtilityDecoy> ActiveBursts = new();
    private Collider[] overlaps = new Collider[8];
    private RaycastHit[] travelHits = new RaycastHit[16];
    private RaidUtilityItemData data;
    private NpcBrain[] residents;
    private Transform user;
    private Vector3 direction;
    private Transform hand;
    private AudioSource sound;
    private ParticleSystem sparks;
    private float elapsed;
    private float nextPulse;
    private float firedAt;
    private Vector3 burstPosition;
    private bool fired;

    internal bool HasFired => fired;
    private bool IsFirework => data.kind == RaidUtilityItemData.UtilityKind.Firework;
    private float Delay => IsFirework ? FireworkDelay : TimerDelay;

    internal void Initialize(RaidUtilityItemData item, Vector3 forward, Transform originator, NpcBrain[] knownResidents,
        float launchDistance)
    {
        data = item;
        user = originator;
        residents = knownResidents;
        direction = forward;
        hand = transform.Find("Hand");
        sound = gameObject.AddComponent<AudioSource>();
        sound.spatialBlend = IsFirework ? .5f : 1f;
        sound.minDistance = 1.6f;
        sound.maxDistance = 24f;
        sound.playOnAwake = false;
        SettingsAudioGain.Bind(sound, SettingsAudioChannel.Sfx);
        if (IsFirework)
        {
            CreateSparks();
            if (MoveFirework(launchDistance)) Fire();
            else if (data.fuse != null) sound.PlayOneShot(data.fuse);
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
        float previous = elapsed;
        elapsed += Time.deltaTime;
        if (!fired)
        {
            if (IsFirework)
            {
                if (MoveFirework(TravelSpeed * Mathf.Min(Time.deltaTime, Delay - previous)))
                {
                    Fire();
                    return;
                }
                if (elapsed < Delay && elapsed >= nextPulse)
                {
                    Emit(8f, .4f, "FireworkFuse");
                    nextPulse = elapsed + .35f;
                }
            }
            else if (hand != null)
            {
                hand.localRotation = Quaternion.Euler(0f, 0f, -360f * Mathf.Clamp01(elapsed / Delay));
            }
            if (elapsed >= Delay) Fire();
        }
        else
        {
            float sinceFire = Time.time - firedAt;
            if (sinceFire >= DistractionDuration) ActiveBursts.Remove(this);
            if (elapsed >= nextPulse && (!IsFirework || sinceFire < .7f))
            {
                Emit(IsFirework ? 18f : AlarmLoudness, .5f, IsFirework ? "FireworkBurst" : "TimerAlarm");
                nextPulse = elapsed + .55f;
            }
        }
    }

    private bool IsObstacle(Collider other) =>
        !other.transform.IsChildOf(transform) && (user == null || !other.transform.IsChildOf(user));

    private bool MoveFirework(float distance)
    {
        // Sweep to the front of the model so its tip reaches the wall before its pivot does.
        float noseOffset = Mathf.Max(0f, data.placementHalfSize.z - FireworkRadius);
        Vector3 center = transform.position + Vector3.up * data.placementHalfSize.y;
        int count;
        while ((count = Physics.OverlapSphereNonAlloc(center, FireworkRadius, overlaps,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
            System.Array.Resize(ref overlaps, overlaps.Length * 2);
        for (int i = 0; i < count; i++)
            if (IsObstacle(overlaps[i])) return true;

        while ((count = Physics.SphereCastNonAlloc(center, FireworkRadius, direction, travelHits, distance + noseOffset,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == travelHits.Length)
            System.Array.Resize(ref travelHits, travelHits.Length * 2);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = travelHits[i];
            if (IsObstacle(hit.collider)) nearest = Mathf.Min(nearest, hit.distance);
        }
        transform.position += direction * Mathf.Clamp(nearest - noseOffset, 0f, distance);
        return nearest < float.PositiveInfinity;
    }

    private void Fire()
    {
        fired = true;
        firedAt = Time.time;
        burstPosition = transform.position;
        ActiveBursts.Add(this);
        sound.Stop();
        if (data.report != null)
        {
            if (IsFirework) sound.PlayOneShot(data.report);
            else
            {
                sound.clip = data.report;
                sound.loop = true;
                sound.Play();
            }
        }
        if (IsFirework)
        {
            foreach (var mesh in GetComponentsInChildren<MeshRenderer>()) mesh.enabled = false;
            var emission = sparks.emission;
            emission.enabled = false;
            var main = sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.33f, .8f);
            main.startSize = new ParticleSystem.MinMaxCurve(.065f, .135f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            sparks.Emit(54);
        }
        else
        {
            CreateSparks();
            var emission = sparks.emission;
            emission.rateOverTime = 8f;
            sparks.Emit(18);
        }
        Emit(IsFirework ? FireworkLoudness : AlarmLoudness, .7f, IsFirework ? "FireworkBurst" : "TimerAlarm");
        // Repeat after a simulation tick so a resident who just woke can investigate.
        nextPulse = elapsed + .18f;
        if (IsFirework) Destroy(gameObject, 1.25f);
    }

    internal static bool TryGetDistraction(NpcBrain resident, out Vector3 position)
    {
        position = default;
        float closest = float.PositiveInfinity;
        foreach (var decoy in ActiveBursts)
        {
            if (decoy == null || Time.time - decoy.firedAt >= DistractionDuration ||
                System.Array.IndexOf(decoy.residents, resident) < 0) continue;
            float distance = (decoy.burstPosition - resident.transform.position).sqrMagnitude;
            if (distance >= closest || !resident.CanHearDistraction(decoy.burstPosition + Vector3.up * .16f,
                    decoy.IsFirework ? FireworkLoudness : AlarmLoudness)) continue;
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
