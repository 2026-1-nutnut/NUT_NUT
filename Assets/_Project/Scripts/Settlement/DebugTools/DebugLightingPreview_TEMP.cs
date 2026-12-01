using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// A visual override for the currently loaded scene. Gameplay time and scene progression
// continue to belong to GameManager. In town, the next real phase supersedes the preview.
public sealed class DebugLightingPreview_TEMP : MonoBehaviour
{
    private static DebugLightingPreview_TEMP current;
#if UNITY_EDITOR
    private static bool? itemRoomChoice;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetReturnPreview() => itemRoomChoice = null;

    internal static void RememberItemRoomChoice(Scene scene)
    {
        itemRoomChoice = HasChoice(scene) ? current.night : (bool?)null;
    }

    internal static void ApplyReturnPreview(Scene scene)
    {
        if (!itemRoomChoice.HasValue) return;
        bool selectedNight = itemRoomChoice.Value;
        itemRoomChoice = null;
        SetNight(scene, selectedNight);
    }
#endif
    private bool hasChoice;
    private bool night;
    private TownLighting town;
    private GameManager manager;
    private Material originalSky;
    private AmbientMode ambientMode;
    private Color skyColor, equatorColor, groundColor;
    private CameraClearFlags clearFlags;
    private Light[] directionals;
    private Color[] lightColors;
    private float[] lightIntensities;
    private Camera sceneCamera;

    internal static bool IsSupported(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return false;
#if UNITY_EDITOR
        if (scene.path == GameManager.DebugItemRoomScenePath) return true;
#endif
        return scene.name == GameManager.DefaultSettlementSceneName;
    }

    private static bool HasChoice(Scene scene) =>
        current != null && current.hasChoice && current.gameObject.scene == scene;

    internal static bool AllowsPainting(Scene scene) => !HasChoice(scene) || current.night;

    internal static bool IsNight(Scene scene) => HasChoice(scene) ? current.night :
        NestStarryNightPainting.IsShowing(scene) || (scene.name == GameManager.DefaultSettlementSceneName &&
        GameManager.Instance != null && GameManager.Instance.CurrentPhase == DayPhase.EveningSort);

    internal static bool SetNight(Scene scene, bool night)
    {
        var camera = Camera.main;
        if (!Debug.isDebugBuild || !IsSupported(scene) || SceneManager.GetActiveScene() != scene ||
            camera == null || camera.gameObject.scene != scene) return false;

        var preview = camera.GetComponent<DebugLightingPreview_TEMP>();
        if (preview == null) preview = camera.gameObject.AddComponent<DebugLightingPreview_TEMP>();
        return preview.Apply(scene, camera, night);
    }

    private bool Apply(Scene scene, Camera camera, bool targetNight)
    {
        Material eveningSky = null;
        if (scene.name == GameManager.DefaultSettlementSceneName)
        {
            if (town == null) town = FindFirstObjectByType<TownLighting>();
            if (town == null || town.gameObject.scene != scene) return false;
        }
#if UNITY_EDITOR
        else if (targetNight)
        {
            // Sandbox_Items is an editor-only scene. Reuse the town's sky including its star maps.
            eveningSky = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_Project/Scenes/03_Settlement/Lighting/EveningSky.mat");
            if (eveningSky == null) return false;
        }
#endif
        if (hasChoice && night == targetNight) return true;
        NestStarryNightPainting.SuspendSky(scene);
        if (!hasChoice)
        {
            sceneCamera = camera;
            if (town == null) CaptureDay(scene);
            else if ((manager = GameManager.Instance) != null) manager.OnPhaseChanged += ResumeTown;
        }
        hasChoice = true;
        current = this;
        night = targetNight;
        if (town != null) town.Apply(night ? DayPhase.EveningSort : DayPhase.MorningNest);
        else ApplySandbox(night, eveningSky);
        NestStarryNightPainting.RefreshSky(scene);
        return true;
    }

    private void CaptureDay(Scene scene)
    {
        originalSky = RenderSettings.skybox;
        clearFlags = sceneCamera.clearFlags;
        ambientMode = RenderSettings.ambientMode;
        skyColor = RenderSettings.ambientSkyColor;
        equatorColor = RenderSettings.ambientEquatorColor;
        groundColor = RenderSettings.ambientGroundColor;
        directionals = System.Array.FindAll(FindObjectsByType<Light>(FindObjectsSortMode.None),
            light => light.type == LightType.Directional && light.gameObject.scene == scene);
        lightColors = System.Array.ConvertAll(directionals, light => light.color);
        lightIntensities = System.Array.ConvertAll(directionals, light => light.intensity);
    }

    private void ApplySandbox(bool evening, Material eveningSky)
    {
        if (sceneCamera != null) sceneCamera.clearFlags = evening ? CameraClearFlags.Skybox : clearFlags;
        RenderSettings.skybox = evening ? eveningSky : originalSky;
        RenderSettings.ambientSkyColor = evening ? new Color(.22f, .28f, .43f) : skyColor;
        RenderSettings.ambientEquatorColor = evening ? new Color(.16f, .17f, .26f) : equatorColor;
        RenderSettings.ambientGroundColor = evening ? new Color(.07f, .08f, .13f) : groundColor;
        RenderSettings.ambientMode = evening ? AmbientMode.Trilight : ambientMode;
        for (int i = 0; i < directionals.Length; i++)
        {
            var light = directionals[i];
            if (light == null) continue;
            light.color = evening ? new Color(.65f, .77f, 1f) : lightColors[i];
            light.intensity = lightIntensities[i] * (evening ? .28f : 1f);
        }
    }

    private void ResumeTown(DayPhase phase)
    {
        if (phase is DayPhase.MorningNest or DayPhase.EveningSort) ClearChoice();
    }

    private void OnDisable() => ClearChoice();

    private void ClearChoice()
    {
        if (!hasChoice) return;
        var scene = gameObject.scene;
        hasChoice = false;
        if (current == this) current = null;
        if (manager != null) manager.OnPhaseChanged -= ResumeTown;
        if (!scene.isLoaded || SceneManager.GetActiveScene() != scene) return;
        NestStarryNightPainting.SuspendSky(scene);
        if (town != null) town.Apply(manager != null ? manager.CurrentPhase : DayPhase.MorningNest);
        else if (directionals != null) ApplySandbox(false, null);
        NestStarryNightPainting.RefreshSky(scene);
    }
}
