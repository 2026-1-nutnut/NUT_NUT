using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Day / night look of the raid house: sun or moon, ambient light, fog, background and the post-processing volume.
// At night the house is dark except for a few lamps left on; when a resident wakes up the lights on his floor come
// on, and when he starts searching every light in the house does (Hello Neighbor style). By day the lamps stay off.
// The raid starts at night; the debug panel (RaidMediaDebug) can switch modes.
[DisallowMultipleComponent]
public sealed class RaidLighting : MonoBehaviour
{
    public enum Mode { Day, Night }

    [Serializable]
    public struct Preset
    {
        public Color sunColor;
        [Min(0f)] public float sunIntensity;
        public Vector3 sunEuler;
        public LightShadows sunShadows;
        [Range(0f, 1f)] public float sunShadowStrength;
        public bool skyboxAmbient;
        public Color ambientSky;
        public Color ambientEquator;
        public Color ambientGround;
        public bool fog;
        public Color fogColor;
        [Min(0f)] public float fogDensity;
        public bool skyboxBackground;
        public Color backgroundColor;
        [Min(0f)] public float reflectionIntensity;
    }

    [Serializable]
    public sealed class HouseLight
    {
        public Light light;
        [Tooltip("1 or 2; 0 = whole house (counts on both floors).")]
        public int floor = 1;
        [Tooltip("Left on (dimmed) while everyone sleeps.")]
        public bool nightLight;
        [HideInInspector] public float fullIntensity;
    }

    [SerializeField] private Mode startMode = Mode.Night;
    [SerializeField] private Light sun;
    [SerializeField] private Volume dayVolume;
    [SerializeField] private Volume nightVolume;
    [SerializeField] private Material daySkybox;
    [SerializeField] private Preset day = new Preset
    {
        sunColor = new Color(1f, 0.94f, 0.82f), sunIntensity = 1.3f, sunEuler = new Vector3(50f, 330f, 0f),
        sunShadows = LightShadows.Soft, sunShadowStrength = 0.85f, skyboxAmbient = true,
        ambientSky = new Color(0.55f, 0.62f, 0.72f), ambientEquator = new Color(0.45f, 0.45f, 0.42f),
        ambientGround = new Color(0.2f, 0.18f, 0.15f), fog = false, fogColor = new Color(0.75f, 0.8f, 0.85f),
        fogDensity = 0.004f, skyboxBackground = true, backgroundColor = new Color(0.55f, 0.7f, 0.9f),
        reflectionIntensity = 1f,
    };
    [SerializeField] private Preset night = new Preset
    {
        sunColor = new Color(0.55f, 0.66f, 1f), sunIntensity = 0.5f, sunEuler = new Vector3(38f, 215f, 0f),
        sunShadows = LightShadows.Soft, sunShadowStrength = 0.9f, skyboxAmbient = false,
        ambientSky = new Color(0.2f, 0.25f, 0.4f), ambientEquator = new Color(0.13f, 0.15f, 0.24f),
        ambientGround = new Color(0.06f, 0.06f, 0.08f), fog = true, fogColor = new Color(0.03f, 0.045f, 0.08f),
        fogDensity = 0.02f, skyboxBackground = false, backgroundColor = new Color(0.02f, 0.03f, 0.06f),
        reflectionIntensity = 0.25f,
    };

    [Header("House lights")]
    [SerializeField] private List<HouseLight> houseLights = new List<HouseLight>();
    [SerializeField, Range(0f, 1f), Tooltip("Night lights left on are this bright while everyone sleeps.")]
    private float nightLightLevel = 0.75f;
    [SerializeField, Min(0.01f), Tooltip("Seconds to brighten from the resting level to full intensity.")]
    private float switchOnTime = 0.35f;

    public static RaidLighting Current { get; private set; }
    public static event Action<Mode> ModeChanged;

    public Mode CurrentMode { get; private set; }
    public IReadOnlyList<HouseLight> HouseLights => houseLights;
    public int LitFloors => floorsLit;  // bit 1 = floor 1, bit 2 = floor 2
    public bool AllLit => allLit;

    private Camera cachedCamera;
    private int floorsLit;
    private bool allLit;
    private readonly Dictionary<Light, float> targetLevel = new Dictionary<Light, float>();
    private readonly List<NpcBrain> watched = new List<NpcBrain>();

    private void Awake()
    {
        Current = this;
        foreach (var h in houseLights)
            if (h.light != null) h.fullIntensity = h.light.intensity;
    }

    private void OnEnable() => Current = this;

    private void OnDisable()
    {
        foreach (var npc in watched) if (npc != null) npc.OnAlertLevelChanged -= OnAlertChanged;
        watched.Clear();
        if (Current == this) Current = null;
    }

