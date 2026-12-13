using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// No player-time terrain or shadow-map queries. Regenerate after moving exterior
// props, changing a lighting angle, or sculpting a bank. The .meta GUIDs stay put.
internal static class SettlementLightBaker
{
    private const string Settlement = "Assets/_Project/Scenes/03_Settlement";
    private const string Directory = Settlement + "/Lighting/";
    private const int Size = 1024;
    private const int WaterHeight = 512;

    [MenuItem("NutNut/Town/Validate village lighting")]
    public static void Validate()
    {
        const string path = Settlement + ".unity";
        if (Application.isBatchMode && !Application.isPlaying && SceneManager.GetActiveScene().path != path)
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path);

        void Require(bool ok, string message)
        {
            if (!ok) throw new System.InvalidOperationException("[Settlement] " + message);
        }

        Require(!Application.isPlaying && SceneManager.GetActiveScene().path == path,
            "03_Settlement 씬을 열고 편집 모드에서 검사하세요.");
        var atmosphere = Object.FindFirstObjectByType<TownAtmosphere>();
        var river = Object.FindFirstObjectByType<TownRiverWater>();
        Require(atmosphere && atmosphere.enabled && river, "마을 조명 또는 수면을 찾을 수 없습니다.");
        var data = new SerializedObject(atmosphere);
        var prop = data.GetIterator();
        for (bool next = prop.NextVisible(true); next; next = prop.NextVisible(false))
            if (prop.propertyType == SerializedPropertyType.ObjectReference)
                Require(prop.objectReferenceValue, "TownAtmosphere 참조 누락 · " + prop.name);

        var presets = new SerializedObject(atmosphere.GetComponent<TownLighting>());
        foreach (string name in new[] { "day", "night" })
        {
            var preset = presets.FindProperty(name);
            var sky = (Material)preset.FindPropertyRelative("skybox").objectReferenceValue;
            var toLight = Quaternion.Euler(preset.FindPropertyRelative("lightEuler").vector3Value) * Vector3.back;
            Require(sky && Vector3.Angle(toLight, sky.GetVector("_SunDirection")) < .1f,
                name + " 하늘과 주광의 방향이 다릅니다. 방향을 맞춘 뒤 조명을 다시 구워 주세요.");
        }

