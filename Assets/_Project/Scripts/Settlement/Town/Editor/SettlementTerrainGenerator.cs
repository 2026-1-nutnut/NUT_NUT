using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 03_Settlement에 Terrain 지형과 둘레 숲을 만든다. 설정은 SettlementTerrainSettings 에셋에서 바꾼다.
// - 마을 영역(건물·구조물 Renderer + 스폰·상호작용 지점 + margin)은 y=0 평지, 바깥은 언덕.
// - Terrain Y를 baseDepth만큼 내려 마을 바닥이 y=0이 되게 한다(나중에 강을 팔 깊이).
// - 건물·지점·스폰은 옮기지 않는다. 기존 바닥 Plane은 비활성화만 한다.
public static class SettlementTerrainGenerator
{
    private const string SceneFileName = "03_Settlement.unity";
    private const string SettingsPath = "Assets/_Project/Scenes/03_Settlement/SettlementTerrainSettings.asset";
    private const string TerrainLitPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/TerrainLit.mat";
    // 지형 나무 원본: Pandazole Fall 나무. 줄기(루트)와 잎(자식)이 나뉘어 있어 Terrain이 그대로 못 그리므로
    // 한 메시로 합친 지형용 프리팹을 TerrainTreeFolder에 만들어 쓴다(원본 팩은 건드리지 않는다).
    private const string PandazolePrefabFolder = "Assets/Pandazole_Ultimate_Pack/Pandazole Nature Environment Pack/Prefabs";
    private const string PandazoleTreeSuffix = "_Fall";
    private const string TerrainTreeFolder = "Assets/_Project/Art/Environment/Town/TerrainTrees";

    [MenuItem("NutNut/Settlement/Terrain Generator Settings")]
    public static void SelectSettings()
    {
        Selection.activeObject = LoadOrCreateSettings();
    }

    public static SettlementTerrainSettings LoadOrCreateSettings()
    {
        var settings = AssetDatabase.LoadAssetAtPath<SettlementTerrainSettings>(SettingsPath);
        if (settings != null)
        {
            return settings;
        }

        EnsureFolder(System.IO.Path.GetDirectoryName(SettingsPath).Replace('\\', '/'));
        settings = ScriptableObject.CreateInstance<SettlementTerrainSettings>();
        FillDefaultTrees(settings);
        AssetDatabase.CreateAsset(settings, SettingsPath);
        AssetDatabase.SaveAssets();
        return settings;
    }

    // Pandazole Fall 나무를 지형용 프리팹으로 만들고(이미 있으면 다시 만듦) 나무 목록을 그것으로 채운다.
    public static string FillDefaultTrees(SettlementTerrainSettings settings)
    {
        List<GameObject> built = BuildPandazoleTerrainTrees(out string report);
        settings.treePrefabs.Clear();
        settings.treePrefabs.AddRange(built);
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        return report;
    }

    // Tree_XX_Fall 프리팹마다 모든 MeshFilter를 루트 기준으로 한 메시(머티리얼별 서브메시)로 합치고,
    // 루트에 MeshFilter·MeshRenderer·CapsuleCollider(줄기 기준)만 있는 지형용 프리팹을 저장한다.
    public static List<GameObject> BuildPandazoleTerrainTrees(out string report)
    {
        var result = new List<GameObject>();
        var log = new StringBuilder();
        if (!AssetDatabase.IsValidFolder(PandazolePrefabFolder))
        {
            report = $"Pandazole 프리팹 폴더가 없습니다: {PandazolePrefabFolder}";
            return result;
        }

        string meshFolder = TerrainTreeFolder + "/Meshes";
        EnsureFolder(meshFolder);

        var sources = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PandazolePrefabFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (name.StartsWith("Tree_") && name.EndsWith(PandazoleTreeSuffix))
            {
                sources.Add(path);
            }
        }

