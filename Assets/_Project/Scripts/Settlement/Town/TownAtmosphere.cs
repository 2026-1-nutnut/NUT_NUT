using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// All references are local to 03_Settlement. The tutorial can show evening on a
// morning game clock, so follow the actual lighting preset and sky independently.
// Read the rod and the tutorial camera after they finish their LateUpdate.
[DefaultExecutionOrder(1100)]
[DisallowMultipleComponent, RequireComponent(typeof(TownLighting))]
public sealed class TownAtmosphere : MonoBehaviour
{
    [SerializeField] private Camera townCamera;
    [SerializeField] private Light sun;
    [SerializeField] private VolumeProfile morningGrade;
    [SerializeField] private VolumeProfile eveningGrade;
    [SerializeField] private Texture2D lightAtlas;
    [SerializeField] private Texture3D bounce;
    [SerializeField] private Material air;
    [SerializeField] private Material paintedSky;
    [SerializeField] private Material outdoorCoat;
    [SerializeField] private SkinnedMeshRenderer squirrel;
    [SerializeField] private Transform player;
    [SerializeField] private TownFishing fishing;
    [SerializeField] private MeshRenderer glimmers;
    [SerializeField] private MeshRenderer boardNotice;
    private TownInteractable board;
    [SerializeField] private NestRoomController nest;
    [SerializeField] private TownCardHall cardHall;

    private static readonly int Projection = Shader.PropertyToID("_TownLightProjection");
    private static readonly int Bounce = Shader.PropertyToID("_TownBounce");
    private static readonly int Atlas = Shader.PropertyToID("_TownLightAtlas");
    private static readonly int Lighting = Shader.PropertyToID("_TownLightState");
    private static readonly int Float = Shader.PropertyToID("_TownFishingFloat");
    private static readonly int Movement = Shader.PropertyToID("_TownMovement");

    private static readonly int High = Shader.PropertyToID("_TownHigh");
    private static readonly int Reflection = Shader.PropertyToID("_TownRiverDXR");
    private TownRiverReflections reflections;
    private TownRiverWater river;
    private TownLighting lighting;
    private Volume volume;
    private VolumeProfile originalGrade;
    private Material originalCoat;
    private UniversalAdditionalCameraData cameraData;
    private TownLightShaftPass airPass;
    private TownBridgeView bridgeView;
    private Vector4 fishingFloat;
    private bool? outdoor;
    private bool evening;
    private bool approached;
    private bool crossed;
    private float bridgeTime;
    private float pulse;

    // Orthographic light space shared by the offline rasteriser, ground and air.
    // X/Y span the village and its skyline. Z grows toward the sun or moon.
    public static Matrix4x4 LightProjection(Vector3 toLight)
    {
        Vector3 right = Vector3.Cross(toLight, Vector3.up).normalized;
        Vector3 up = Vector3.Cross(toLight, right);
        Vector3 center = new(1, 6, 15);
        Vector4 Row(Vector3 axis) => new(axis.x, axis.y, axis.z, .5f - Vector3.Dot(center, axis));
        var projection = Matrix4x4.identity;
        projection.SetRow(0, Row(right / 160f));
        projection.SetRow(1, Row(up / 80f));
        projection.SetRow(2, Row(toLight / 192f));
        return projection;
    }

    private void OnEnable()
    {
        if (!townCamera || !sun || !lightAtlas || !bounce || !air || !morningGrade || !eveningGrade)
        {
            Debug.LogError("[Settlement] Missing village camera, lighting data or colour grade.", this);
            enabled = false;
            return;
        }

        river = FindFirstObjectByType<TownRiverWater>();
        lighting = GetComponent<TownLighting>();
        cameraData = townCamera.GetUniversalAdditionalCameraData();
        volume = townCamera.GetComponent<Volume>();
        originalGrade = volume ? volume.sharedProfile : null;
        originalCoat = squirrel ? squirrel.sharedMaterial : null;
        airPass = new TownLightShaftPass(air);
        bridgeView = new TownBridgeView(townCamera);
        if (!cardHall) cardHall = FindFirstObjectByType<TownCardHall>();
        RenderPipelineManager.beginCameraRendering += OnCamera;
    }

    private void Start()
    {
        // The quest system spawns its own model on scene load. Keep the seal
        // hidden if no interactable was created, or the tutorial still owns it.
        var target = GameObject.Find("QuestBoard_TEMP");
        if (target && boardNotice && target.scene == gameObject.scene)
        {
            board = target.GetComponent<TownInteractable>();
            boardNotice.transform.position = target.transform.position;
        }
    }

