using UnityEngine;

// Only committed decorations receive this component. Inventory icons, world pickups and
// placement previews share the same artwork but never take ownership of the camera sky.
public sealed class NestStarryNightPainting : MonoBehaviour
{
    private static int displayed;
    private static Skybox sky;
    private static Material originalMaterial;
    private static bool originalEnabled;
    private static bool addedSkybox;
    private bool counted;

    private void OnEnable()
    {
        if (displayed == 0)
        {
            var camera = Camera.main;
            var painted = Resources.Load<Material>("NestStarryNightSky");
            if (camera == null || camera.gameObject.scene != gameObject.scene || painted == null) return;

            addedSkybox = !camera.TryGetComponent(out sky);
            if (addedSkybox) sky = camera.gameObject.AddComponent<Skybox>();
            originalMaterial = sky.material;
            originalEnabled = sky.enabled;
            sky.material = painted;
            sky.enabled = true;
        }
        displayed++;
        counted = true;
    }

    private void OnDisable()
    {
        if (!counted) return;
        counted = false;
        if (--displayed > 0) return;
        if (sky != null)
        {
            sky.material = originalMaterial;
            sky.enabled = !addedSkybox && originalEnabled;
        }
        sky = null;
        originalMaterial = null;
    }
}