        sources.Sort(System.StringComparer.Ordinal);
        foreach (string sourcePath in sources)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            GameObject prefab = BuildTerrainTree(source, meshFolder, log);
            if (prefab != null)
            {
                result.Add(prefab);
            }
        }

        AssetDatabase.SaveAssets();

        // 메시를 새로 만들었으므로 메모리의 프리팹이 옛 메시를 가리키지 않게 다시 불러온다.
        var paths = new List<string>();
        foreach (GameObject prefab in result)
        {
            paths.Add(AssetDatabase.GetAssetPath(prefab));
        }

        result.Clear();
        foreach (string path in paths)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            result.Add(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        }

        log.Insert(0, $"지형용 나무 {result.Count}/{sources.Count}종 생성: {TerrainTreeFolder}\n");
        report = log.ToString();
        return result;
    }

    private static GameObject BuildTerrainTree(GameObject source, string meshFolder, StringBuilder log)
    {
        Matrix4x4 toRoot = source.transform.worldToLocalMatrix;
        var groups = new List<KeyValuePair<Material, List<CombineInstance>>>();
        Bounds trunk = default;
        bool hasTrunk = false;

        foreach (MeshFilter filter in source.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            Mesh mesh = filter.sharedMesh;
            if (renderer == null || mesh == null)
            {
                continue;
            }

            Matrix4x4 matrix = toRoot * filter.transform.localToWorldMatrix;
            Material[] materials = renderer.sharedMaterials;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                Material material = materials.Length > 0 ? materials[Mathf.Min(sub, materials.Length - 1)] : null;
                int index = groups.FindIndex(g => g.Key == material);
                if (index < 0)
                {
                    groups.Add(new KeyValuePair<Material, List<CombineInstance>>(material, new List<CombineInstance>()));
                    index = groups.Count - 1;
                }

                groups[index].Value.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = matrix });
            }

            // 루트 메시를 줄기로 보고 콜라이더 크기를 정한다.
            if (filter.transform == source.transform)
            {
                trunk = mesh.bounds;
                hasTrunk = true;
            }
        }

        if (groups.Count == 0)
        {
            log.AppendLine($"건너뜀(메시 없음): {source.name}");
            return null;
        }

        // 머티리얼별로 합친 뒤, 그것들을 서브메시로 묶는다.
        var parts = new CombineInstance[groups.Count];
        var partMeshes = new List<Mesh>();
        for (int i = 0; i < groups.Count; i++)
        {
            var part = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            part.CombineMeshes(groups[i].Value.ToArray(), true, true);
            partMeshes.Add(part);
            parts[i] = new CombineInstance { mesh = part, subMeshIndex = 0, transform = Matrix4x4.identity };
        }

        // 인덱스 형식은 합치기 전에 정한다(합친 뒤 바꾸면 삼각형이 사라진다).
        int totalVertices = 0;
        foreach (Mesh part in partMeshes)
        {
            totalVertices += part.vertexCount;
        }

        var combined = new Mesh
        {
            name = source.name + "_Terrain",
            indexFormat = totalVertices < 65535 ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32
        };
        combined.CombineMeshes(parts, false, false);
        combined.RecalculateBounds();
        if (combined.GetIndexCount(0) == 0)
        {
            log.AppendLine($"주의: {source.name} 합친 메시에 삼각형이 없습니다.");
        }
        foreach (Mesh part in partMeshes)
        {
            Object.DestroyImmediate(part);
        }

        // 메시 에셋은 매번 새로 만든다(기존 에셋에 CopySerialized로 덮으면 GPU 인덱스 버퍼가 비는 문제가 있었다).
        // 메시를 참조하는 것은 아래에서 다시 저장하는 지형용 프리팹뿐이라 메시 GUID가 바뀌어도 된다.
        string meshPath = $"{meshFolder}/{source.name}_Terrain.asset";
        if (AssetDatabase.LoadMainAssetAtPath(meshPath) != null)
        {
            AssetDatabase.DeleteAsset(meshPath);
        }

        AssetDatabase.CreateAsset(combined, meshPath);
        Mesh meshAsset = combined;

        var go = new GameObject(source.name + "_Terrain");
        try
        {
            go.AddComponent<MeshFilter>().sharedMesh = meshAsset;
            var materialsOut = new Material[groups.Count];
            for (int i = 0; i < groups.Count; i++)
            {
                materialsOut[i] = groups[i].Key;
            }

            go.AddComponent<MeshRenderer>().sharedMaterials = materialsOut;

            // 줄기 기준 캡슐. Terrain 나무 충돌은 루트 CapsuleCollider만 쓴다.
            Bounds b = hasTrunk ? trunk : meshAsset.bounds;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = Mathf.Clamp(Mathf.Min(b.size.x, b.size.z) * 0.35f, 0.15f, 0.6f);
            capsule.height = Mathf.Max(b.size.y, capsule.radius * 2f);
            capsule.center = new Vector3(0f, b.min.y + capsule.height * 0.5f, 0f);

            string prefabPath = $"{TerrainTreeFolder}/PF_TerrainTree_{source.name}.prefab";
            return PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    // ---------------------------------------------------------------- 생성

    public static string Generate(SettlementTerrainSettings s)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.EndsWith(SceneFileName))
        {
            throw new System.InvalidOperationException($"{SceneFileName}을 열고 실행하세요. 현재 씬: {scene.path}");
        }

        var log = new StringBuilder();
        var rng = new System.Random(s.seed);

        // 1. 마을 영역
        CollectVillage(s, scene, out Rect villageRaw, out List<Bounds> structureBounds, out List<Vector3> points, out int structureCount);
        Rect village = Rect.MinMaxRect(villageRaw.xMin - s.villageMargin, villageRaw.yMin - s.villageMargin,
            villageRaw.xMax + s.villageMargin, villageRaw.yMax + s.villageMargin);
        List<Rect> flatRects = CollectFlatZones(s, scene);

        // 2. Terrain 크기·위치
        float width = village.width + s.forestThickness * 2f;
        float length = village.height + s.forestThickness * 2f;
        float maxHeight = s.baseDepth + s.hillHeight + s.noiseAmplitude + 1f;
        var origin = new Vector3(village.xMin - s.forestThickness, -s.baseDepth, village.yMin - s.forestThickness);

        Terrain terrain = FindOrCreateTerrain(s, scene, log);
        TerrainData data = LoadOrCreateTerrainData(s);
        int resolution = Mathf.ClosestPowerOfTwo(Mathf.Max(33, s.heightmapResolution) - 1) + 1;
        data.heightmapResolution = resolution;
        data.alphamapResolution = 256;
        data.baseMapResolution = 512;
        data.size = new Vector3(width, maxHeight, length);

        Undo.RecordObject(terrain.transform, "Settlement Terrain");
        terrain.transform.SetPositionAndRotation(origin, Quaternion.identity);
        terrain.transform.localScale = Vector3.one;
        Undo.RecordObject(terrain, "Settlement Terrain");
        terrain.terrainData = data;
        terrain.drawInstanced = true;
        terrain.treeDistance = 400f;
        // 나무 셰이더가 Nature/Soft Occlusion이 아니라 빌보드가 제대로 안 나오므로, 빌보드로 바뀌지 않게 최대로 둔다.
        // (등록할 때 나오는 "must use the Nature/Soft Occlusion shader" 경고는 이 설정이면 화면에 영향이 없다.)
        terrain.treeBillboardDistance = 2000f;
        var litMaterial = AssetDatabase.LoadAssetAtPath<Material>(TerrainLitPath);
        if (litMaterial != null)
        {
            terrain.materialTemplate = litMaterial;
        }

        var collider = terrain.GetComponent<TerrainCollider>();
        if (collider == null)
        {
            collider = Undo.AddComponent<TerrainCollider>(terrain.gameObject);
        }

        Undo.RecordObject(collider, "Settlement Terrain");
        collider.terrainData = data;
        // Enable Tree Colliders는 공개 API가 없어 직렬화 필드로 켠다.
        var colliderSo = new SerializedObject(collider);
        SerializedProperty treeColliders = colliderSo.FindProperty("m_EnableTreeColliders");
        if (treeColliders != null)
        {
            treeColliders.boolValue = s.treeColliders;
            colliderSo.ApplyModifiedProperties();
        }
        else
        {
            log.AppendLine("주의: TerrainCollider에서 m_EnableTreeColliders를 찾지 못해 Enable Tree Colliders를 켜지 못했습니다.");
        }

        // 3. 높이·바닥 색
        Vector2 cameraForward = CameraForwardXZ();
        var shape = new HeightShape(s, village, flatRects, cameraForward);
        WriteHeights(data, origin, shape);
        WriteLayers(s, data, origin, shape);

        // 4. 나무
        List<GameObject> validTrees = ValidTreePrefabs(s, log);
        var prototypes = new TreePrototype[validTrees.Count];
        for (int i = 0; i < validTrees.Count; i++)
        {
            prototypes[i] = new TreePrototype { prefab = validTrees[i] };
        }

        data.treePrototypes = prototypes;
        data.RefreshPrototypes();
        int treeCount = PlaceTrees(s, data, origin, village, flatRects, structureBounds, points, validTrees.Count, rng);

        // 5. 로우폴리 메시(보이는 바닥)
        ApplyLowPoly(s, terrain, log);

        // 6. 기존 바닥 Plane 비활성화
        foreach (GameObject plane in FindByNames(scene, s.groundPlaneNames))
        {
            if (plane.activeSelf)
            {
                Undo.RecordObject(plane, "Settlement Terrain");
                plane.SetActive(false);
                log.AppendLine($"바닥 Plane 비활성화: {plane.name}");
            }
        }

        EditorUtility.SetDirty(data);
        EditorUtility.SetDirty(terrain);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);

        log.Insert(0,
            $"[SettlementTerrain] 생성 완료\n" +
            $"Terrain '{terrain.name}' 위치 {origin} 크기 W{width:0.#} x L{length:0.#} x H{maxHeight:0.#} (높이맵 {resolution})\n" +
            $"마을 영역(raw) x {villageRaw.xMin:0.#}~{villageRaw.xMax:0.#}, z {villageRaw.yMin:0.#}~{villageRaw.yMax:0.#} / 구조물 {structureCount}개, 지점 {points.Count}개\n" +
            $"마을 평지(margin {s.villageMargin}) x {village.xMin:0.#}~{village.xMax:0.#}, z {village.yMin:0.#}~{village.yMax:0.#}\n" +
            $"평지 유지 구역 {flatRects.Count}개: {string.Join(", ", flatRects.ConvertAll(r => $"x {r.xMin:0.#}~{r.xMax:0.#} z {r.yMin:0.#}~{r.yMax:0.#}"))}\n" +
            $"카메라 방향(XZ) {cameraForward}\n" +
            $"나무 {treeCount}그루 / 프로토타입 {validTrees.Count}종 / 제외: 마을+{s.treeInnerGap}m, 구조물+{s.structureClearance}m, 지점 반경 {s.pointClearance}m, 간격 {s.treeMinSpacing}m\n");
        string result = log.ToString();
        Debug.Log(result);
        return result;
    }

    // ---------------------------------------------------------------- 초기화

    public static string ResetTerrain(SettlementTerrainSettings s)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.EndsWith(SceneFileName))
        {
            throw new System.InvalidOperationException($"{SceneFileName}을 열고 실행하세요. 현재 씬: {scene.path}");
        }

        var log = new StringBuilder("[SettlementTerrain] 초기화\n");
        foreach (Terrain terrain in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (terrain.gameObject.scene == scene && terrain.name == s.terrainName)
            {
                log.AppendLine($"Terrain 삭제(Undo 가능): {terrain.name}");
                Undo.DestroyObjectImmediate(terrain.gameObject);
            }
        }

        foreach (GameObject plane in FindByNames(scene, s.groundPlaneNames))
        {
            if (!plane.activeSelf)
            {
                Undo.RecordObject(plane, "Settlement Terrain Reset");
                plane.SetActive(true);
                log.AppendLine($"바닥 Plane 다시 켬: {plane.name}");
            }
        }

        string dataPath = DataPath(s);
        if (AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath) != null)
        {
            AssetDatabase.DeleteAsset(dataPath);
            log.AppendLine($"TerrainData 삭제: {dataPath}");
        }

        string lowPolyPath = LowPolyMeshPath(s);
        if (AssetDatabase.LoadMainAssetAtPath(lowPolyPath) != null)
        {
            AssetDatabase.DeleteAsset(lowPolyPath);
            log.AppendLine($"로우폴리 메시 삭제: {lowPolyPath}");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        string result = log.ToString();
        Debug.Log(result);
        return result;
    }

    // ---------------------------------------------------------------- 마을 영역

    // 언덕이 시작되는 마을 평지 영역(건물·상호작용 지점·스폰 위치 + villageMargin). 경계벽 생성(TownBoundaryWalls_TEMP)이 쓴다.
    internal static Rect VillageFlatRect(SettlementTerrainSettings s, Scene scene)
    {
        CollectVillage(s, scene, out Rect raw, out _, out _, out _);
        return Rect.MinMaxRect(raw.xMin - s.villageMargin, raw.yMin - s.villageMargin, raw.xMax + s.villageMargin, raw.yMax + s.villageMargin);
    }

    private static void CollectVillage(SettlementTerrainSettings s, Scene scene, out Rect rect,
        out List<Bounds> structures, out List<Vector3> points, out int structureCount)
    {
        structures = new List<Bounds>();
        points = new List<Vector3>();
        structureCount = 0;
        var excluded = new HashSet<string>(s.excludedRoots);
        var extra = new HashSet<string>(s.extraStructureRoots);

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (excluded.Contains(root.name) || !root.activeInHierarchy)
            {
                continue;
            }

            bool isStructure = extra.Contains(root.name);
            if (!isStructure && PrefabUtility.IsAnyPrefabInstanceRoot(root))
            {
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
                foreach (string folder in s.structurePrefabFolders)
                {
                    if (!string.IsNullOrEmpty(folder) && path.StartsWith(folder))
                    {
                        isStructure = true;
                        break;
                    }
                }
            }

            if (!isStructure)
            {
                continue;
            }

            bool any = false;
            Bounds b = default;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r.bounds.size == Vector3.zero)
                {
                    continue;
                }

                if (!any)
                {
                    b = r.bounds;
                    any = true;
                }
                else
                {
                    b.Encapsulate(r.bounds);
                }
            }

            if (any)
            {
                structures.Add(b);
                structureCount++;
            }
        }

        foreach (TownInteractable interactable in Object.FindObjectsByType<TownInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (interactable.gameObject.scene == scene && !excluded.Contains(interactable.transform.root.name))
            {
                points.Add(interactable.transform.position);
            }
        }

        foreach (GameObject spawn in FindByNames(scene, s.spawnPointNames))
        {
            if (!excluded.Contains(spawn.transform.root.name))
            {
                points.Add(spawn.transform.position);
            }
        }

        float xMin = float.MaxValue, zMin = float.MaxValue, xMax = float.MinValue, zMax = float.MinValue;
        foreach (Bounds b in structures)
        {
            xMin = Mathf.Min(xMin, b.min.x); xMax = Mathf.Max(xMax, b.max.x);
            zMin = Mathf.Min(zMin, b.min.z); zMax = Mathf.Max(zMax, b.max.z);
        }

        foreach (Vector3 p in points)
        {
            xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
            zMin = Mathf.Min(zMin, p.z); zMax = Mathf.Max(zMax, p.z);
        }

        if (xMin > xMax)
        {
            throw new System.InvalidOperationException("마을 영역을 계산할 건물·지점을 찾지 못했습니다. structurePrefabFolders / extraStructureRoots를 확인하세요.");
        }

        rect = Rect.MinMaxRect(xMin, zMin, xMax, zMax);
    }

    private static List<Rect> CollectFlatZones(SettlementTerrainSettings s, Scene scene)
    {
        var rects = new List<Rect>();
        foreach (SettlementTerrainSettings.FlatZone zone in s.flatZones)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != zone.rootName)
                {
                    continue;
                }

                bool any = false;
                Bounds b = default;
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer || r.bounds.size == Vector3.zero)
                    {
                        continue;
                    }

                    if (!any) { b = r.bounds; any = true; } else { b.Encapsulate(r.bounds); }
                }

                if (any)
                {
                    rects.Add(Rect.MinMaxRect(b.min.x - zone.padding, b.min.z - zone.padding, b.max.x + zone.padding, b.max.z + zone.padding));
                }
            }
        }

        return rects;
    }

    // ---------------------------------------------------------------- 높이

    private sealed class HeightShape
    {
        private readonly SettlementTerrainSettings s;
        private readonly Rect village;
        private readonly List<Rect> flats;
        private readonly Vector2 cameraForward;
        private readonly float noiseX, noiseZ;
        private const float FlatBlend = 2f;

        public HeightShape(SettlementTerrainSettings settings, Rect village, List<Rect> flats, Vector2 cameraForward)
        {
            s = settings;
            this.village = village;
            this.flats = flats;
            this.cameraForward = cameraForward;
            var rng = new System.Random(settings.seed ^ 0x5bd1e995);
            noiseX = (float)rng.NextDouble() * 1000f;
            noiseZ = (float)rng.NextDouble() * 1000f;
        }

        // 0 = 마을 평지, 1 = 언덕 최대.
        public float HillMask(float x, float z)
        {
            float dx = Mathf.Max(village.xMin - x, 0f, x - village.xMax);
            float dz = Mathf.Max(village.yMin - z, 0f, z - village.yMax);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / s.slopeWidth));
        }

        // 마을 바닥(y=0) 기준 높이(m).
        public float Height(float x, float z)
        {
            float mask = HillMask(x, z);
            float h = 0f;
            if (mask > 0f)
            {
                Vector2 dir = new Vector2(x - village.center.x, z - village.center.y);
                float t = dir.sqrMagnitude > 0.0001f ? (Vector2.Dot(dir.normalized, cameraForward) + 1f) * 0.5f : 0.5f;
                float side = Mathf.Lerp(s.cameraSideHeightRatio, 1f, Mathf.SmoothStep(0f, 1f, t));
                float noise = (Mathf.PerlinNoise(x * s.noiseScale + noiseX, z * s.noiseScale + noiseZ) * 2f - 1f) * s.noiseAmplitude;
                h = Mathf.Max(0f, mask * (s.hillHeight * side + noise));
            }

            for (int i = 0; i < flats.Count; i++)
            {
                float w = FlatWeight(flats[i], x, z);
                if (w > 0f)
                {
                    h = Mathf.Lerp(h, s.flatZones[Mathf.Min(i, s.flatZones.Count - 1)].height, w);
                }
            }

            return h;
        }

        public bool InFlatZone(float x, float z)
        {
            foreach (Rect r in flats)
            {
                if (FlatWeight(r, x, z) > 0f)
                {
                    return true;
                }
            }

            return false;
        }

        private static float FlatWeight(Rect r, float x, float z)
        {
            float dx = Mathf.Max(r.xMin - x, 0f, x - r.xMax);
            float dz = Mathf.Max(r.yMin - z, 0f, z - r.yMax);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / FlatBlend));
        }
    }

    private static void WriteHeights(TerrainData data, Vector3 origin, HeightShape shape)
    {
        int res = data.heightmapResolution;
        Vector3 size = data.size;
        float baseDepth = -origin.y;
        var heights = new float[res, res];
        for (int iz = 0; iz < res; iz++)
        {
            float z = origin.z + size.z * iz / (res - 1);
            for (int ix = 0; ix < res; ix++)
            {
                float x = origin.x + size.x * ix / (res - 1);
                heights[iz, ix] = Mathf.Clamp01((baseDepth + shape.Height(x, z)) / size.y);
            }
        }

        data.SetHeights(0, 0, heights);
    }

    private static void WriteLayers(SettlementTerrainSettings s, TerrainData data, Vector3 origin, HeightShape shape)
    {
        TerrainLayer floor = LoadOrCreateLayer(s, "Settlement_TerrainLayer_VillageFloor", s.villageFloorColor);
        TerrainLayer hill = LoadOrCreateLayer(s, "Settlement_TerrainLayer_Hill", s.hillColor);
        data.terrainLayers = new[] { floor, hill };

        int res = data.alphamapResolution;
        Vector3 size = data.size;
        var maps = new float[res, res, 2];
        for (int iz = 0; iz < res; iz++)
        {
            float z = origin.z + size.z * (iz + 0.5f) / res;
            for (int ix = 0; ix < res; ix++)
            {
                float x = origin.x + size.x * (ix + 0.5f) / res;
                float w = shape.InFlatZone(x, z) ? 0f : Mathf.Clamp01(shape.HillMask(x, z) * 2f);
                maps[iz, ix, 0] = 1f - w;
                maps[iz, ix, 1] = w;
            }
        }

        data.SetAlphamaps(0, 0, maps);
    }

    // ---------------------------------------------------------------- 나무

    private static List<GameObject> ValidTreePrefabs(SettlementTerrainSettings s, StringBuilder log)
    {
        var valid = new List<GameObject>();
        int noCapsule = 0;
        foreach (GameObject prefab in s.treePrefabs)
        {
            if (prefab == null || valid.Contains(prefab))
            {
                continue;
            }

            bool lod = prefab.GetComponent<LODGroup>() != null;
            bool rootMesh = prefab.GetComponent<MeshRenderer>() != null && prefab.GetComponent<MeshFilter>() != null;
            int renderers = prefab.GetComponentsInChildren<Renderer>(true).Length;
            if (!lod && !(rootMesh && renderers == 1))
            {
                log.AppendLine($"나무 건너뜀(루트에 MeshRenderer 하나 또는 LODGroup이 아님): {prefab.name}");
                continue;
            }

            if (prefab.GetComponent<CapsuleCollider>() == null)
            {
                noCapsule++;
            }

            valid.Add(prefab);
        }

        if (noCapsule > 0)
        {
            log.AppendLine($"주의: 나무 {noCapsule}/{valid.Count}종은 루트 CapsuleCollider가 없어 Enable Tree Colliders를 켜도 충돌하지 않습니다.");
        }

        return valid;
    }

    private static int PlaceTrees(SettlementTerrainSettings s, TerrainData data, Vector3 origin, Rect village,
        List<Rect> flats, List<Bounds> structures, List<Vector3> points, int prototypeCount, System.Random rng)
    {
        if (prototypeCount == 0)
        {
            data.SetTreeInstances(new TreeInstance[0], false);
            return 0;
        }

        Vector3 size = data.size;
        const float edge = 1f;
        Rect inner = Rect.MinMaxRect(village.xMin - s.treeInnerGap, village.yMin - s.treeInnerGap,
            village.xMax + s.treeInnerGap, village.yMax + s.treeInnerGap);
        float bandArea = size.x * size.z - inner.width * inner.height;
        int target = Mathf.Max(0, Mathf.RoundToInt(bandArea / 100f * s.treeDensity));

        var placed = new List<Vector2>();
        var trees = new List<TreeInstance>();
        float minSq = s.treeMinSpacing * s.treeMinSpacing;
        float pointSq = s.pointClearance * s.pointClearance;
        int attempts = target * 30;
        for (int a = 0; a < attempts && trees.Count < target; a++)
        {
            float x = origin.x + edge + (float)rng.NextDouble() * (size.x - edge * 2f);
            float z = origin.z + edge + (float)rng.NextDouble() * (size.z - edge * 2f);
            if (inner.Contains(new Vector2(x, z)) || InAnyRect(flats, x, z, 2f) || NearStructure(structures, x, z, s.structureClearance))
            {
                continue;
            }

            bool blocked = false;
            foreach (Vector3 p in points)
            {
                if ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < pointSq) { blocked = true; break; }
            }

            if (!blocked)
            {
                foreach (Vector2 q in placed)
                {
                    if ((q.x - x) * (q.x - x) + (q.y - z) * (q.y - z) < minSq) { blocked = true; break; }
                }
            }

            if (blocked)
            {
                continue;
            }

            float nx = (x - origin.x) / size.x;
            float nz = (z - origin.z) / size.z;
            float scale = Mathf.Lerp(s.treeScaleRange.x, s.treeScaleRange.y, (float)rng.NextDouble());
            trees.Add(new TreeInstance
            {
                prototypeIndex = rng.Next(prototypeCount),
                position = new Vector3(nx, data.GetInterpolatedHeight(nx, nz) / size.y, nz),
                widthScale = scale,
                heightScale = scale,
                rotation = (float)(rng.NextDouble() * Mathf.PI * 2f),
                color = Color.white,
                lightmapColor = Color.white
            });
            placed.Add(new Vector2(x, z));
        }

        data.SetTreeInstances(trees.ToArray(), true);
        return trees.Count;
    }

    private static bool InAnyRect(List<Rect> rects, float x, float z, float pad)
    {
        foreach (Rect r in rects)
        {
            if (x > r.xMin - pad && x < r.xMax + pad && z > r.yMin - pad && z < r.yMax + pad)
            {
                return true;
            }
        }

        return false;
    }

    private static bool NearStructure(List<Bounds> structures, float x, float z, float pad)
    {
        foreach (Bounds b in structures)
        {
            if (x > b.min.x - pad && x < b.max.x + pad && z > b.min.z - pad && z < b.max.z + pad)
            {
                return true;
            }
        }

        return false;
    }

    // ---------------------------------------------------------------- 로우폴리 메시

    private const string LowPolyChildName = "LowPolySurface";

    private static string LowPolyMeshPath(SettlementTerrainSettings s) => $"{s.outputFolder}/Settlement_TerrainLowPoly_Mesh.asset";

    // 지금 Terrain 높이맵(브러시로 다듬은 결과 포함)으로 로우폴리 메시만 다시 만든다.
    public static string RebuildLowPoly(SettlementTerrainSettings s)
    {
        Terrain terrain = FindSettlementTerrain(s);
        var log = new StringBuilder();
        ApplyLowPoly(s, terrain, log);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        AssetDatabase.SaveAssets();
        string result = "[SettlementTerrain] 로우폴리 메시 갱신\n" + log;
        Debug.Log(result);
        return result;
    }

    // 브러시 작업용: Terrain 원본 바닥과 로우폴리 메시 중 무엇을 보일지 바꾼다.
    public static string ToggleSculptView(SettlementTerrainSettings s)
    {
        Terrain terrain = FindSettlementTerrain(s);
        Transform child = terrain.transform.Find(LowPolyChildName);
        bool showTerrain = !terrain.drawHeightmap;
        Undo.RecordObject(terrain, "Toggle sculpt view");
        terrain.drawHeightmap = showTerrain;
        if (child != null)
        {
            Undo.RecordObject(child.gameObject, "Toggle sculpt view");
            child.gameObject.SetActive(!showTerrain);
        }

        // 로우폴리 충돌체는 메시와 함께 꺼지므로, 원본을 보는 동안에는 Terrain 충돌을 켠다.
        SetTerrainColliderEnabled(terrain, showTerrain || child == null);

        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        return showTerrain ? "Terrain 원본 보기(브러시 작업용). 끝나면 [로우폴리 메시 다시 만들기]를 누르세요." : "로우폴리 메시 보기";
    }

    private static Terrain FindSettlementTerrain(SettlementTerrainSettings s)
    {
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name == s.terrainName && t.gameObject.scene == SceneManager.GetActiveScene())
            {
                return t;
            }
        }

        throw new System.InvalidOperationException($"'{s.terrainName}' Terrain이 없습니다. 먼저 [생성 / 재생성]을 누르세요.");
    }

    private static void ApplyLowPoly(SettlementTerrainSettings s, Terrain terrain, StringBuilder log)
    {
        Transform existing = terrain.transform.Find(LowPolyChildName);
        if (!s.lowPolyMesh)
        {
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            Undo.RecordObject(terrain, "Settlement Terrain");
            terrain.drawHeightmap = true;
            SetTerrainColliderEnabled(terrain, true);
            TerrainData heightData = terrain.terrainData;
            SnapTreesToHeights(terrain, (x, z) => heightData.GetInterpolatedHeight(x / heightData.size.x, z / heightData.size.z));
            log.AppendLine("로우폴리 메시 끔: Terrain 바닥·충돌을 그대로 쓰고 나무를 높이맵에 맞춥니다.");
            return;
        }

        TerrainData data = terrain.terrainData;
        Vector3 size = data.size;
        int cellsX = Mathf.Max(2, Mathf.RoundToInt(size.x / s.lowPolyCellSize));
        int cellsZ = Mathf.Max(2, Mathf.RoundToInt(size.z / s.lowPolyCellSize));
        float cellX = size.x / cellsX;
        float cellZ = size.z / cellsZ;
        float[,,] alpha = data.alphamapLayers > 0 ? data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight) : null;
        var rng = new System.Random(s.seed ^ 0x2c1b3c6d);

        // 격자 꼭짓점(Terrain 로컬). 언덕 안쪽 꼭짓점만 가로로 흔들고, 높이는 그 자리의 Terrain 높이를 쓴다.
        var grid = new Vector3[cellsX + 1, cellsZ + 1];
        for (int iz = 0; iz <= cellsZ; iz++)
        {
            for (int ix = 0; ix <= cellsX; ix++)
            {
                float x = ix * cellX;
                float z = iz * cellZ;
                bool edge = ix == 0 || iz == 0 || ix == cellsX || iz == cellsZ;
                if (!edge && s.lowPolyJitter > 0f && FloorWeight(alpha, x / size.x, z / size.z) < 0.01f)
                {
                    x += ((float)rng.NextDouble() * 2f - 1f) * s.lowPolyJitter * cellX;
                    z += ((float)rng.NextDouble() * 2f - 1f) * s.lowPolyJitter * cellZ;
                }

                grid[ix, iz] = new Vector3(x, data.GetInterpolatedHeight(x / size.x, z / size.z), z);
            }
        }

        // 면마다 꼭짓점을 따로 둬서(공유하지 않음) 면이 각져 보이게 한다. 서브메시: 0 마을 바닥, 1 언덕, 2 경사면.
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var subs = new[] { new List<int>(), new List<int>(), new List<int>() };
        float slopeCos = Mathf.Cos(s.slopeAngle * Mathf.Deg2Rad);
        int[] faceCounts = new int[3];

        void AddTri(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (n.y < 0f)
            {
                n = -n;
                (b, c) = (c, b);
            }

            Vector3 center = (a + b + c) / 3f;
            int sub;
            if (FloorWeight(alpha, center.x / size.x, center.z / size.z) > 0.5f)
            {
                sub = 0;
            }
            else
            {
                sub = n.y < slopeCos ? 2 : 1;
            }

            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            subs[sub].Add(start); subs[sub].Add(start + 1); subs[sub].Add(start + 2);
            faceCounts[sub]++;
        }

        for (int iz = 0; iz < cellsZ; iz++)
        {
            for (int ix = 0; ix < cellsX; ix++)
            {
                Vector3 p00 = grid[ix, iz], p10 = grid[ix + 1, iz], p01 = grid[ix, iz + 1], p11 = grid[ix + 1, iz + 1];
                if (((ix + iz) & 1) == 0)
                {
                    AddTri(p00, p01, p11);
                    AddTri(p00, p11, p10);
                }
                else
                {
                    AddTri(p00, p01, p10);
                    AddTri(p01, p11, p10);
                }
            }
        }

        var mesh = new Mesh { name = "Settlement_TerrainLowPoly", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        // Meter-based UVs keep the painted paths aligned when the terrain is resculpted or resized.
        Vector3 origin = terrain.transform.position;
        mesh.SetUVs(0, vertices.ConvertAll(v => new Vector2(origin.x + v.x, origin.z + v.z)));
        mesh.subMeshCount = 3;
        for (int i = 0; i < 3; i++)
        {
            mesh.SetTriangles(subs[i], i);
        }

        mesh.RecalculateBounds();

        // 메시 에셋은 새로 만든다(덮어쓰기는 GPU 버퍼 문제가 있었다).
        EnsureFolder(s.outputFolder);
        string meshPath = LowPolyMeshPath(s);
        if (AssetDatabase.LoadMainAssetAtPath(meshPath) != null)
        {
            AssetDatabase.DeleteAsset(meshPath);
        }

        AssetDatabase.CreateAsset(mesh, meshPath);

        Material floorMat = LoadOrCreateMatteMaterial(s, "Settlement_LowPoly_VillageFloor", s.villageFloorColor);
        Material hillMat = LoadOrCreateMatteMaterial(s, "Settlement_LowPoly_Hill", s.hillColor);
        Material slopeMat = LoadOrCreateMatteMaterial(s, "Settlement_LowPoly_Slope", s.slopeColor);

        GameObject child;
        if (existing != null)
        {
            child = existing.gameObject;
            Undo.RecordObject(child, "Settlement Terrain");
            child.SetActive(true);
        }
        else
        {
            child = new GameObject(LowPolyChildName, typeof(MeshFilter), typeof(MeshRenderer));
            Undo.RegisterCreatedObjectUndo(child, "Settlement Terrain");
            child.transform.SetParent(terrain.transform, false);
            child.layer = terrain.gameObject.layer;
        }

        child.transform.localPosition = Vector3.zero;
        child.transform.localRotation = Quaternion.identity;
        child.transform.localScale = Vector3.one;
        var filter = child.GetComponent<MeshFilter>();
        var renderer = child.GetComponent<MeshRenderer>();
        Undo.RecordObject(filter, "Settlement Terrain");
        Undo.RecordObject(renderer, "Settlement Terrain");
        filter.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        renderer.sharedMaterials = new[] { floorMat, hillMat, slopeMat };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        renderer.receiveShadows = true;

        Undo.RecordObject(terrain, "Settlement Terrain");
        terrain.drawHeightmap = false;

        // 충돌도 보이는 로우폴리 면으로 한다. 높이맵 충돌을 쓰면 면이 각진 만큼(최대 2m 남짓) 캐릭터가 뜨거나 파묻힌다.
        MeshCollider meshCollider = child.GetComponent<MeshCollider>();
        if (meshCollider == null)
        {
            meshCollider = Undo.AddComponent<MeshCollider>(child);
        }

        Undo.RecordObject(meshCollider, "Settlement Terrain");
        meshCollider.sharedMesh = filter.sharedMesh;
        var river = Object.FindFirstObjectByType<TownRiverWater>();
        if (river != null && river.terrain == terrain) SettlementRiverbankBaker.Bake(river);
        SettlementGroundTransitionBaker.Bake(s, terrain, renderer.sharedMaterials);
        SetTerrainColliderEnabled(terrain, false);

        // 나무도 로우폴리 면 높이에 맞춰 세우고, 꺼진 TerrainCollider 대신 나무 충돌체를 따로 만든다.
        int snapped = SnapTreesToHeights(terrain, (x, z) => LowPolyHeightAt(vertices, x, z, data, size));
        int treeColliders = s.treeColliders ? BuildTreeColliders(terrain, child.transform) : RemoveTreeColliders(child.transform);

        log.AppendLine($"로우폴리 메시: 칸 {cellsX}x{cellsZ} ({cellX:0.##}x{cellZ:0.##}m), 면 {faceCounts[0] + faceCounts[1] + faceCounts[2]}개 " +
            $"(마을 {faceCounts[0]}, 언덕 {faceCounts[1]}, 경사 {faceCounts[2]}), 꼭짓점 {vertices.Count}. Terrain 바닥 그리기·충돌 끔(MeshCollider 사용). " +
            $"나무 {snapped}그루를 로우폴리 높이에 맞춤, 나무 충돌체 {treeColliders}개.");
    }

    private const string TreeCollidersName = "TreeColliders";

    private static void SetTerrainColliderEnabled(Terrain terrain, bool enabled)
    {
        TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();
        if (terrainCollider != null && terrainCollider.enabled != enabled)
        {
            Undo.RecordObject(terrainCollider, "Settlement Terrain");
            terrainCollider.enabled = enabled;
        }
    }

    // 로우폴리 메시(Terrain 로컬, 면마다 꼭짓점 3개) 위 (x, z)의 높이. 면 밖이면 높이맵 값을 쓴다.
    private static float LowPolyHeightAt(List<Vector3> vertices, float x, float z, TerrainData data, Vector3 size)
    {
        for (int i = 0; i + 2 < vertices.Count; i += 3)
        {
            Vector3 a = vertices[i], b = vertices[i + 1], c = vertices[i + 2];
            if (x < Mathf.Min(a.x, b.x, c.x) - 0.001f || x > Mathf.Max(a.x, b.x, c.x) + 0.001f ||
                z < Mathf.Min(a.z, b.z, c.z) - 0.001f || z > Mathf.Max(a.z, b.z, c.z) + 0.001f)
            {
                continue;
            }

            float det = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(det) < 1e-6f)
            {
                continue;
            }

            float w1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / det;
            float w2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / det;
            float w3 = 1f - w1 - w2;
            const float eps = -0.0001f;
            if (w1 >= eps && w2 >= eps && w3 >= eps)
            {
                return w1 * a.y + w2 * b.y + w3 * c.y;
            }
        }

        return data.GetInterpolatedHeight(x / size.x, z / size.z);
    }

    // 나무 높이를 heightAt(Terrain 로컬 x, z → 로컬 높이)에 맞춘다.
    private static int SnapTreesToHeights(Terrain terrain, System.Func<float, float, float> heightAt)
    {
        TerrainData data = terrain.terrainData;
        Vector3 size = data.size;
        TreeInstance[] trees = data.treeInstances;
        for (int i = 0; i < trees.Length; i++)
        {
            Vector3 p = trees[i].position;
            p.y = heightAt(p.x * size.x, p.z * size.z) / size.y;
            trees[i].position = p;
        }

        Undo.RecordObject(data, "Settlement Terrain");
        data.SetTreeInstances(trees, false);
        EditorUtility.SetDirty(data);
        return trees.Length;
    }

    // 나무 충돌을 쓰지 않을 때 예전에 만든 TreeColliders를 지운다. 항상 0을 돌려준다.
    private static int RemoveTreeColliders(Transform parent)
    {
        Transform old = parent.Find(TreeCollidersName);
        if (old != null)
        {
            Undo.DestroyObjectImmediate(old.gameObject);
        }

        return 0;
    }

    // TerrainCollider를 끄면 나무 충돌도 사라지므로, 나무 프리팹의 충돌체를 나무마다 복사해 parent 아래에 둔다.
    private static int BuildTreeColliders(Terrain terrain, Transform parent)
    {
        Transform old = parent.Find(TreeCollidersName);
        if (old != null)
        {
            Undo.DestroyObjectImmediate(old.gameObject);
        }

        var root = new GameObject(TreeCollidersName);
        Undo.RegisterCreatedObjectUndo(root, "Settlement Terrain");
        root.transform.SetParent(parent, false);
        root.layer = terrain.gameObject.layer;

        TerrainData data = terrain.terrainData;
        Vector3 size = data.size;
        TreePrototype[] prototypes = data.treePrototypes;
        int count = 0;
        foreach (TreeInstance tree in data.treeInstances)
        {
            if (tree.prototypeIndex < 0 || tree.prototypeIndex >= prototypes.Length || prototypes[tree.prototypeIndex].prefab == null)
            {
                continue;
            }

            GameObject prefab = prototypes[tree.prototypeIndex].prefab;
            Vector3 position = terrain.transform.position + Vector3.Scale(tree.position, size);
            Matrix4x4 treeMatrix = Matrix4x4.TRS(position, Quaternion.Euler(0f, tree.rotation * Mathf.Rad2Deg, 0f),
                new Vector3(tree.widthScale, tree.heightScale, tree.widthScale));
            foreach (Collider source in prefab.GetComponentsInChildren<Collider>(true))
            {
                if (source is TerrainCollider)
                {
                    continue;
                }

                Matrix4x4 m = treeMatrix * prefab.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
                var go = new GameObject($"{prefab.name}_{count}");
                go.layer = root.layer;
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation);
                go.transform.localScale = m.lossyScale;
                Collider copy = (Collider)go.AddComponent(source.GetType());
                EditorUtility.CopySerialized(source, copy);
                count++;
            }
        }

        return count;
    }

    // 알파맵 0번 레이어(마을 바닥) 비율. 알파맵이 없으면 0.
    private static float FloorWeight(float[,,] alpha, float nx, float nz)
    {
        if (alpha == null)
        {
            return 0f;
        }

        int h = alpha.GetLength(0);
        int w = alpha.GetLength(1);
        int ax = Mathf.Clamp(Mathf.FloorToInt(nx * w), 0, w - 1);
        int az = Mathf.Clamp(Mathf.FloorToInt(nz * h), 0, h - 1);
        return alpha[az, ax, 0];
    }

    // 광택·반사가 없는 URP Lit 머티리얼(햇빛이 번들거리지 않게).
    private static Material LoadOrCreateMatteMaterial(SettlementTerrainSettings s, string name, Color color)
    {
        string path = $"{s.outputFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        // Textured materials retain their authored tint; untextured materials use the palette.
        if (material.GetTexture("_BaseMap") == null)
        {
            material.SetColor("_BaseColor", color);
        }
        material.SetFloat("_Smoothness", 0f);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_SpecularHighlights", 0f);
        material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        material.SetFloat("_EnvironmentReflections", 0f);
        material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(material);
        return material;
    }

    // ---------------------------------------------------------------- 에셋·오브젝트

    private static Terrain FindOrCreateTerrain(SettlementTerrainSettings s, Scene scene, StringBuilder log)
    {
        Terrain fallback = null;
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.gameObject.scene != scene)
            {
                continue;
            }

            if (t.name == s.terrainName)
            {
                return t;
            }

            if (fallback == null)
            {
                fallback = t;
            }
        }

        if (fallback != null)
        {
            string oldData = fallback.terrainData != null ? AssetDatabase.GetAssetPath(fallback.terrainData) : "-";
            log.AppendLine($"기존 Terrain '{fallback.name}'을 재사용해 '{s.terrainName}'으로 이름을 바꿈(이전 TerrainData {oldData}는 그대로 둠).");
            Undo.RecordObject(fallback.gameObject, "Settlement Terrain");
            fallback.name = s.terrainName;
            fallback.gameObject.SetActive(true);
            return fallback;
        }

        var go = new GameObject(s.terrainName);
        SceneManager.MoveGameObjectToScene(go, scene);
        Undo.RegisterCreatedObjectUndo(go, "Settlement Terrain");
        log.AppendLine($"Terrain 새로 만듦: {s.terrainName}");
        return go.AddComponent<Terrain>();
    }

    private static string DataPath(SettlementTerrainSettings s) => $"{s.outputFolder}/Settlement_TerrainData.asset";

    private static TerrainData LoadOrCreateTerrainData(SettlementTerrainSettings s)
    {
        EnsureFolder(s.outputFolder);
        string path = DataPath(s);
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        if (data == null)
        {
            data = new TerrainData();
            AssetDatabase.CreateAsset(data, path);
        }

        return data;
    }

    private static TerrainLayer LoadOrCreateLayer(SettlementTerrainSettings s, string name, Color color)
    {
        string texPath = $"{s.outputFolder}/{name}_Tex.asset";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = name + "_Tex" };
            AssetDatabase.CreateAsset(tex, texPath);
        }

        // URP TerrainLit은 마스크 맵이 없으면 기본 텍스처의 알파를 광택(Smoothness)으로 쓴다. 땅이 번들거리지 않게 알파 0.
        var pixels = new Color[16];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color(color.r, color.g, color.b, 0f);
        }

        tex.SetPixels(pixels);
        tex.Apply();
        EditorUtility.SetDirty(tex);

        string layerPath = $"{s.outputFolder}/{name}.terrainlayer";
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
        if (layer == null)
        {
            layer = new TerrainLayer();
            AssetDatabase.CreateAsset(layer, layerPath);
        }

        layer.diffuseTexture = tex;
        layer.tileSize = new Vector2(10f, 10f);
        layer.smoothness = 0f;
        layer.metallic = 0f;
        EditorUtility.SetDirty(layer);
        return layer;
    }

    private static Vector2 CameraForwardXZ()
    {
        TownCamera townCamera = Object.FindFirstObjectByType<TownCamera>();
        if (townCamera != null)
        {
            var so = new SerializedObject(townCamera);
            SerializedProperty yaw = so.FindProperty("yaw");
            if (yaw != null)
            {
                float rad = yaw.floatValue * Mathf.Deg2Rad;
                return new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
            }
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            var f = new Vector2(cam.transform.forward.x, cam.transform.forward.z);
            if (f.sqrMagnitude > 0.0001f)
            {
                return f.normalized;
            }
        }

        return Vector2.up;
    }

    private static List<GameObject> FindByNames(Scene scene, List<string> names)
    {
        var result = new List<GameObject>();
        var set = new HashSet<string>(names);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (set.Contains(t.name))
                {
                    result.Add(t.gameObject);
                }
            }
        }

        return result;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
        {
            return;
        }

        string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
    }
}

