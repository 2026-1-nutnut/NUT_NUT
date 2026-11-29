using System.Collections.Generic;
using UnityEngine;

public sealed class PlacedInteriorItem : MonoBehaviour
{
    private const float JackDuration = 3f;
    private const float JackRadius = 3f;
    private static readonly List<PlacedInteriorItem> RaidJacks = new();
    private static readonly Color[] MirrorColors =
    {
        new Color(.35f, .92f, 1f), new Color(1f, .36f, .8f), new Color(.65f, .51f, 1f),
        new Color(.98f, .85f, .48f), new Color(.46f, 1f, .74f), new Color(.78f, .9f, 1f)
    };

    private readonly List<Transform> clown = new();
    private Transform lid;
    private Vector3 lidOpenPosition;
    private Quaternion lidOpenRotation;
    private Vector3[] clownPositions;
    private NpcBrain[] residents;
    private readonly HashSet<NpcBrain> distracted = new();
    private AudioSource jackSound;
    private AudioClip jackTune;
    private bool jackArmed = true;
    private float jackStarted = float.NegativeInfinity;
    private Transform mirrorRotor;
    private LineRenderer[] beams;
    private Material beamMaterial;
    private Light sparkle;

    internal static void Configure(WorldItem item, bool inRaid)
    {
        switch (item.Item.id)
        {
            case "jukebox":
            case "turntable":
                item.gameObject.AddComponent<InteriorMusicPlayer>().Initialize(item, item.Item.id == "turntable");
                break;
            case "jack_in_the_box":
                var jack = item.GetComponent<PlacedInteriorItem>() ?? item.gameObject.AddComponent<PlacedInteriorItem>();
                jack.PrepareJack(inRaid);
                break;
            case "mirror_ball":
                item.gameObject.AddComponent<PlacedInteriorItem>().PrepareMirror();
                break;
        }
    }

    private void Awake()
    {
        if (GetComponent<WorldItem>()?.Item?.id == "jack_in_the_box") PrepareJack(false);
    }

    private void PrepareJack(bool inRaid)
    {
        if (lid == null)
        {
            var model = transform.Find("Model_TEMP");
            lid = model != null ? model.Find("Open lid") : null;
            if (lid == null) return;
            lidOpenPosition = lid.localPosition;
            lidOpenRotation = lid.localRotation;
            foreach (Transform child in model)
                if (child.name.StartsWith("Toy eye") || child.name.StartsWith("Rosy cheek") ||
                    child.name is "Round nose" or "Wooden toy face" or "Party hat" or "Hat pompom" or "Bouncy spring")
                    clown.Add(child);
            clownPositions = new Vector3[clown.Count];
            for (int i = 0; i < clown.Count; i++) clownPositions[i] = clown[i].localPosition;
            SetJackPose(0f);
        }
        if (!inRaid || jackSound != null) return;
        residents = FindObjectsByType<NpcBrain>(FindObjectsSortMode.None);
        jackSound = gameObject.AddComponent<AudioSource>();
        jackSound.playOnAwake = false;
        jackSound.spatialBlend = 1f;
        jackSound.minDistance = 1f;
        jackSound.maxDistance = 15f;
        jackSound.rolloffMode = AudioRolloffMode.Linear;
        jackSound.volume = .65f;
        SettingsAudioGain.Bind(jackSound, SettingsAudioChannel.Sfx);
        if (isActiveAndEnabled) RaidJacks.Add(this);
    }

    private void SetJackPose(float open)
    {
        lid.localPosition = Vector3.Lerp(new Vector3(0f, .72f, 0f), lidOpenPosition, Mathf.Clamp01(open));
        lid.localRotation = Quaternion.Slerp(Quaternion.Euler(90f, 0f, 0f), lidOpenRotation, Mathf.Clamp01(open));
        for (int i = 0; i < clown.Count; i++)
        {
            clown[i].gameObject.SetActive(open > .15f);
            clown[i].localPosition = clownPositions[i] + Vector3.up * ((open - 1f) * .75f);
        }
    }

    private void UpdateJack()
    {
        float elapsed = Time.time - jackStarted;
        if (elapsed < JackDuration)
        {
            float lift = Mathf.Clamp01(elapsed * 8f);
            SetJackPose(lift + Mathf.Sin(elapsed * 24f) * Mathf.Exp(-elapsed * 4f) * lift * .28f);
            return;
        }
        if (distracted.Count > 0)
        {
            distracted.Clear();
            SetJackPose(0f);
        }

        foreach (var resident in residents)
            if (IsWithinJackRadius(resident)) return;
        jackArmed = true;
    }

    private bool IsWithinJackRadius(NpcBrain resident) => resident != null && resident.isActiveAndEnabled &&
        (resident.transform.position - transform.position).sqrMagnitude <= JackRadius * JackRadius;

    private void TriggerJack(NpcBrain resident)
    {
        jackArmed = false;
        distracted.Clear();
        distracted.Add(resident);
        foreach (var other in residents)
            if (IsWithinJackRadius(other)) distracted.Add(other);
        jackStarted = Time.time;
        if (jackTune == null) jackTune = CreateJackTune();
        jackSound.PlayOneShot(jackTune);
    }

