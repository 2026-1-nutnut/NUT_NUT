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
            BakePatches(ground, map, soil.GetTextureScale("_BaseMap"), soil.GetTextureOffset("_BaseMap"));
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
        for (int tuft = 0; tuft < 8; tuft++)
        {
            Vector3 foot = Direction(tuft * 2.4f) * (.23f * Mathf.Sqrt(tuft));
            float tuftHeight = Range(random, .21f, .41f);
            for (int leaf = 0; leaf < 7; leaf++)
            {
                float angle = Range(random, 0f, 1f) + leaf * 2.4f;
                Vector3 forward = Direction(angle);
                Vector3 side = Direction(angle + Mathf.PI / 2);
                Vector3 root = foot + forward * Range(random, .015f, .10f) - Vector3.up * .022f;
                float h = tuftHeight * Range(random, .65f, 1.25f);
                float width = Range(random, .015f, .035f);
                float bend = h * Range(random, .35f, .97f);
                Vector3 middle = root + Vector3.up * h * .64f + forward * bend * .26f;
                Vector3 tip = root + Vector3.up * h + forward * bend + side * Range(random, -.05f, .05f);
                if (distant && leaf != 0 && leaf != 3) continue;
                int i = vertices.Count;
                if (distant)
                {
                    vertices.Add(root - side * width * 1.4f);
                    vertices.Add(root + side * width * 1.4f);
                    vertices.Add(tip);
                    indices.AddRange(new[] { i, i + 1, i + 2 });
                    continue;
                }
                vertices.Add(root - side * width);
                vertices.Add(root + side * width);
                vertices.Add(middle - side * width * .72f);
                // Narrow leaves need a bent silhouette; only the broad leaves need a central fold.
                if (width < .026f)
                {
                    vertices.Add(middle + side * width * .72f);
                    vertices.Add(tip);
                    indices.AddRange(new[] { i,i+1,i+2, i+1,i+3,i+2, i+2,i+3,i+4 });
                    continue;
                }
                vertices.Add(middle - forward * width * .48f);
                vertices.Add(middle + side * width * .72f);
                vertices.Add(tip);
                indices.AddRange(new[] { i,i+1,i+3, i,i+3,i+2, i+1,i+4,i+3, i+2,i+3,i+5, i+3,i+4,i+5 });
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void BakePatches(MeshCollider ground, Texture2D map, Vector2 scale, Vector2 offset)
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
            float px = x + Range(random, -.49f, .49f), pz = z + Range(random, -.49f, .49f);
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
            float height = Range(random, .64f, 1.12f) * Mathf.Lerp(.58f, 1f, cover);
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