[CustomEditor(typeof(SettlementTerrainSettings))]
public class SettlementTerrainSettingsEditor : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("03_Settlement 씬을 연 상태에서 버튼을 누르세요. 건물·지점·스폰은 옮기지 않고, 기존 바닥 Plane은 비활성화만 합니다.", MessageType.Info);
        DrawDefaultInspector();
        var settings = (SettlementTerrainSettings)target;

        EditorGUILayout.Space();
        if (GUILayout.Button("생성 / 재생성", GUILayout.Height(32)))
        {
            Run(() => SettlementTerrainGenerator.Generate(settings));
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("브러시 작업", EditorStyles.boldLabel);
        if (GUILayout.Button("Terrain 원본 보기 ↔ 로우폴리 보기 (브러시로 다듬을 때)"))
        {
            Run(() =>
            {
                string message = SettlementTerrainGenerator.ToggleSculptView(settings);
                Debug.Log("[SettlementTerrain] " + message);
                return message;
            });
        }

        if (GUILayout.Button("로우폴리 메시 다시 만들기 (높이·나무는 그대로)"))
        {
            Run(() => SettlementTerrainGenerator.RebuildLowPoly(settings));
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("초기화 (Terrain 삭제, 바닥 Plane 다시 켜기)"))
        {
            if (EditorUtility.DisplayDialog("Settlement Terrain", "생성한 Terrain과 TerrainData를 지우고 바닥 Plane을 다시 켭니다.", "초기화", "취소"))
            {
                Run(() => SettlementTerrainGenerator.ResetTerrain(settings));
            }
        }

        if (GUILayout.Button("Pandazole Fall 나무를 지형용으로 만들고 나무 목록 채우기"))
        {
            Undo.RecordObject(settings, "Fill default trees");
            Run(() =>
            {
                string report = SettlementTerrainGenerator.FillDefaultTrees(settings);
                Debug.Log("[SettlementTerrain] " + report);
                return report;
            });
        }
    }

    private static void Run(System.Func<string> action)
    {
        try
        {
            action();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[SettlementTerrain] {e.Message}");
        }
    }
}
