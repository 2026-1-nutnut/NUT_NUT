using UnityEngine;
using UnityEngine.UI;

// The weight of being grabbed (Little Nightmares style chase beats), driven by NpcBrain.GrabMomentRaised:
//  - Windup: a red circle closes in on the spot he is reaching for (time to jump away).
//  - Caught: a short hit-stop, a camera kick and a red flash at the screen edges.
//  - Thrown: a smaller camera kick.
//  - Near miss: a brief slow motion so the escape registers.
// Lives on the ThreatHud object and uses its canvas. Runs after the camera so the shake is not overwritten.
[DefaultExecutionOrder(1000), DisallowMultipleComponent, RequireComponent(typeof(ThreatHud))]
public sealed class GrabFeedback : MonoBehaviour
{
    [Header("Windup warning")]
    [SerializeField] private Color warningColor = new Color(1f, 0.22f, 0.15f, 0.95f);
    [SerializeField, Min(0.05f)] private float warningStartRadius = 1.1f;
    [SerializeField, Min(0.01f)] private float warningEndRadius = 0.25f;
    [SerializeField, Min(0.005f)] private float warningWidth = 0.035f;

    [Header("Caught")]
    [SerializeField, Min(0f), Tooltip("Real seconds the game nearly stops when he catches the squirrel.")]
    private float hitStopDuration = 0.1f;
    [SerializeField, Range(0f, 1f)] private float hitStopTimeScale = 0.05f;
    [SerializeField, Min(0f)] private float caughtShake = 0.18f;
    [SerializeField, Min(0f)] private float thrownShake = 0.1f;
    [SerializeField, Min(0.05f)] private float shakeDuration = 0.35f;
    [SerializeField] private Color flashColor = new Color(0.85f, 0.05f, 0.02f, 0.65f);
    [SerializeField, Min(0.05f)] private float flashDuration = 0.6f;

    [Header("Near miss")]
    [SerializeField, Min(0f), Tooltip("Real seconds of slow motion after a near miss.")]
    private float nearMissSlowDuration = 0.3f;
    [SerializeField, Range(0.05f, 1f)] private float nearMissTimeScale = 0.35f;

    [Header("Giant footsteps")]
    [SerializeField, Min(0f), Tooltip("Camera shake per resident footstep right next to the squirrel.")]
    private float footstepShake = 0.025f;
    [SerializeField, Min(0.1f), Tooltip("Footsteps further than this from the squirrel do not shake the camera.")]
    private float footstepShakeRadius = 3f;

    private const int Segments = 48;
    private Transform squirrel;

    private LineRenderer warning;
    private Material lineMaterial;
    private NpcBrain warningOwner;
    private Vector3 warningCenter;
    private float warningStartedAt = float.NegativeInfinity;
    private float warningDuration = 0.4f;

    private float shakeStrength;
    private float shakeStartedAt = float.NegativeInfinity;

    private Image flash;
    private float flashStartedAt = float.NegativeInfinity;

    private float slowUntil = float.NegativeInfinity; // unscaled time
    private float appliedTimeScale = -1f;
    private float restoreTimeScale = 1f;

    public int MomentsSeen { get; private set; }
    public NpcBrain.GrabMoment LastMoment { get; private set; }

    private void Awake()
    {
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        lineMaterial = new Material(shader) { name = "GrabWarning" };
        var go = new GameObject("GrabWarning");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        warning = go.AddComponent<LineRenderer>();
        warning.useWorldSpace = true;
        warning.loop = true;
        warning.positionCount = Segments;
        warning.alignment = LineAlignment.TransformZ;
        warning.sharedMaterial = lineMaterial;
        warning.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        warning.receiveShadows = false;
        warning.enabled = false;
        BuildFlash();
    }

    private void OnEnable()
    {
        NpcBrain.GrabMomentRaised += OnGrab;
        NpcFootsteps.Stepped += OnResidentStep;
    }

    private void OnDisable()
    {
        NpcBrain.GrabMomentRaised -= OnGrab;
        NpcFootsteps.Stepped -= OnResidentStep;
        EndSlow();
    }

    public int GiantStepsFelt { get; private set; }

    // The house shakes a little when a person walks right past a squirrel-sized camera.
    private void OnResidentStep(Vector3 position, float strength)
    {
        if (footstepShake <= 0f) return;
        if (squirrel == null)
        {
            var player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
            squirrel = player.transform;
        }
        float distance = Vector3.Distance(position, squirrel.position);
        if (distance >= footstepShakeRadius || Mathf.Abs(position.y - squirrel.position.y) > 1.5f) return;
        GiantStepsFelt++;
        Shake(footstepShake * strength * (1f - distance / footstepShakeRadius));
    }

    private void OnDestroy()
    {
        if (lineMaterial != null) Destroy(lineMaterial);
        if (warning != null) Destroy(warning.gameObject);
    }

