using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Makes the squirrel's own noise readable without cluttering the screen:
//  - Each sound sends a small, soft ripple out from the squirrel's feet. Its colour says how the resident would
//    take it with nothing in between: white = ignores it, yellow = comes to check, red = comes running; louder
//    sounds ripple a little wider and get a second, delayed ripple.
//  - A small meter shows how loud the last sound was *for the resident* (after distance and walls), with the
//    "comes to check" and "comes running" marks.
// Lives on the ThreatHud object (created when a resident registers) and uses its canvas.
[DisallowMultipleComponent, RequireComponent(typeof(ThreatHud))]
public sealed class NoiseFeedback : MonoBehaviour
{
    [Header("Ripples")]
    [SerializeField] private Color quietColor = new Color(1f, 1f, 1f, 0.28f);
    [SerializeField] private Color checkColor = new Color(1f, 0.84f, 0.4f, 0.45f);
    [SerializeField] private Color runColor = new Color(1f, 0.42f, 0.32f, 0.5f);
    [SerializeField, Min(0.1f), Tooltip("Seconds a ripple takes to spread and fade away.")]
    private float rippleTime = 0.9f;
    [SerializeField, Min(0.005f), Tooltip("Width of the feathered ripple band (its edges fade out).")]
    private float ringWidth = 0.05f;
    [SerializeField, Range(0f, 1f), Tooltip("Footstep ripples are drawn at this opacity (they are frequent).")]
    private float footstepOpacity = 0.45f;
    [SerializeField, Min(0.05f)] private float quietRippleRadius = 0.25f;
    [SerializeField, Min(0.05f)] private float loudRippleRadius = 0.5f;
    [SerializeField, Min(0f), Tooltip("Delay of the second ripple for sounds that bring him over.")]
    private float echoDelay = 0.16f;

    [Header("Meter")]
    [SerializeField] private bool showMeter = true;
    [SerializeField] private Vector2 meterPosition = new Vector2(40f, 150f); // from bottom-left at 1080p
    [SerializeField] private Vector2 meterSize = new Vector2(280f, 14f);
    [SerializeField, Min(0f)] private float meterHold = 0.7f;
    [SerializeField, Min(0.1f)] private float meterFallPerSecond = 3f;

    private const int Segments = 72;
    private const int PoolSize = 18;

    private sealed class Ring
    {
        public LineRenderer Line;
        public Vector3 Center;
        public float Radius;
        public Color Color;
        public float StartedAt;
        public bool Busy;
    }

    private readonly List<Ring> rings = new List<Ring>();
    private Material ringMaterial;
    private NpcBrain resident;
    private Transform ringRoot;

    private RectTransform meterRoot;
    private Image meterFill;
    private RectTransform checkMark, runMark;
    private Text meterLabel;
    private float meterValue;
    private float meterHeldUntil;

    public int RingsSpawned { get; private set; }
    public float LastRingRadius { get; private set; }
    public float MeterValue => meterValue;

    private void Awake()
    {
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        ringMaterial = new Material(shader) { name = "NoiseRing", mainTexture = MakeFeather() };
        ringRoot = new GameObject("NoiseRings").transform;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(ringRoot.gameObject, gameObject.scene);
        for (int i = 0; i < PoolSize; i++) rings.Add(NewRing(i));
        if (showMeter) BuildMeter();
    }

    private void OnEnable() => NoiseBus.OnNoise += OnNoise;
    private void OnDisable() => NoiseBus.OnNoise -= OnNoise;

    private void OnDestroy()
    {
        if (ringMaterial != null)
        {
            if (ringMaterial.mainTexture != null) Destroy(ringMaterial.mainTexture);
            Destroy(ringMaterial);
        }
        if (ringRoot != null) Destroy(ringRoot.gameObject);
    }