    private void ReleaseReflections()
    {
        if (reflections == null) return;
        Shader.SetGlobalTexture(Reflection, null);
        reflections.Dispose();
        reflections = null;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnCamera;
        ReleaseReflections();
        Shader.SetGlobalFloat(High, 0);
        if (airPass == null) return;
        if (squirrel && squirrel.sharedMaterial == outdoorCoat) squirrel.sharedMaterial = originalCoat;
        if (volume && (volume.sharedProfile == morningGrade || volume.sharedProfile == eveningGrade))
            volume.sharedProfile = originalGrade;
        if (glimmers) glimmers.enabled = false;
        if (boardNotice) boardNotice.enabled = false;
        Shader.SetGlobalVector(Lighting, Vector4.zero);
        Shader.SetGlobalVector(Float, Vector4.zero);
        Shader.SetGlobalVector(Movement, Vector4.zero);
        Shader.SetGlobalMatrix(Projection, Matrix4x4.identity);
        Shader.SetGlobalTexture(Atlas, null);
        Shader.SetGlobalTexture(Bounce, null);
        airPass = null;
        bridgeView = null;
        outdoor = null;
        fishingFloat = default;
    }

    private void LateUpdate()
    {
        if (outdoor != true) return;
        if (fishing && player) bridgeView.Frame(fishing, player.position);
        if (fishing && fishing.TryGetFloatPosition(out var p))
            fishingFloat = new Vector4(p.x, p.z, .7f, 0);
        else
            fishingFloat.z = Mathf.MoveTowards(fishingFloat.z, 0, .7f * Time.deltaTime / .6f);

        // The first approach arms the crossing. Returning from a room or
        // walking along the opposite shore cannot replay it.
        if (!crossed && player && evening && GameManager.Instance && GameManager.Instance.CurrentDay == 1)
        {
            Vector3 foot = player.position;
            if (foot.z < -8f && Mathf.Abs(foot.x - 4) < 3) approached = true;
            if (approached && Mathf.Abs(foot.x - 4) < 2.15f && foot.z > -7.55f && foot.z < -3.5f)
            {
                crossed = true;
                bridgeTime = Time.time;
            }
        }
        pulse = Mathf.MoveTowards(pulse, TownInputLock.IsCameraLocked ? 0 : 1, Time.deltaTime * 4f);
    }

    private void OnCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != townCamera || !cameraData || !lighting) return;
        bool outside = !(nest && nest.IsInsideNest) && !(cardHall && cardHall.IsPlayerInside);
        if (boardNotice)
        {
            bool visible = outside && board && board.isActiveAndEnabled && !TownTutorialDay1.InProgress;
            if (boardNotice.enabled != visible) boardNotice.enabled = visible;
        }
        if (outdoor != outside || evening != lighting.ShowsEvening)
        {
            outdoor = outside;
            evening = lighting.ShowsEvening;
            if (glimmers) glimmers.enabled = outside;
            if (squirrel && outdoorCoat) squirrel.sharedMaterial = outside ? outdoorCoat : originalCoat;
            if (volume)
                volume.sharedProfile = outside ? (evening ? eveningGrade : morningGrade) : originalGrade;
            Shader.SetGlobalMatrix(Projection, LightProjection(-sun.transform.forward));
            Shader.SetGlobalTexture(Atlas, lightAtlas);
            Shader.SetGlobalTexture(Bounce, bounce);
            if (!outside)
            {
                ReleaseReflections();
                Shader.SetGlobalFloat(High, 0);
                fishingFloat = default;
                Shader.SetGlobalVector(Lighting, Vector4.zero);
                Shader.SetGlobalVector(Float, Vector4.zero);
                Shader.SetGlobalVector(Movement, Vector4.zero);
            }
        }
        if (!outside) return;

        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (!pipeline) return;
        bool starry = evening && paintedSky && RenderSettings.skybox == paintedSky;
        float shadowRange = pipeline.supportsMainLightShadows ? pipeline.shadowDistance : 0;
        Shader.SetGlobalVector(Lighting, new Vector4(evening ? 1 : 0, starry ? 1 : 0, shadowRange, 1));
        Shader.SetGlobalVector(Float, fishingFloat);
        float passage = crossed && evening ? Mathf.Min(Time.time - bridgeTime, 10f) : -1f;
        // The low preset keeps refracted shallows and sky light, but skips both ray searches.
        bool trace = shadowRange > 0 && QualitySettings.globalTextureMipmapLimit < 2 && pipeline.renderScale >= .8f;
        bool reflect = trace && cameraData.requiresColorTexture;
        bool high = GameSettings.GraphicsPreset == 2;
        RenderTexture result = null;
        if (reflect && high && river && SystemInfo.supportsRayTracingShaders)
        {
            reflections ??= new TownRiverReflections(river);
            result = reflections.Render(camera, -sun.transform.forward, evening, lightAtlas, bounce);
            Shader.SetGlobalTexture(Reflection, result);
        }
        else ReleaseReflections();
        Shader.SetGlobalVector(Movement, new Vector4(passage, pulse,
            TownInputLock.IsCameraLocked ? .46f : 1f, result ? 2f : reflect ? 1f : 0f));

        float facing = Vector3.Dot(camera.transform.forward, -sun.transform.forward);
        Shader.SetGlobalFloat(High, high ? 1 : 0);
        airPass.High = high;
        airPass.TraceLighting = trace && (high || facing > -.38f);
        cameraData.scriptableRenderer.EnqueuePass(airPass);
    }
}