    private void BuildFlash()
    {
        var rect = (RectTransform)new GameObject("CaughtFlash", typeof(RectTransform)).transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.SetAsFirstSibling(); // under the icons
        flash = rect.gameObject.AddComponent<Image>();
        flash.sprite = MakeVignette();
        flash.raycastTarget = false;
        flash.color = Color.clear;
    }

    private void OnGrab(NpcBrain npc, NpcBrain.GrabMoment moment, Vector3 point)
    {
        MomentsSeen++;
        LastMoment = moment;
        switch (moment)
        {
            case NpcBrain.GrabMoment.Windup:
                warningOwner = npc;
                warningCenter = FloorUnder(point);
                warningStartedAt = Time.time;
                warningDuration = Mathf.Max(0.05f, npc.GrabWindupTime);
                warning.enabled = true;
                break;
            case NpcBrain.GrabMoment.Caught:
                warning.enabled = false;
                Shake(caughtShake);
                flashStartedAt = Time.unscaledTime;
                Slow(hitStopTimeScale, hitStopDuration);
                break;
            case NpcBrain.GrabMoment.Thrown:
                Shake(thrownShake);
                break;
            case NpcBrain.GrabMoment.NearMiss:
                warning.enabled = false;
                Slow(nearMissTimeScale, nearMissSlowDuration);
                break;
            case NpcBrain.GrabMoment.Missed:
                warning.enabled = false;
                break;
        }
    }

    private void Shake(float strength)
    {
        if (strength <= 0f) return;
        shakeStrength = Mathf.Max(strength, CurrentShake());
        shakeStartedAt = Time.unscaledTime;
    }

    private float CurrentShake()
    {
        float t = (Time.unscaledTime - shakeStartedAt) / shakeDuration;
        return t >= 1f ? 0f : shakeStrength * (1f - t) * (1f - t);
    }

    private void Slow(float scale, float duration)
    {
        if (duration <= 0f || Time.timeScale <= 0f) return; // paused (settings) or already stopped: leave it
        RaidAcornShotCamera.Interrupt();
        if (appliedTimeScale < 0f) restoreTimeScale = Time.timeScale;
        appliedTimeScale = Mathf.Min(scale, appliedTimeScale < 0f ? 1f : appliedTimeScale);
        Time.timeScale = appliedTimeScale;
        slowUntil = Mathf.Max(slowUntil, Time.unscaledTime + duration);
    }

    private void EndSlow()
    {
        if (appliedTimeScale < 0f) return;
        // Only restore if nobody else (pause menu) changed the time scale meanwhile.
        if (Mathf.Approximately(Time.timeScale, appliedTimeScale)) Time.timeScale = restoreTimeScale;
        appliedTimeScale = -1f;
    }

    private void Update()
    {
        if (appliedTimeScale >= 0f && Time.unscaledTime >= slowUntil) EndSlow();
    }

    private void LateUpdate()
    {
        UpdateWarning();
        UpdateFlash();
        float shake = CurrentShake();
        var camera = Camera.main;
        if (shake > 0f && camera != null && !RaidAcornShotCamera.IsActive)
        {
            float t = Time.unscaledTime * 55f;
            var offset = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * 2f * shake;
            camera.transform.position += camera.transform.rotation * offset;
        }
    }

    private void UpdateWarning()
    {
        if (!warning.enabled) return;
        float t = (Time.time - warningStartedAt) / warningDuration;
        bool ownerStillGrabbing = warningOwner != null && warningOwner.isActiveAndEnabled;
        if (t >= 1.15f || !ownerStillGrabbing) { warning.enabled = false; return; }
        float k = Mathf.Clamp01(t);
        float radius = Mathf.Lerp(warningStartRadius, warningEndRadius, k * k);
        float alpha = warningColor.a * Mathf.Clamp01(t * 4f) * (t > 1f ? 1f - (t - 1f) / 0.15f : 1f);
        var color = new Color(warningColor.r, warningColor.g, warningColor.b, alpha);
        warning.startColor = warning.endColor = color;
        warning.startWidth = warning.endWidth = warningWidth * Mathf.Lerp(1f, 1.8f, k);
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            warning.SetPosition(i, warningCenter + new Vector3(Mathf.Cos(a) * radius, 0.03f, Mathf.Sin(a) * radius));
        }
    }

    private void UpdateFlash()
    {
        float t = (Time.unscaledTime - flashStartedAt) / flashDuration;
        if (t >= 1f || t < 0f)
        {
            if (flash.color.a > 0f) flash.color = Color.clear;
            return;
        }
        float a = flashColor.a * (1f - t) * (1f - t);
        flash.color = new Color(flashColor.r, flashColor.g, flashColor.b, a);
    }

    private static Vector3 FloorUnder(Vector3 point)
    {
        return Physics.Raycast(point + Vector3.up * 0.2f, Vector3.down, out var hit, 3f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point : point;
    }

    // Transparent centre, solid edges.
    private static Sprite MakeVignette()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "CaughtVignette" };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.4142f;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        texture.SetPixels32(pixels);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
