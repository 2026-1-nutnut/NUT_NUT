using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = System.Random;

// Bake on the visible triangulated ground. The terrain heightmap and the village mesh differ.
internal static class SettlementMeadowBaker
{
    private const string Folder = "Assets/_Project/Scenes/03_Settlement/Meadow/";

    [MenuItem("NutNut/Town/Bake settlement meadow")]
    private static void Bake()
    {
        if (Application.isPlaying || SceneManager.GetActiveScene().name != "03_Settlement")
            throw new System.InvalidOperationException("Open 03_Settlement in Edit mode.");
        var ground = GameObject.Find("Settlement_Terrain/LowPolySurface").GetComponent<MeshCollider>();
        var soil = ground.GetComponent<MeshRenderer>().sharedMaterial;
        var map = new Texture2D(2, 2, TextureFormat.RGBA32, true, true);
        try
        {
            map.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(soil.GetTexture("_BaseMap"))));
            Vector2 scale = soil.GetTextureScale("_BaseMap"), offset = soil.GetTextureOffset("_BaseMap");
            var field = BakeField(map);
            BindField(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Scenes/03_Settlement/Settlement_MeadowBlades.mat"), field, scale, offset);
            foreach (var material in ground.GetComponent<MeshRenderer>().sharedMaterials)
                if (material != null && (material.name == "VillageLoam" || material.name == "ForestLoam"))
                    BindField(material, field, scale, offset);
            BakePatches(ground, map, field, scale, offset);
            SaveMesh(BuildMesh(false), "BentSedge");
            SaveMesh(BuildMesh(true), "BentSedgeDistance");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        finally { Object.DestroyImmediate(map); }
    }

