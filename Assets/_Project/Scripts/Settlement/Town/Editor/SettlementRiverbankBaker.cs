using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class SettlementRiverbankBaker
{
    private const string Folder = "Assets/_Project/Scenes/03_Settlement/";
    private const string MaskPath = Folder + "SurfaceArt/RiverbankMask.asset";
    private const int Size = 1024;

    [MenuItem("NutNut/Town/Bake riverbank ground colours")]
    private static void BakeActiveScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.path != "Assets/_Project/Scenes/03_Settlement.unity") return;
        Bake(Object.FindFirstObjectByType<TownRiverWater>());
    }

    internal static void Bake(TownRiverWater river)
    {
        if (Application.isPlaying || !river || !river.terrain) return;
        var surface = river.terrain.transform.Find("LowPolySurface");
        if (!surface || !surface.TryGetComponent<MeshCollider>(out var ground)) return;
        var waterMesh = river.GetComponent<MeshFilter>().sharedMesh;
        var materials = surface.GetComponent<MeshRenderer>().sharedMaterials;
        var field = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Meadow/MeadowField.asset");
        if (!waterMesh || !field || materials.Length == 0) return;
        Vector2 scale = materials[0].GetTextureScale("_BaseMap");
        Vector2 offset = materials[0].GetTextureOffset("_BaseMap");
        float dx = 1f / (scale.x * Size), dz = 1f / (scale.y * Size);
        var distance = new float[Size * Size];
        var contact = new byte[distance.Length];
        // The river has no gameplay collider. Query an editor-only copy of its actual triangles.
        var probe = new GameObject("River footprint bake") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            probe.transform.SetPositionAndRotation(river.transform.position, river.transform.rotation);
            probe.transform.localScale = river.transform.lossyScale;
            var water = probe.AddComponent<MeshCollider>();
            water.sharedMesh = waterMesh;
            Physics.SyncTransforms();
            var bounds = water.bounds;
            float top = Mathf.Max(bounds.max.y, ground.bounds.max.y) + 1f;
            for (int z = 0; z < Size; z++)
            for (int x = 0; x < Size; x++)
            {
                float wx = (x + .5f) * dx - offset.x / scale.x;
                float wz = (z + .5f) * dz - offset.y / scale.y;
                var ray = new Ray(new Vector3(wx, top, wz), Vector3.down);
                int index = z * Size + x;
                distance[index] = float.PositiveInfinity;
                if (wx >= bounds.min.x && wx <= bounds.max.x && wz >= bounds.min.z && wz <= bounds.max.z
                    && water.Raycast(ray, out var wet, Mathf.Infinity)
                    && ground.Raycast(ray, out var soil, Mathf.Infinity))
                {
                    float height = soil.point.y - wet.point.y;
                    if (height <= 0f) distance[index] = 0f;
                    // Soften the contact edge on sloping facets just above the water.
                    contact[index] = (byte)Mathf.RoundToInt(128f * Mathf.Clamp01(1f - height / .09f));
                }
            }
        }
        finally { Object.DestroyImmediate(probe); }

        // Distance to visible water, in metres. Fade the bank into the existing painted paths.
        for (int i = 0; i < distance.Length; i++)
        {
            if (i % Size > 0) distance[i] = Mathf.Min(distance[i], distance[i - 1] + dx);
            if (i >= Size) distance[i] = Mathf.Min(distance[i], distance[i - Size] + dz);
        }
        var pixels = new byte[distance.Length];
        for (int i = distance.Length - 1; i >= 0; i--)
        {
            if (i % Size < Size - 1) distance[i] = Mathf.Min(distance[i], distance[i + 1] + dx);
            if (i < distance.Length - Size) distance[i] = Mathf.Min(distance[i], distance[i + Size] + dz);
            float bank = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, 5f, distance[i]));
            // Cap the damp edge horizontally as well, including on almost flat ground.
            float rim = Mathf.Clamp01(1f - distance[i] / .28f);
            pixels[i] = (byte)Mathf.RoundToInt(127f * bank + contact[i] * rim);
        }
        var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath);
        if (!mask)
        {
            mask = new Texture2D(Size, Size, TextureFormat.R8, false, true)
            {
                name = "RiverbankMask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            AssetDatabase.CreateAsset(mask, MaskPath);
        }
        mask.SetPixelData(pixels, 0);
        mask.Apply(false);
        EditorUtility.SetDirty(mask);
        AssetDatabase.SaveAssetIfDirty(mask);
        foreach (var material in materials)
        {
            if (!material || !material.HasProperty("_RiverbankMask")) continue;
            material.SetTexture("_RiverbankMask", mask);
            if (material.shader.name == "NutNut/Settlement/River Ground")
            {
                material.SetTextureScale("_BaseMap", scale);
                material.SetTextureOffset("_BaseMap", offset);
            }
            else if (material.shader.name == "NutNut/Settlement/Painted Soil")
            {
                material.SetTexture("_MeadowField", field);
                material.SetTextureScale("_MeadowField", scale);
                material.SetTextureOffset("_MeadowField", offset);
                if (material.name == "CutBank")
                {
                    material.DisableKeyword("_MEADOW_FIELD");
                    material.EnableKeyword("_RIVERBANK_ONLY");
                }
                else material.EnableKeyword("_MEADOW_FIELD");
            }
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }
        SettlementLightBaker.BakeRiver(river);
    }
}