    internal static bool TryGetJackDistraction(NpcBrain resident, out Vector3 position)
    {
        PlacedInteriorItem nearest = null;
        float distance = float.PositiveInfinity;
        foreach (var jack in RaidJacks)
        {
            if (Time.time - jack.jackStarted < JackDuration && jack.distracted.Contains(resident))
            {
                position = jack.transform.position;
                return true;
            }
            if (!jack.jackArmed || !jack.IsWithinJackRadius(resident)) continue;
            float candidate = (jack.transform.position - resident.transform.position).sqrMagnitude;
            if (candidate >= distance) continue;
            nearest = jack;
            distance = candidate;
        }
        if (nearest != null)
        {
            nearest.TriggerJack(resident);
            position = nearest.transform.position;
            return true;
        }
        position = default;
        return false;
    }

    private static AudioClip CreateJackTune()
    {
        const int sampleRate = 22050;
        var samples = new float[(int)(sampleRate * JackDuration)];
        int[] notes = { 72, 76, 79, 77, 74, 71, 67, 72, 79, 84, 79, 76, 72, 67, 72 };
        const float beat = .185f;
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)sampleRate;
            int note = (int)(time / beat);
            if (note >= notes.Length) break;
            float t = time - note * beat;
            float frequency = 440f * Mathf.Pow(2f, (notes[note] - 69) / 12f);
            float phase = 2f * Mathf.PI * frequency * t;
            float envelope = Mathf.Clamp01(t * 170f) * Mathf.Exp(-t * 15f) * Mathf.Clamp01((beat - t) * 50f);
            samples[i] = envelope * (.48f * Mathf.Sin(phase) + .22f * Mathf.Sin(phase * 2.07f));
        }
        var clip = AudioClip.Create("Jack-in-the-box tune", samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void PrepareMirror()
    {
        var model = transform.Find("Model_TEMP");
        var mirror = model != null ? model.Find("Mirror ball core") : null;
        if (mirror == null) return;
        mirrorRotor = new GameObject("Rotating mirror facets").transform;
        mirrorRotor.SetParent(model, false);
        mirrorRotor.localPosition = mirror.localPosition;
        for (int i = model.childCount - 1; i >= 0; i--)
        {
            var part = model.GetChild(i);
            if (part == mirror || part.name.StartsWith("Mirror tile")) part.SetParent(mirrorRotor, true);
        }
        var root = new GameObject("Mirror ball reflections").transform;
        root.SetParent(transform, false);
        root.position = mirrorRotor.position;
        sparkle = root.gameObject.AddComponent<Light>();
        sparkle.type = LightType.Point;
        sparkle.range = 5f;
        sparkle.shadows = LightShadows.None;
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) return;
        beamMaterial = new Material(shader);
        beams = new LineRenderer[MirrorColors.Length];
        for (int i = 0; i < beams.Length; i++)
        {
            var entity = new GameObject("Reflected beam");
            entity.transform.SetParent(root, false);
            var line = entity.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.sharedMaterial = beamMaterial;
            line.widthMultiplier = .035f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            beams[i] = line;
        }
    }

    private void Update()
    {
        if (jackSound != null) UpdateJack();
        if (sparkle == null) return;
        float t = Time.time;
        mirrorRotor.Rotate(Vector3.up, 36f * Time.deltaTime, Space.Self);
        sparkle.color = Color.Lerp(MirrorColors[0], MirrorColors[1], .5f + .5f * Mathf.Sin(t * 1.75f));
        sparkle.intensity = 1.7f + .6f * Mathf.Sin(t * 11f);
        if (beams == null) return;
        Vector3 center = sparkle.transform.position;
        for (int i = 0; i < beams.Length; i++)
        {
            float angle = t * .71f + i * 2f * Mathf.PI / beams.Length;
            Vector3 direction = new Vector3(Mathf.Cos(angle), .24f * Mathf.Sin(angle * 2.1f + i), Mathf.Sin(angle)).normalized;
            Vector3 origin = center + direction * .16f;
            Vector3 end = Physics.Raycast(origin, direction, out var hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point : origin + direction * 8f;
            Color color = MirrorColors[i];
            color.a = .22f + .42f * Mathf.Pow(.5f + .5f * Mathf.Sin(t * 9f + i * 1.7f), 2f);
            beams[i].startColor = color;
            color.a *= .65f;
            beams[i].endColor = color;
            beams[i].SetPosition(0, origin);
            beams[i].SetPosition(1, end);
        }
    }

    private void OnEnable()
    {
        if (jackSound != null) RaidJacks.Add(this);
    }

    private void OnDisable()
    {
        RaidJacks.Remove(this);
        if (jackSound == null) return;
        distracted.Clear();
        jackArmed = true;
        jackStarted = float.NegativeInfinity;
        SetJackPose(0f);
    }

    private void OnDestroy()
    {
        if (beamMaterial != null) Destroy(beamMaterial);
        if (jackTune != null) Destroy(jackTune);
    }
}
