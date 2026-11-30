using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal sealed class RaidAcornEffects
{
    private static readonly Color Gold = new Color(1f, 0.72f, 0.31f);
    private static readonly Color PaleGold = new Color(1f, 0.88f, 0.56f);
    private readonly List<Material> materials = new List<Material>(4);
    private readonly List<Dizzy> dizzyTargets = new List<Dizzy>(2);
    private readonly Camera view;
    private readonly Transform shot;
    private readonly Renderer nut;
    private readonly Renderer cap;
    private readonly TrailRenderer trail;
    private readonly ParticleSystem impact;
    private readonly Light impactLight;
    private float impactLightUntil;
    private readonly Material spriteMaterial;
    private readonly Material starMaterial;
    private readonly Mesh starMesh;
    private readonly AudioSource audioFallback;
    private readonly AudioClip launchClip;
    private readonly AudioClip impactClip;
    private readonly AudioClip stunClip;
    private readonly AudioClip dryClip;

    private sealed class Dizzy
    {
        public readonly IThreatSource Target;
        public readonly Transform Root;
        public readonly Transform[] Stars;
        public float Elapsed;

        public Dizzy(IThreatSource target, Transform root, Transform[] stars)
        {
            Target = target;
            Root = root;
            Stars = stars;
        }
    }

    internal Transform Root { get; }

    internal RaidAcornEffects(Scene scene, Camera cameraView)
    {
        view = cameraView;
        var root = new GameObject("Acorn Sling Presentation");
        SceneManager.MoveGameObjectToScene(root, scene);
        Root = root.transform;
        Shader sprites = Shader.Find("Sprites/Default");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        spriteMaterial = MakeMaterial(sprites != null ? sprites : unlit, Color.white);
        starMaterial = MakeMaterial(sprites != null ? sprites : unlit, PaleGold);
        starMesh = CreateStarMesh();

        shot = Child("Flying Acorn", Root);
        var woodShader = unlit != null ? unlit : sprites;
        nut = CreateNutPart("Amber Shell", new Vector3(0f, 0f, -0.012f), new Vector3(0.085f, 0.083f, 0.12f),
            MakeMaterial(woodShader, new Color(0.64f, 0.27f, 0.075f)));
        cap = CreateNutPart("Dark Acorn Cap", new Vector3(0f, 0f, 0.033f), new Vector3(0.103f, 0.102f, 0.054f),
            MakeMaterial(woodShader, new Color(0.31f, 0.15f, 0.075f)));
        trail = shot.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = spriteMaterial;
        trail.time = 0.14f;
        trail.minVertexDistance = 0.025f;
        trail.startWidth = 0.026f;
        trail.endWidth = 0.002f;
        trail.startColor = PaleGold;
        trail.endColor = new Color(Gold.r, Gold.g, Gold.b, 0f);
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        EndShot();

        impact = Child("Acorn Impact Sparks", Root).gameObject.AddComponent<ParticleSystem>();
        impact.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = impact.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.6f;
        main.maxParticles = 48;
        var emission = impact.emission;
        emission.enabled = false;
        var shape = impact.shape;
        shape.enabled = false;
        var size = impact.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        var particleRenderer = impact.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sharedMaterial = spriteMaterial;
        particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;

        impactLight = Child("Acorn Impact Light", Root).gameObject.AddComponent<Light>();
        impactLight.type = LightType.Point;
        impactLight.color = new Color(1f, 0.83f, 0.57f);
        impactLight.range = 2.7f;
        impactLight.enabled = false;

        audioFallback = Root.gameObject.AddComponent<AudioSource>();
        audioFallback.playOnAwake = false;
        launchClip = MakeClip("Acorn Sling Pluck", 0.19f, 490f, 133f, 0.13f);
        impactClip = MakeClip("Acorn Wood Tap", 0.13f, 242f, 91f, 0.37f);
        stunClip = MakeClip("Acorn Star Chime", 0.34f, 770f, 830f, 0.025f, chime: true);
        dryClip = MakeClip("Acorn Empty Click", 0.08f, 255f, 150f, 0.19f);
    }

    internal void BeginShot(Vector3 position, Vector3 direction, bool followShot)
    {
        shot.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
        shot.localScale = Vector3.one * (followShot ? 1.24f : 1f);
        trail.Clear();
        trail.emitting = true;
        if (nut != null) nut.enabled = true;
        if (cap != null) cap.enabled = true;
        Play(launchClip, 0.52f);
    }

    internal void MoveShot(Vector3 position, float dt)
    {
        shot.position = position;
        shot.Rotate(640f * dt, 0f, 0f, Space.Self);
    }

    internal void EndShot()
    {
        trail.emitting = false;
        if (nut != null) nut.enabled = false;
        if (cap != null) cap.enabled = false;
        if (impactLight != null) impactLight.enabled = false;
    }

    internal void Impact(Vector3 point, Vector3 normal, bool stunned, bool followShot)
    {
        shot.position = point;
        EndShot();
        Play(impactClip, stunned ? 0.56f : 0.38f);
        if (stunned) Play(stunClip, 0.48f);
        if (stunned && followShot)
        {
            impactLight.transform.position = point + normal * 0.36f + Vector3.up * 0.16f;
            impactLightUntil = Time.unscaledTime + 0.34f;
            impactLight.enabled = true;
        }

        impact.Play(false);
        Vector3 lateral = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
        Vector3 tangent = Vector3.Cross(normal, lateral);
        int count = stunned ? 18 : 8;
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.39996f;
            float spread = 0.7f + (i % 5) * 0.26f;
            Vector3 velocity = (lateral * Mathf.Cos(angle) + tangent * Mathf.Sin(angle)) * spread +
                normal * (0.3f + (i % 3) * 0.31f) + Vector3.up * 0.65f;
            var spark = new ParticleSystem.EmitParams
            {
                position = point + normal * 0.015f,
                velocity = velocity,
                startLifetime = 0.29f + (i % 4) * 0.056f,
                startSize = 0.025f + (i % 5) * 0.009f,
                startColor = i % 3 == 0 ? PaleGold : Gold,
                rotation = angle * Mathf.Rad2Deg
            };
            impact.Emit(spark, 1);
        }
    }

    internal void PlayDry() => Play(dryClip, 0.34f);

    internal void ShowDizzy(IThreatSource target)
    {
        var visual = dizzyTargets.Find(entry => ReferenceEquals(entry.Target, target));
        if (visual == null)
        {
            Transform root = Child("Acorn Stun Stars", Root);
            var stars = new Transform[3];
            for (int i = 0; i < stars.Length; i++)
            {
                Transform star = Child("Dizzy Star", root);
                star.gameObject.AddComponent<MeshFilter>().sharedMesh = starMesh;
                var renderer = star.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = starMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                stars[i] = star;
            }
            visual = new Dizzy(target, root, stars);
            dizzyTargets.Add(visual);
        }
        visual.Elapsed = 0f;
        visual.Root.gameObject.SetActive(true);
    }

    internal void UpdateDizzyEffects(float dt)
    {
        if (impactLight.enabled)
        {
            float remaining = Mathf.Clamp01((impactLightUntil - Time.unscaledTime) / 0.34f);
            impactLight.intensity = remaining * remaining * 1.8f;
            if (remaining <= 0f) impactLight.enabled = false;
        }
        if (view == null) return;
        foreach (var visual in dizzyTargets)
        {
            bool stunned = visual.Target switch
            {
                NpcBrain resident => resident != null && resident.isActiveAndEnabled && resident.IsAcornStunned,
                DogBrain dog => dog != null && dog.isActiveAndEnabled && dog.IsAcornStunned,
                _ => false
            };
            if (visual.Root.gameObject.activeSelf != stunned) visual.Root.gameObject.SetActive(stunned);
            if (!stunned) continue;
            visual.Elapsed += dt;
            visual.Root.position = visual.Target.ThreatAnchor + Vector3.up * 0.04f;
            for (int i = 0; i < visual.Stars.Length; i++)
            {
                float angle = visual.Elapsed * 5.4f + i * Mathf.PI * 2f / visual.Stars.Length;
                Transform star = visual.Stars[i];
                star.localPosition = new Vector3(Mathf.Cos(angle) * 0.31f, Mathf.Sin(angle * 1.5f) * 0.055f,
                    Mathf.Sin(angle) * 0.26f);
                star.rotation = view.transform.rotation * Quaternion.Euler(0f, 0f, angle * 31f);
                star.localScale = Vector3.one * (0.119f + Mathf.Sin(angle * 1.6f) * 0.033f);
            }
        }
    }

    private Renderer CreateNutPart(string partName, Vector3 position, Vector3 scale, Material material)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        part.name = partName;
        part.transform.SetParent(shot, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return renderer;
    }

    private Material MakeMaterial(Shader shader, Color color)
    {
        var material = new Material(shader);
        material.color = color;
        materials.Add(material);
        return material;
    }

    private static Transform Child(string label, Transform parent)
    {
        var node = new GameObject(label).transform;
        node.SetParent(parent, false);
        return node;
    }

    private static Mesh CreateStarMesh()
    {
        var points = new Vector3[11];
        var triangles = new int[30];
        for (int i = 0; i < 10; i++)
        {
            float angle = Mathf.PI * (0.5f + i / 5f);
            float width = i % 2 == 0 ? 1f : 0.44f;
            points[i + 1] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * width;
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = (i + 1) % 10 + 1;
            triangles[i * 3 + 2] = i + 1;
        }
        var mesh = new Mesh { name = "Acorn Dizzy Star" };
        mesh.vertices = points;
        mesh.triangles = triangles;
        var colors = new Color[points.Length];
        for (int i = 0; i < colors.Length; i++) colors[i] = i == 0 ? Color.white : Gold;
        mesh.colors = colors;
        mesh.RecalculateBounds();
        return mesh;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySfx(clip, volume);
        else if (audioFallback != null) audioFallback.PlayOneShot(clip, volume);
    }

    private static AudioClip MakeClip(string label, float duration, float start, float end, float noise, bool chime = false)
    {
        const int rate = 24000;
        var samples = new float[Mathf.CeilToInt(duration * rate)];
        var rng = new System.Random(3221);
        float phase = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)rate;
            float lifetime = t / duration;
            float attack = Mathf.Clamp01(t * 390f);
            float ring = Mathf.Exp(-4.7f * lifetime) * (1f - lifetime) * attack;
            phase += Mathf.Lerp(start, end, Mathf.Sqrt(lifetime)) * Mathf.PI * 2f / rate;
            float layer = Mathf.Sin(phase * (chime ? 1.51f : 2.03f)) * (chime ? 0.33f : 0.22f);
            float transient = ((float)rng.NextDouble() * 2f - 1f) * noise * Mathf.Exp(-19f * lifetime);
            samples[i] = ring * (Mathf.Sin(phase) * 0.64f + layer + transient);
        }
        var clip = AudioClip.Create(label, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    internal void Dispose()
    {
        if (Root != null) Object.Destroy(Root.gameObject);
        foreach (var material in materials) Object.Destroy(material);
        Object.Destroy(starMesh);
        Object.Destroy(launchClip);
        Object.Destroy(impactClip);
        Object.Destroy(stunClip);
        Object.Destroy(dryClip);
    }
}