        var water = river.GetComponent<MeshRenderer>().sharedMaterial;
        var painting = Resources.Load<Material>("NestStarryNightSky");
        Require(painting && data.FindProperty("paintedSky").objectReferenceValue == painting &&
                water && water.renderQueue == 3000 && water.HasProperty("_PaintedSky") &&
                water.GetTexture("_PaintedSky") == painting.GetTexture("_Panorama"),
            "별밤 하늘, 반사 텍스처 및 수면 그리기 순서를 확인하세요.");
        void CheckMap(Texture texture, int height)
        {
            Require(texture && texture.width == Size && texture.height == height &&
                    !texture.isDataSRGB && texture.mipmapCount == 1,
                "조명과 수심 맵은 원본 크기의 선형 데이터여야 합니다.");
        }
        CheckMap((Texture)data.FindProperty("lightAtlas").objectReferenceValue, Size);
        CheckMap(water.GetTexture("_RiverProfile"), WaterHeight);
        var ray = AssetDatabase.LoadAssetAtPath<RayTracingShader>(Directory + "Resources/TownRiverDXR.raytrace");
        Require(ray && AssetDatabase.LoadAssetAtPath<Shader>(Directory + "Resources/TownRiverGeometry.shader"),
            "강물 레이트레이싱 리소스를 찾을 수 없습니다.");
        if (SystemInfo.supportsRayTracingShaders)
            foreach (var message in ShaderUtil.GetRayTracingShaderMessages(ray))
                Require(message.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error, message.message);
        int count = 0;
        foreach (string id in AssetDatabase.FindAssets("t:Shader", new[] { Settlement }))
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(id));
            if (!shader) continue;
            Require(!ShaderUtil.ShaderHasError(shader), shader.name + " 셰이더 컴파일 실패");
            count++;
        }
        Debug.Log($"[Settlement] Lighting verified · {count} shaders, both skies, painted reflection and baked maps.");
    }

    [MenuItem("NutNut/Town/Bake morning and evening light")]
    internal static void Bake()
    {
        var scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.path != Settlement + ".unity") return;
        var river = Object.FindFirstObjectByType<TownRiverWater>();
        var lighting = Object.FindFirstObjectByType<TownLighting>();
        if (!lighting || !river || !river.terrain || river.gameObject.scene != scene) return;
        var presets = new SerializedObject(lighting);
        var solids = Collect(river.terrain);
        float[] Depth(string name)
        {
            Vector3 angle = presets.FindProperty(name).FindPropertyRelative("lightEuler").vector3Value;
            var projection = TownAtmosphere.LightProjection(Quaternion.Euler(angle) * Vector3.back);
            var depth = new float[Size * Size];
            foreach (var item in solids) item.Draw(projection, depth);
            return depth;
        }

        var day = Depth("day");
        var night = Depth("night");
        var pixels = new Color32[day.Length];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int index = y * Size + x;
            // Soft broken bands, fixed in light space. Both scales are baked once.
            float u = (x + .5f) * (160f / Size), v = (y + .5f) * (80f / Size);
            byte Opening(float seed)
            {
                float noise = Mathf.PerlinNoise(u * .174f + seed, v * .174f) * .65f
                            + Mathf.PerlinNoise(u * .687f, v * .687f + seed) * .35f;
                return Byte(Mathf.SmoothStep(.008f, 1, Mathf.InverseLerp(.435f, .63f, noise)));
            }
            pixels[index] = new Color32(Byte(day[index]), Byte(night[index]), Opening(16), Opening(71));
        }

        Write("CanopyLight", Size, pixels);
        Vector3 sun = Quaternion.Euler(presets.FindProperty("day").FindPropertyRelative("lightEuler").vector3Value) * Vector3.back;
        BakeBounce(river, day, sun);
        BakeRiver(river);
        Debug.Log($"[Settlement] Baked {solids.Count} fixed silhouettes, two light directions and the river profile.");
    }

    private static byte Byte(float value) => (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(value));

    private static List<Surface> Collect(Terrain terrain)
    {
        var results = new List<Surface>();
        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!renderer.enabled || renderer.gameObject.scene != terrain.gameObject.scene ||
                renderer.shadowCastingMode == ShadowCastingMode.Off || renderer.bounds.center.z > 90 ||
                renderer.transform.IsChildOf(terrain.transform) || renderer.GetComponentInParent<TownTreeGrove>() ||
                !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
            // The three visible crown LODs do not cast. CrownShadow is shared across distances.
            results.Add(new Surface(filter.sharedMesh, filter.transform.localToWorldMatrix));
        }

        var data = terrain.terrainData;
        var prototypes = data.treePrototypes;
        var shapes = new List<Surface>[prototypes.Length];
        for (int index = 0; index < prototypes.Length; index++)
        {
            var prefab = prototypes[index].prefab;
            shapes[index] = new List<Surface>();
            if (!prefab) continue;
            foreach (var part in prefab.GetComponentsInChildren<MeshFilter>())
            {
                if (!part.sharedMesh) continue;
                shapes[index].Add(new Surface(part.sharedMesh, part.transform.localToWorldMatrix));
            }
        }
        foreach (var tree in data.treeInstances)
        {
            var position = Vector3.Scale(tree.position, data.size) + terrain.transform.position;
            var rotation = Quaternion.AngleAxis(tree.rotation * Mathf.Rad2Deg, Vector3.up);
            var scale = new Vector3(tree.widthScale, tree.heightScale, tree.widthScale);
            var matrix = Matrix4x4.TRS(position, rotation, scale);
            foreach (var part in shapes[tree.prototypeIndex]) results.Add(part.Transform(matrix));
        }
        return results;
    }

    private readonly struct Surface
    {
        private readonly Matrix4x4 matrix;
        private readonly Vector3[] points;
        private readonly int[] indices;

        internal Surface(Mesh mesh, Matrix4x4 matrix) : this(mesh.vertices, mesh.triangles, matrix) { }

        private Surface(Vector3[] points, int[] indices, Matrix4x4 matrix)
        {
            this.points = points;
            this.indices = indices;
            this.matrix = matrix;
        }

        internal Surface Transform(Matrix4x4 parent) => new(points, indices, parent * matrix);

        internal void Draw(Matrix4x4 projection, float[] depth)
        {
            var m = projection * matrix;
            Vector3 Screen(Vector3 point)
            {
                Vector3 p = m.MultiplyPoint3x4(point);
                return new Vector3(p.x * Size - .5f, p.y * Size - .5f, p.z);
            }
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = Screen(points[indices[i]]);
                var b = Screen(points[indices[i + 1]]);
                var c = Screen(points[indices[i + 2]]);
                var ab = b - a;
                var ac = c - a;
                float area = ab.x * ac.y - ab.y * ac.x;
                if (Mathf.Abs(area) < .00001f) continue;
                var low = Vector3.Min(a, Vector3.Min(b, c));
                var high = Vector3.Max(a, Vector3.Max(b, c));
                int x0 = Mathf.Max(0, Mathf.CeilToInt(low.x)), x1 = Mathf.Min(Size - 1, Mathf.FloorToInt(high.x));
                int y0 = Mathf.Max(0, Mathf.CeilToInt(low.y)), y1 = Mathf.Min(Size - 1, Mathf.FloorToInt(high.y));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float u = ((x - a.x) * ac.y - (y - a.y) * ac.x) / area;
                    float v = ((y - a.y) * ab.x - (x - a.x) * ab.y) / area;
                    if (u < 0 || v < 0 || u + v > 1) continue;
                    int index = y * Size + x;
                    depth[index] = Mathf.Max(depth[index], a.z + ab.z * u + ac.z * v);
                }
            }
        }
    }

    // Warm lamps, red canopy bounce, cool water bounce, morning fill. The
    // trilinear lattice replaces per-fragment loops over the light sources.
    private static void BakeBounce(TownRiverWater river, float[] depth, Vector3 sun)
    {
        const int width = 64, height = 40, slices = 80;
        var field = new Vector4[width * height * slices];
        void Lamp(int channel, float x, float y, float z, float intensity, float range)
        {
            var centre = new Vector3(x, y, z);
            for (int k = 0; k < slices; k++)
            for (int j = 0; j < height; j++)
            for (int i = 0; i < width; i++)
            {
                Vector3 p = new Vector3(i + .5f, j + .5f, k + .5f) * .625f - new Vector3(20, 2, 15);
                float r2 = (p - centre).sqrMagnitude;
                if (r2 >= range * range) continue;
                float cutoff = 1 - r2 / (range * range);
                int index = (k * height + j) * width + i;
                field[index][channel] += intensity * cutoff * cutoff / (1.1f + r2);
            }
        }
        Lamp(0, 3.92f, 5.84f, 24.81f, 3.6f, 6);
        Lamp(0, .2f, 2.65f, 20.8f, 7.6f, 7);
        Lamp(0, 3.1f, 2.18f, -3.6f, 5, 5);
        Lamp(0, -3.79f, 9, 24.66f, 4.5f, 4.8f);
        Lamp(0, 5.1f, 12.8f, 22.72f, 3.1f, 4.3f);
        Lamp(0, 6.9f, 1.85f, -4.9f, 1.38f, 4);
        Lamp(0, .25f, 3.24f, 4.87f, 5, 6.2f);
        Lamp(0, 1.95f, 2.16f, -10.15f, 3.7f, 4.6f);
        Lamp(1, -5.8f, 14.05f, 24.5f, 59, 14);
        Lamp(1, 10, 15.2f, 22.94f, 57, 13);
        Lamp(1, 2.5f, 9, 18, 34, 13);
        Lamp(2, 6.12f, 2.8f, -7.45f, 9.9f, 5);
        Lamp(3, 1.57f, 3.98f, -9.67f, 7.6f, 6);
        Lamp(3, 1, 4.3f, 5.34f, 23, 11);
        Lamp(3, 3.9f, 5.9f, 24.9f, 1.7f, 4.9f);
        // Transfer a single diffuse bounce from dry land to nearby probes.
        // The separate output keeps this independent of traversal order.
        var bed = river.terrain.transform.Find("LowPolySurface").GetComponent<MeshCollider>();
        Physics.SyncTransforms();
        var projection = TownAtmosphere.LightProjection(sun);
        Vector3 origin = new(-20, -2, -15);
        const float cell = .625f;
        var indirect = new Vector4[field.Length];
        for (int k = 0; k < slices; ++k)
        for (int i = 0; i < width; ++i)
        {
            Vector3 p = origin + new Vector3(i + .5f, 0, k + .5f) * cell;
            p.y = bed.bounds.max.y + 1;
            if (!bed.Raycast(new Ray(p, Vector3.down), out var ground, Mathf.Infinity) ||
                ground.point.y <= river.waterLevel || ground.normal.y < .25f) continue;
            Vector3 uv = projection.MultiplyPoint3x4(ground.point);
            int x = Mathf.Clamp((int)(uv.x * Size), 0, Size - 1);
            int y = Mathf.Clamp((int)(uv.y * Size), 0, Size - 1);
            float lit = Mathf.InverseLerp(-.45f, -.04f, (uv.z - depth[x + y * Size]) * 192);
            int row = Mathf.Clamp(Mathf.FloorToInt((ground.point.y - origin.y) / cell), 0, height - 1);
            var energy = field[(k * height + row) * width + i];
            energy.w += lit * Mathf.Max(0, Vector3.Dot(ground.normal, sun)) * 1.8f;
            energy *= .26f * cell * cell / Mathf.PI;
            for (int z = Mathf.Max(k - 4, 0); z <= Mathf.Min(k + 4, slices - 1); ++z)
            for (int j = row; j <= Mathf.Min(row + 4, height - 1); ++j)
            for (int u = Mathf.Max(i - 4, 0); u <= Mathf.Min(i + 4, width - 1); ++u)
            {
                Vector3 offset = origin + new Vector3(u + .5f, j + .5f, z + .5f) * cell - ground.point;
                float r2 = offset.sqrMagnitude;
                if (r2 >= 9) continue;
                float cosine = Mathf.Max(0, Vector3.Dot(ground.normal, offset.normalized));
                float cutoff = 1 - r2 / 9;
                indirect[(z * height + j) * width + u] += energy * (cosine * cutoff * cutoff / (.32f + r2));
            }
        }
        var pixels = new Color32[field.Length];
        for (int i = 0; i < field.Length; i++)
        {
            var f = (field[i] + indirect[i]) * .25f;
            pixels[i] = new Color32(Byte(f.x), Byte(f.y), Byte(f.z), Byte(f.w));
        }
        const string path = Directory + "CottageBounce.asset";
        var lattice = AssetDatabase.LoadAssetAtPath<Texture3D>(path);
        if (!lattice)
        {
            lattice = new Texture3D(width, height, slices,
                UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,
                UnityEngine.Experimental.Rendering.TextureCreationFlags.None)
            {
                name = "CottageBounce", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            AssetDatabase.CreateAsset(lattice, path);
        }
        lattice.SetPixels32(pixels);
        lattice.Apply(false);
        EditorUtility.SetDirty(lattice);
        AssetDatabase.SaveAssetIfDirty(lattice);
    }

    internal static void BakeRiver(TownRiverWater river)
    {
        if (Application.isPlaying || !river || !river.terrain ||
            river.gameObject.scene.path != Settlement + ".unity") return;
        var surface = river.terrain.transform.Find("LowPolySurface");
        if (!surface || !surface.TryGetComponent<MeshCollider>(out var bed)) return;
        Physics.SyncTransforms();
        float top = bed.bounds.max.y + 1f;
        var depth = new float[Size * WaterHeight];
        var pixels = new Color32[depth.Length];
        // 12.5 cm per texel, matched to the visible bed (not the terrain heightmap).
        for (int z = 0; z < WaterHeight; z++)
        for (int x = 0; x < Size; x++)
        {
            var p = new Vector3((x + .5f) / 8 - 64, top, (z + .5f) / 8 - 36.5f);
            var ray = new Ray(p, Vector3.down);
            if (bed.Raycast(ray, out var hit, Mathf.Infinity))
                depth[z * Size + x] = Mathf.Clamp01(river.waterLevel - hit.point.y);
        }

        // Smooth the bank tangent over several metres. Opposite banks agree on
        // the downstream sign, including in the centre where the bed is level.
        float ChannelCenter(int x, int z)
        {
            int column = Mathf.Clamp(x, 0, Size - 1);
            float weighted = 0, sum = .001f;
            for (int row = Mathf.Max(z - 50, 0); row <= Mathf.Min(z + 50, WaterHeight - 1); row++)
            {
                float weight = depth[row * Size + column] * (51 - Mathf.Abs(row - z));
                weighted += (row - z) * weight;
                sum += weight;
            }
            return weighted / sum;
        }

        var random = new System.Random(10429);
        for (int z = 0; z < WaterHeight; z++)
        for (int x = 0; x < Size; x++)
        {
            int index = z * Size + x;
            float slope = depth[index] > 0 ? (ChannelCenter(x + 12, z) - ChannelCenter(x - 12, z)) / 24 : 0;
            float penumbra = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.65f, 2.7f, Mathf.Abs((x + .5f) / 8 - 68)));
            penumbra *= 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, 5, Mathf.Abs((z + .5f) / 8 - 29)));
            pixels[index] = new Color32(Byte(depth[index]), Byte(.5f + slope * .5f),
                (byte)random.Next(256), Byte(penumbra));
        }
        Write("RiverProfile", WaterHeight, pixels);
    }

    private static void Write(string name, int height, Color32[] pixels)
    {
        var texture = new Texture2D(Size, height, TextureFormat.RGBA32, false, true);
        texture.SetPixels32(pixels);
        texture.Apply(false);
        string path = Directory + name + ".png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.SaveAndReimport();
    }
}