    private Ring NewRing(int index)
    {
        var go = new GameObject("Ring " + index);
        go.transform.SetParent(ringRoot, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = Segments;
        line.sharedMaterial = ringMaterial;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lie flat on the floor
        line.numCapVertices = 0;
        line.textureMode = LineTextureMode.Stretch;
        line.enabled = false;
        return new Ring { Line = line };
    }

    private void OnNoise(NoiseEvent e)
    {
        if (e.Source == null || e.Loudness <= 0f) return;
        if (resident == null) resident = FindFirstObjectByType<NpcBrain>();
        if (resident == null) return;

        if (e.Source.GetComponent<PlayerController>() == null) return; // only the squirrel's own sounds

        // How he would take it with nothing in between, decides the colour and size of the ripple.
        float check = resident.HearingThreshold, run = resident.RunThreshold;
        float opacity = e.Kind == "Footstep" ? footstepOpacity : 1f;
        var color = e.Loudness >= run ? runColor : e.Loudness >= check ? checkColor : quietColor;
        float strength = Mathf.Clamp01(Mathf.InverseLerp(0f, run * 1.5f, e.Loudness));
        float radius = Mathf.Lerp(quietRippleRadius, loudRippleRadius, Mathf.Sqrt(strength));
        Spawn(e.Position, radius, color, opacity, 0f);
        if (e.Loudness >= check && e.Kind != "Footstep")
            Spawn(e.Position, radius * 1.2f, color, opacity * 0.55f, echoDelay);

        // NpcBrain subscribed to NoiseBus earlier, so LastPerceived already holds what he heard of this one.
        float heard = resident.LastPerceived;
        if (heard >= meterValue || Time.unscaledTime >= meterHeldUntil)
        {
            meterValue = Mathf.Max(meterValue, heard);
            meterHeldUntil = Time.unscaledTime + meterHold;
        }
    }

    private void Spawn(Vector3 position, float radius, Color color, float opacity, float delay)
    {
        Ring ring = null;
        foreach (var r in rings) if (!r.Busy) { ring = r; break; }
        if (ring == null)
        {
            // Reuse the oldest one.
            ring = rings[0];
            foreach (var r in rings) if (r.StartedAt < ring.StartedAt) ring = r;
        }
        ring.Busy = true;
        ring.Center = FloorUnder(position) + Vector3.up * 0.03f;
        ring.Radius = radius;
        ring.Color = new Color(color.r, color.g, color.b, color.a * opacity);
        ring.StartedAt = Time.time + delay;
        ring.Line.enabled = false; // shown from its first drawn frame
        RingsSpawned++;
        LastRingRadius = radius;
    }

    // Across the band (v) the alpha rises and falls in a soft bell, so the ripple has no hard edge.
    private static Texture2D MakeFeather()
    {
        const int height = 32;
        var texture = new Texture2D(2, height, TextureFormat.RGBA32, false) { name = "RippleFeather" };
        var pixels = new Color32[2 * height];
        for (int y = 0; y < height; y++)
        {
            float v = (y + 0.5f) / height * 2f - 1f;           // -1..1 across the band
            float a = Mathf.Pow(Mathf.Clamp01(1f - v * v), 2.2f); // bell, 0 at both edges
            var c = new Color32(255, 255, 255, (byte)(a * 255f));
            pixels[y * 2] = pixels[y * 2 + 1] = c;
        }
        texture.SetPixels32(pixels);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        texture.Apply(false, true);
        return texture;
    }

    private static Vector3 FloorUnder(Vector3 point)
    {
        return Physics.Raycast(point + Vector3.up * 0.3f, Vector3.down, out var hit, 1.5f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : point;
    }

    private void LateUpdate()
    {
        float now = Time.time;
        foreach (var ring in rings)
        {
            if (!ring.Busy) continue;
            float age = now - ring.StartedAt;
            if (age < 0f) continue; // a delayed echo that has not started yet
            if (age >= rippleTime)
            {
                ring.Busy = false;
                ring.Line.enabled = false;
                continue;
            }
            ring.Line.enabled = true;
            Draw(ring, age / rippleTime);
        }
        UpdateMeter();
    }

    // t: 0..1 over the ripple's life. Spreads fast then glides to a stop (ease-out), fades in over the first moment
    // and out along a smooth curve, and thins as it spreads: no hard edges anywhere.
    private void Draw(Ring ring, float t)
    {
        float spread = 1f - Mathf.Pow(1f - t, 3f);
        float radius = Mathf.Max(0.02f, ring.Radius * Mathf.Lerp(0.15f, 1f, spread));
        float fadeIn = Mathf.SmoothStep(0f, 1f, t / 0.12f);
        float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, t);
        var color = new Color(ring.Color.r, ring.Color.g, ring.Color.b, ring.Color.a * fadeIn * fadeOut);
        ring.Line.startColor = ring.Line.endColor = color;
        float width = ringWidth * Mathf.Lerp(1.3f, 0.6f, spread);
        ring.Line.startWidth = ring.Line.endWidth = width;
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            ring.Line.SetPosition(i, ring.Center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
    }

    // ---------------------------------------------------------------- meter
    private void BuildMeter()
    {
        var canvas = GetComponent<Canvas>();
        if (canvas == null) return;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        meterRoot = NewRect("NoiseMeter", transform, meterSize);
        meterRoot.anchorMin = meterRoot.anchorMax = Vector2.zero;
        meterRoot.pivot = Vector2.zero;
        meterRoot.anchoredPosition = meterPosition;
        var back = meterRoot.gameObject.AddComponent<Image>();
        back.color = new Color(0f, 0f, 0f, 0.55f);
        back.raycastTarget = false;

        var fillRect = NewRect("Fill", meterRoot, meterSize);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.sizeDelta = new Vector2(0f, 0f);
        meterFill = fillRect.gameObject.AddComponent<Image>();
        meterFill.raycastTarget = false;

        checkMark = Mark("Check", checkColor);
        runMark = Mark("Run", runColor);

        var labelRect = NewRect("Label", meterRoot, new Vector2(meterSize.x, 22f));
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, 0f);
        labelRect.anchoredPosition = new Vector2(0f, 4f);
        meterLabel = labelRect.gameObject.AddComponent<Text>();
        meterLabel.font = font;
        meterLabel.fontSize = 16;
        meterLabel.fontStyle = FontStyle.Bold;
        meterLabel.alignment = TextAnchor.LowerLeft;
        meterLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        meterLabel.raycastTarget = false;
        meterLabel.color = Color.white;
        var outline = labelRect.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
    }

    private RectTransform Mark(string name, Color color)
    {
        var rect = NewRect(name, meterRoot, new Vector2(3f, meterSize.y + 8f));
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(color.r, color.g, color.b, 1f);
        image.raycastTarget = false;
        return rect;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
    }

    private void UpdateMeter()
    {
        if (meterRoot == null) return;
        if (resident == null) resident = FindFirstObjectByType<NpcBrain>();
        meterRoot.gameObject.SetActive(resident != null);
        if (resident == null) return;
        if (Time.unscaledTime >= meterHeldUntil)
            meterValue = Mathf.MoveTowards(meterValue, 0f, meterFallPerSecond * Time.unscaledDeltaTime);

        float check = resident.HearingThreshold, run = resident.RunThreshold;
        float scaleMax = run * 1.25f;
        float t = Mathf.Clamp01(meterValue / scaleMax);
        meterFill.rectTransform.sizeDelta = new Vector2(meterSize.x * t, 0f);
        meterFill.color = meterValue >= run ? runColor : meterValue >= check ? checkColor : new Color(1f, 1f, 1f, 0.85f);
        checkMark.anchoredPosition = new Vector2(meterSize.x * check / scaleMax, 0f);
        runMark.anchoredPosition = new Vector2(meterSize.x * run / scaleMax, 0f);
        meterLabel.text = resident.IsSleeping ? "집주인에게 들린 소리 (자는 중)" : "집주인에게 들린 소리";
    }
}
