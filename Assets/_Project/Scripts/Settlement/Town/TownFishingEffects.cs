using UnityEngine;

// Short water bursts and distinct audio cues follow the fishing state machine.
internal sealed class TownFishingEffects : MonoBehaviour
{
    private const int RingCount = 8;
    private const int RingSegments = 36;
    private static readonly Color Foam = new Color(.86f, .96f, 1f, .84f);
    private static readonly Vector3[] Circle = UnitCircle();

    private sealed class Ripple
    {
        internal LineRenderer Line;
        internal Vector3 Center;
        internal float Age, Lifetime, Radius, Weight;
    }

    private readonly Ripple[] rings = new Ripple[RingCount];
    private readonly Vector3[] vertices = new Vector3[RingSegments];
    private ParticleSystem spray;
    private Material ringMaterial, sprayMaterial;
    private AudioSource waterVoice, cueVoice;
    private AudioClip splash, reel, rush, caught, escaped;
    private int nextRing;
    private float splashDelay, reelDelay, wakeDelay;

    private static Vector3[] UnitCircle()
    {
        var points = new Vector3[RingSegments];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = i * Mathf.PI * 2f / RingSegments;
            points[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }
        return points;
    }

    internal void Initialize()
    {
        splash = Load("WaterSplash");
        reel = Load("ReelClick");
        rush = Load("FishRush");
        caught = Load("FishCaught");
        escaped = Load("FishEscaped");

        var water = new GameObject("Fishing water audio");
        water.transform.SetParent(transform, false);
        waterVoice = RaidAudio.Create3D(water, 5f, 20f);
        cueVoice = gameObject.AddComponent<AudioSource>();
        cueVoice.playOnAwake = false;
        cueVoice.outputAudioMixerGroup = RaidAudio.SfxGroup;
        cueVoice.ignoreListenerVolume = cueVoice.outputAudioMixerGroup != null;

        var shader = Resources.Load<Shader>("FishingFx/WaterFoam");
        if (shader == null) return;
        ringMaterial = new Material(shader);
        sprayMaterial = new Material(shader);
        sprayMaterial.SetFloat("_Roundness", 1f);
        for (int i = 0; i < rings.Length; i++)
        {
            var obj = new GameObject("Fishing ripple");
            obj.transform.SetParent(transform, false);
            var line = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = ringMaterial;
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = RingSegments;
            line.alignment = LineAlignment.TransformZ;
            obj.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            line.enabled = false;
            rings[i] = new Ripple { Line = line };
        }

        var droplets = new GameObject("Fishing spray");
        droplets.transform.SetParent(transform, false);
        spray = droplets.AddComponent<ParticleSystem>();
        spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = spray.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        main.gravityModifier = .8f;
        var emission = spray.emission;
        emission.enabled = false;
        var renderer = droplets.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = sprayMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
    }

    private static AudioClip Load(string name) => Resources.Load<AudioClip>("FishingSfx/" + name);

    internal void StyleLine(LineRenderer line)
    {
        if (!ringMaterial) return;
        // A fine strand stays visible in the shadow of the arch. Reuse the
        // depth-tested vertex-colour material already owned by the splash pool.
        line.sharedMaterial = ringMaterial;
        line.startColor = new Color(.88f, .68f, .39f, .46f);
        line.endColor = new Color(.66f, .86f, .97f, .64f);
    }

    internal void FloatWake(Vector3 surface, float dt)
    {
        wakeDelay -= dt;
        if (!ringMaterial || wakeDelay > 0f) return;
        AddRipple(surface, .255f, 1.05f, .47f);
        wakeDelay = 1.15f;
    }

    private static void Play(AudioSource voice, AudioClip clip, float volume)
    {
        if (voice != null && clip != null) voice.PlayOneShot(clip, volume);
    }

    internal void BeginRush(Vector3 surface)
    {
        Play(cueVoice, rush, .36f);
        Splash(surface, 1f);
        splashDelay = .32f;
    }

    internal void Fight(float dt, Vector3 surface, bool rushing, bool gaining)
    {
        splashDelay -= dt;
        reelDelay -= dt;
        if (rushing && splashDelay <= 0f)
        {
            Splash(surface, .75f);
            splashDelay = .34f;
        }
        if (gaining && reelDelay <= 0f)
        {
            Play(cueVoice, reel, .26f);
            reelDelay = .24f;
        }
    }

    internal void Result(Vector3 surface, bool success)
    {
        Splash(surface, success ? .8f : 1.15f);
        Play(cueVoice, success ? caught : escaped, .54f);
    }

    private void Splash(Vector3 surface, float strength)
    {
        waterVoice.transform.position = surface;
        Play(waterVoice, splash, .46f * strength);
        if (spray == null) return;
        if (!spray.isPlaying) spray.Play();
        for (int i = 0; i < 15; i++)
        {
            Vector3 direction = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            var particle = new ParticleSystem.EmitParams
            {
                position = surface + Vector3.up * .035f,
                velocity = direction * Random.Range(.35f, .95f) * strength + Vector3.up * Random.Range(.85f, 1.65f) * strength,
                startSize = Random.Range(.035f, .068f),
                startLifetime = Random.Range(.24f, .46f),
                startColor = Foam
            };
            spray.Emit(particle, 1);
        }
        AddRipple(surface, .48f * strength, .58f);
        AddRipple(surface, .78f * strength, .80f);
    }

    private void AddRipple(Vector3 surface, float radius, float lifetime, float weight = 1f)
    {
        var ring = rings[nextRing];
        nextRing = (nextRing + 1) % rings.Length;
        ring.Age = 0f;
        ring.Lifetime = lifetime;
        ring.Radius = radius;
        ring.Weight = weight;
        ring.Center = surface + Vector3.up * .024f;
        ring.Line.enabled = true;
        Draw(ring);
    }

    private void Draw(Ripple ring)
    {
        float t = Mathf.Clamp01(ring.Age / ring.Lifetime);
        float radius = Mathf.Lerp(.08f, ring.Radius, t);
        Color color = Foam;
        color.a *= (1f - t) * .72f * ring.Weight;
        ring.Line.startColor = ring.Line.endColor = color;
        ring.Line.widthMultiplier = Mathf.Lerp(.035f, .012f, t) * ring.Weight;
        for (int i = 0; i < RingSegments; i++)
            vertices[i] = ring.Center + Circle[i] * radius;
        ring.Line.SetPositions(vertices);
    }

    internal void Advance(float dt)
    {
        if (spray == null) return;
        foreach (var ring in rings)
        {
            if (!ring.Line.enabled) continue;
            ring.Age += dt;
            if (ring.Age >= ring.Lifetime) ring.Line.enabled = false;
            else Draw(ring);
        }
    }

    internal void Clear()
    {
        splashDelay = reelDelay = wakeDelay = 0f;
        if (waterVoice != null) waterVoice.Stop();
        if (cueVoice != null) cueVoice.Stop();
        if (spray != null) spray.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        foreach (var ring in rings)
            if (ring != null) ring.Line.enabled = false;
    }

    private void OnDestroy()
    {
        if (ringMaterial != null) Destroy(ringMaterial);
        if (sprayMaterial != null) Destroy(sprayMaterial);
    }
}