    private static void SaveMesh(Mesh mesh, string name)
    {
        mesh.name = name;
        string path = Folder + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) AssetDatabase.CreateAsset(mesh, path);
        else
        {
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
        }
    }

    private static float Range(Random random, float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());
    private static Vector3 Direction(float angle) => new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

    private static Mesh BuildMesh(bool distant)
    {
        var random = new Random(2761);
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        // Stratified roots cover the whole patch. Neighbouring ribbons share a lean
        // without forming conspicuous radial fans when the patch is repeated.
        for (int row = 0; row < 8; row++)
        for (int column = 0; column < 10; column++)
        {
            Vector3 root = new Vector3((column + Range(random, .06f, .94f)) / 10f - .5f,
                -.018f, (row + Range(random, .06f, .94f)) / 8f - .5f) * 1.48f;
            float angle = Range(random, -1.45f, 1.45f) + root.z * 1.3f;
            Vector3 lean = Direction(angle);
            Vector3 side = Direction(angle + Mathf.PI / 2 + Range(random, -.8f, .8f));
            float h = Range(random, .32f, .64f);
            float w = h * Range(random, .028f, .053f);
            float sweep = h * Range(random, .25f, .57f);
            var tip = root + Vector3.up * h + lean * sweep;
            if (distant && (row + column * 3) % 4 != 0) continue;
            int i = vertices.Count;
            if (distant) w *= 1.65f;
            vertices.Add(root - side * w);
            vertices.Add(root + side * w);
            if (distant)
            {
                vertices.Add(tip);
                indices.AddRange(new[] { i, i+1, i+2 });
                continue;
            }
            Vector3 knee = root + Vector3.up * h * .64f + lean * sweep * .27f;
            vertices.Add(knee - side * w * .58f);
            vertices.Add(knee + side * w * .58f);
            vertices.Add(tip);
            indices.AddRange(new[] { i,i+1,i+2, i+1,i+3,i+2, i+2,i+3,i+4 });
        }
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Texture2D BakeField(Texture2D map)
    {
        const int size = 128;
        const string path = Folder + "MeadowField.asset";
        var field = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (field == null)
        {
            field = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            field.name = "MeadowField";
            field.wrapMode = TextureWrapMode.Clamp;
            AssetDatabase.CreateAsset(field, path);
        }
        var pixels = new Color32[size * size];
        for (int z = 0; z < size; z++)
        for (int x = 0; x < size; x++)
        {
            var soil = map.GetPixelBilinear((x + .5f) / size, (z + .5f) / size, 5);
            float cover = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.046f, .023f, soil.g - soil.r));
            float climate = .68f * Mathf.PerlinNoise(x * .092f, z * .092f)
                          + .32f * Mathf.PerlinNoise(x * .177f + 9, z * .054f);
            float straw = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.30f, .70f, climate));
            Color pigment = Color.Lerp(new Color(.32f, .58f, .285f), new Color(.67f, .72f, .33f), straw);
            pigment.a = cover * Mathf.Lerp(.53f, 1f, climate);
            pixels[z * size + x] = pigment;
        }
        field.SetPixels32(pixels);
        field.Apply(false);
        EditorUtility.SetDirty(field);
        return field;
    }

    private static void BindField(Material material, Texture field, Vector2 scale, Vector2 offset)
    {
        material.SetTexture("_MeadowField", field);
        material.SetTextureScale("_MeadowField", scale);
        material.SetTextureOffset("_MeadowField", offset);
        material.EnableKeyword("_MEADOW_FIELD");
        EditorUtility.SetDirty(material);
    }

    private static void BakePatches(MeshCollider ground, Texture2D map, Texture2D field, Vector2 scale, Vector2 offset)
    {
        var random = new Random(19317);
        var nearby = new Collider[16];
        Bounds bounds = ground.bounds;
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        int count = 0;
        writer.Write(count);
        for (float z = bounds.min.z + 1; z < bounds.max.z - 1; z += 1.05f)
        for (float x = bounds.min.x + 1; x < bounds.max.x - 1; x += 1.05f)
        {
            float px = x + Range(random, -.38f, .38f), pz = z + Range(random, -.38f, .38f);
            Vector2 uv = Vector2.Scale(new Vector2(px, pz), scale) + offset;
            Color soil = map.GetPixelBilinear(uv.x, uv.y, 5);
            float green = (soil.g - soil.r) * 255f;
            float cover = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-9f, 4f, green));
            if (Range(random, 0, 1) > cover * .94f || cover < .08f) continue;
            var ray = new Ray(new Vector3(px, bounds.max.y + 1f, pz), Vector3.down);
            if (!ground.Raycast(ray, out var hit, bounds.size.y + 2) || hit.normal.y < .90f || hit.point.y < -.45f) continue;
            int hits = Physics.OverlapSphereNonAlloc(hit.point + Vector3.up * .35f, .63f, nearby,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool blocked = hits == nearby.Length;
            for (int j = 0; j < hits; j++) blocked |= nearby[j] != ground;
            if (blocked) continue;
            Vector3 p = ground.transform.InverseTransformPoint(hit.point);
            var rotation = Quaternion.FromToRotation(Vector3.up, ground.transform.InverseTransformDirection(hit.normal)) *
                Quaternion.Euler(0, Range(random, 0, 360), 0);
            Vector3 angles = rotation.eulerAngles;
            float spread = Range(random, .85f, 1.24f);
            float growth = field.GetPixelBilinear(uv.x, uv.y).a;
            float height = Range(random, .82f, 1.13f) * Mathf.Lerp(.32f, 1.40f, growth);
            writer.Write((byte)0); writer.Write((byte)0);
            writer.Write(p.x); writer.Write(p.y); writer.Write(p.z); writer.Write(angles.y);
            writer.Write(spread); writer.Write(height); writer.Write(spread);
            writer.Write(angles.x); writer.Write(angles.z);
            count++;
        }
        data.Position = 0;
        writer.Write(count);
        File.WriteAllBytes(Folder + "SedgePatches.bytes", data.ToArray());
        Debug.Log($"Baked {count} grass patches on {ground.name}.");
    }
}
