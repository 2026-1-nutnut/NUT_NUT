using UnityEditor;
using UnityEngine;

internal static class SettlementGroundTransitionBaker
{
    [MenuItem("NutNut/Town/Bake ground transitions")]
    private static void BakeActiveScene()
    {
        if (Application.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "03_Settlement") return;
        var settings = SettlementTerrainGenerator.LoadOrCreateSettings();
        var terrain = GameObject.Find(settings.terrainName).GetComponent<Terrain>();
        Bake(settings, terrain, terrain.transform.Find("LowPolySurface").GetComponent<MeshRenderer>().sharedMaterials);
    }

    internal static void Bake(SettlementTerrainSettings settings, Terrain terrain, Material[] materials)
    {
        if (materials.Length != 3 || !materials[0].HasProperty("_GroundTransition")) return;
        var floor = materials[0];
        var data = terrain.terrainData;
        var weights = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
        var scale = floor.GetTextureScale("_BaseMap");
        var offset = floor.GetTextureOffset("_BaseMap");
        string path = settings.outputFolder + "/SurfaceArt/GroundTransition.asset";
        const int size = 256;
        var map = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (!map)
        {
            map = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "GroundTransition", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            AssetDatabase.CreateAsset(map, path);
        }
        var pixels = new Color32[size * size];
        for (int z = 0; z < size; z++)
        for (int x = 0; x < size; x++)
        {
            // The ground and grass share a world-space UV; the terrain paint is in terrain-local UV.
            float wx = ((x + .5f) / size - offset.x) / scale.x;
            float wz = ((z + .5f) / size - offset.y) / scale.y;
            float u = Mathf.Clamp01((wx - terrain.transform.position.x) / data.size.x);
            float v = Mathf.Clamp01((wz - terrain.transform.position.z) / data.size.z);
            float ax = Mathf.Clamp(u * data.alphamapWidth - .5f, 0, data.alphamapWidth - 1);
            float az = Mathf.Clamp(v * data.alphamapHeight - .5f, 0, data.alphamapHeight - 1);
            int x0 = (int)ax, z0 = (int)az;
            int x1 = Mathf.Min(x0 + 1, data.alphamapWidth - 1), z1 = Mathf.Min(z0 + 1, data.alphamapHeight - 1);
            float weight = Mathf.Lerp(Mathf.Lerp(weights[z0,x0,0], weights[z0,x1,0], ax-x0),
                Mathf.Lerp(weights[z1,x0,0], weights[z1,x1,0], ax-x0), az-z0);
            float slope = Mathf.InverseLerp(settings.slopeAngle - 5f, settings.slopeAngle + 5f, data.GetSteepness(u, v));
            Color earth = Color.Lerp(settings.hillColor, settings.slopeColor, slope);
            earth.a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .88f, weight));
            pixels[z * size + x] = earth;
        }
        map.SetPixels32(pixels);
        map.Apply(false);
        EditorUtility.SetDirty(map);
        AssetDatabase.SaveAssetIfDirty(map);
        floor.SetTexture("_GroundTransition", map);
        EditorUtility.SetDirty(floor);
        AssetDatabase.SaveAssetIfDirty(floor);
        for (int i = 1; i < materials.Length; i++)
        {
            // Identical surface inputs on either side of a shared triangle edge.
            if (materials[i].shader != floor.shader) continue;
            var material = materials[i];
            foreach (string slot in new[] { "_BaseMap", "_BumpMap", "_DetailMask", "_DetailAlbedoMap", "_DetailNormalMap" })
            {
                material.SetTexture(slot, floor.GetTexture(slot));
                material.SetTextureScale(slot, floor.GetTextureScale(slot));
                material.SetTextureOffset(slot, floor.GetTextureOffset(slot));
            }
            material.SetTexture("_GroundTransition", map);
            material.SetColor("_BaseColor", floor.GetColor("_BaseColor"));
            foreach (string slot in new[] { "_BumpScale", "_DetailAlbedoMapScale", "_DetailNormalMapScale" })
                material.SetFloat(slot, floor.GetFloat(slot));
            foreach (string keyword in new[] { "_NORMALMAP", "_DETAIL_MULX2", "_DETAIL_SCALED" })
            {
                if (floor.IsKeywordEnabled(keyword)) material.EnableKeyword(keyword);
                else material.DisableKeyword(keyword);
            }
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }
        var grass = AssetDatabase.LoadAssetAtPath<Material>(settings.outputFolder + "/Settlement_MeadowBlades.mat");
        if (grass && grass.HasProperty("_GroundTransition"))
        {
            grass.SetTexture("_GroundTransition", map);
            EditorUtility.SetDirty(grass);
            AssetDatabase.SaveAssetIfDirty(grass);
        }
    }
}