    private void Start()
    {
        foreach (var npc in FindObjectsByType<NpcBrain>(FindObjectsSortMode.None))
        {
            npc.OnAlertLevelChanged += OnAlertChanged;
            watched.Add(npc);
        }
        Apply(startMode, true);
        // A resident who starts the raid awake already has his lights on.
        foreach (var npc in watched) OnAlertChanged(npc, npc.AlertLevel);
    }

    public void SetMode(Mode mode) => Apply(mode, false);
    public void Toggle() => Apply(CurrentMode == Mode.Day ? Mode.Night : Mode.Day, false);

    private void Apply(Mode mode, bool force)
    {
        if (!force && mode == CurrentMode) return;
        CurrentMode = mode;
        var p = mode == Mode.Day ? day : night;
        if (sun != null)
        {
            sun.color = p.sunColor;
            sun.intensity = p.sunIntensity;
            sun.transform.rotation = Quaternion.Euler(p.sunEuler);
            sun.shadows = p.sunShadows;
            sun.shadowStrength = p.sunShadowStrength;
            RenderSettings.sun = sun;
        }
        RenderSettings.skybox = p.skyboxBackground || p.skyboxAmbient ? daySkybox : null;
        RenderSettings.ambientMode = p.skyboxAmbient && daySkybox != null ? AmbientMode.Skybox : AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = p.ambientSky;
        RenderSettings.ambientEquatorColor = p.ambientEquator;
        RenderSettings.ambientGroundColor = p.ambientGround;
        RenderSettings.fog = p.fog;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = p.fogColor;
        RenderSettings.fogDensity = p.fogDensity;
        RenderSettings.reflectionIntensity = p.reflectionIntensity;
        var camera = MainCamera();
        if (camera != null)
        {
            camera.clearFlags = p.skyboxBackground && daySkybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = p.backgroundColor;
        }
        if (dayVolume != null) dayVolume.weight = mode == Mode.Day ? 1f : 0f;
        if (nightVolume != null) nightVolume.weight = mode == Mode.Night ? 1f : 0f;
        DynamicGI.UpdateEnvironment();
        RefreshLightTargets(instant: true);
        ModeChanged?.Invoke(mode);
    }

    private Camera MainCamera()
    {
        if (cachedCamera == null) cachedCamera = Camera.main;
        return cachedCamera;
    }

    private void OnAlertChanged(NpcBrain npc, NpcAlertLevel level)
    {
        if (npc == null) return;
        if (level >= NpcAlertLevel.Searching) allLit = true;
        else if (level >= NpcAlertLevel.Awake)
        {
            var room = HouseNavigation.Current != null ? HouseNavigation.Current.RoomAt(npc.transform.position) : null;
            int floor = room != null ? room.Floor : npc.transform.position.y > 1.5f ? 2 : 1;
            floorsLit |= 1 << floor;
        }
        RefreshLightTargets(instant: false);
    }

    // Lights on a floor also come on once the resident walks onto it while awake.
    private void LateUpdate()
    {
        if (CurrentMode == Mode.Night && !allLit && HouseNavigation.Current != null)
        {
            foreach (var npc in watched)
            {
                if (npc == null || npc.AlertLevel < NpcAlertLevel.Awake) continue;
                var room = HouseNavigation.Current.RoomAt(npc.transform.position);
                if (room == null || (floorsLit & (1 << room.Floor)) != 0) continue;
                floorsLit |= 1 << room.Floor;
                RefreshLightTargets(instant: false);
            }
        }

        // A long frame should not turn the lighting transition into a flash.
        float step = Mathf.Min(Time.deltaTime, 0.05f) / switchOnTime;
        foreach (var h in houseLights)
        {
            if (h.light == null || !targetLevel.TryGetValue(h.light, out float target)) continue;
            float current = h.fullIntensity > 0f ? h.light.intensity / h.fullIntensity : 0f;
            if (Mathf.Approximately(current, target)) continue;
            float alertRange = h.nightLight ? 1f - nightLightLevel : 1f;
            float next = Mathf.MoveTowards(current, target, alertRange * step);
            h.light.intensity = h.fullIntensity * next;
            h.light.enabled = h.light.intensity > 0.001f;
        }
    }

    private void RefreshLightTargets(bool instant)
    {
        foreach (var h in houseLights)
        {
            if (h.light == null) continue;
            float target = 0f;
            if (CurrentMode == Mode.Night)
            {
                bool floorOn = allLit || h.floor == 0 || (floorsLit & (1 << h.floor)) != 0;
                target = floorOn ? 1f : h.nightLight ? nightLightLevel : 0f;
            }
            targetLevel[h.light] = target;
            if (instant || target < 0.001f)
            {
                h.light.intensity = h.fullIntensity * target;
                h.light.enabled = target > 0.001f;
            }
        }
    }

    public void Register(Light light, int floor, bool nightLight)
    {
        houseLights.Add(new HouseLight { light = light, floor = floor, nightLight = nightLight });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null;
        ModeChanged = null;
    }
}
