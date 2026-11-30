using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Only committed decorations receive this component. Inventory icons, world pickups and
// placement previews share the same artwork but never take ownership of the camera sky.
public sealed class NestStarryNightPainting : MonoBehaviour
{
    private static int displayed;
    private static Skybox sky;
    private static Material originalMaterial;
    private static bool originalEnabled;
    private static bool addedSkybox;
    private static NightLighting lighting;
    private bool counted;

    private void OnEnable()
    {
        displayed++;
        counted = true;
        RefreshSky(gameObject.scene);
    }

    internal static bool IsShowing(Scene scene) => sky != null && sky.gameObject.scene == scene;

    internal static void RefreshSky(Scene scene)
    {
        if (displayed == 0 || sky != null || !DebugLightingPreview_TEMP.AllowsPainting(scene)) return;
        var camera = Camera.main;
        if (camera == null || camera.gameObject.scene != scene) return;
        var painted = Resources.Load<Material>("NestStarryNightSky");
        if (painted == null) return;
        addedSkybox = !camera.TryGetComponent(out sky);
        if (addedSkybox) sky = camera.gameObject.AddComponent<Skybox>();
        originalMaterial = sky.material;
        originalEnabled = sky.enabled;
        sky.material = painted;
        sky.enabled = true;
        lighting = new NightLighting(camera);
    }

    private void OnDisable()
    {
        if (!counted) return;
        counted = false;
        if (--displayed > 0) return;
        SuspendSky(gameObject.scene);
    }

    internal static void SuspendSky(Scene scene)
    {
        if (sky != null && sky.gameObject.scene != scene) return;
        lighting?.Restore();
        lighting = null;
        if (sky != null)
        {
            sky.material = originalMaterial;
            sky.enabled = !addedSkybox && originalEnabled;
        }
        sky = null;
        originalMaterial = null;
    }

    // All displayed copies share one light rig and one bloom volume for the scene.
    private sealed class NightLighting
    {
        private readonly Scene scene;
        private readonly Light key;
        private readonly Color keyColor, ambientSky, ambientEquator, ambientGround;
        private readonly Quaternion keyRotation;
        private readonly float keyIntensity;
        private readonly AmbientMode ambientMode;
        private readonly UniversalAdditionalCameraData cameraData;
        private readonly bool postProcessing;
        private readonly Volume bloomVolume;

        internal NightLighting(Camera camera)
        {
            scene = camera.gameObject.scene;
            key = RenderSettings.sun;
            if (key == null)
            {
                foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.gameObject.scene == scene && light.type == LightType.Directional && light.isActiveAndEnabled)
                    {
                        key = light;
                        break;
                    }
            }
            if (key != null)
            {
                keyColor = key.color;
                keyIntensity = key.intensity;
                keyRotation = key.transform.rotation;
                key.transform.rotation = Quaternion.LookRotation(new Vector3(-.48f, -.60f, -.64f));
                key.color = new Color(1f, .84f, .64f);
                key.intensity = .60f;
            }

            ambientMode = RenderSettings.ambientMode;
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.31f, .42f, .65f);
            RenderSettings.ambientEquatorColor = new Color(.18f, .23f, .37f);
            RenderSettings.ambientGroundColor = new Color(.10f, .11f, .18f);

            cameraData = camera.GetUniversalAdditionalCameraData();
            postProcessing = cameraData.renderPostProcessing;
            var profile = Resources.Load<VolumeProfile>("NestStarryNightBloom");
            if (profile == null) return;
            var volumeObject = new GameObject("Painted starlight bloom");
            volumeObject.transform.SetParent(camera.transform, false);
            bloomVolume = volumeObject.AddComponent<Volume>();
            bloomVolume.isGlobal = true;
            bloomVolume.priority = 100f;
            bloomVolume.sharedProfile = profile;
            cameraData.renderPostProcessing = true;
        }

        internal void Restore()
        {
            if (bloomVolume != null)
            {
                bloomVolume.enabled = false;
                Destroy(bloomVolume.gameObject);
            }
            if (cameraData != null) cameraData.renderPostProcessing = postProcessing;
            if (key != null)
            {
                key.color = keyColor;
                key.intensity = keyIntensity;
                key.transform.rotation = keyRotation;
            }
            if (scene != SceneManager.GetActiveScene()) return;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.ambientMode = ambientMode;
        }
    }
}
