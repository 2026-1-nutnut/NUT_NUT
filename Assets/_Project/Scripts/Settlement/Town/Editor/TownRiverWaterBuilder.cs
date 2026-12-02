using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// 마을 강물 메시를 만든다. TownRiverWater 인스펙터 버튼과 메뉴에서 부른다.
// Terrain 높이맵에서 waterLevel보다 낮은 칸을 4방향으로 이어 영역을 나누고, minRegionCells 이상인 영역만
// edgeExpand칸 넓혀 수면(y = waterLevel의 평면)으로 덮는다. 수면은 콜라이더가 없다.
public static class TownRiverWaterBuilder
{
    private const string SceneFileName = "03_Settlement.unity";
    private const string TerrainName = "Settlement_Terrain";
    private const string ObjectName = "RiverWater";
    private const string Folder = "Assets/_Project/Art/Environment/Town/Water";
    private const string MeshPath = Folder + "/Town_RiverWater_Mesh.asset";
    private const string MaterialPath = Folder + "/M_env_town_water.mat";

    [MenuItem("NutNut/Town/Create River Water")]
    private static void CreateFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.EndsWith(SceneFileName))
        {
            Debug.LogError($"[TownRiverWater] {SceneFileName}을 열고 실행하세요.");
            return;
        }

        TownRiverWater water = Object.FindFirstObjectByType<TownRiverWater>(FindObjectsInactive.Include);
        if (water == null)
        {
            var go = new GameObject(ObjectName, typeof(MeshFilter), typeof(MeshRenderer), typeof(TownRiverWater));
            Undo.RegisterCreatedObjectUndo(go, "Create River Water");
            SceneManager.MoveGameObjectToScene(go, scene);
            water = go.GetComponent<TownRiverWater>();
            foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name == TerrainName && t.gameObject.scene == scene)
                {
                    water.terrain = t;
                }
            }
        }

        Debug.Log(Build(water));
        Selection.activeGameObject = water.gameObject;
    }

    public static string Build(TownRiverWater water)
    {
        Terrain terrain = water.terrain;
        if (terrain == null || terrain.terrainData == null)
        {
            return "[TownRiverWater] Terrain이 비어 있습니다.";
        }

        TerrainData data = terrain.terrainData;
        int res = data.heightmapResolution;
        Vector3 size = data.size;
        Vector3 origin = terrain.transform.position;
        float[,] heights = data.GetHeights(0, 0, res, res);
        float stepX = size.x / (res - 1);
        float stepZ = size.z / (res - 1);

        // 1. 물에 잠기는 샘플
        var wet = new bool[res, res];
        for (int z = 0; z < res; z++)
        {
            for (int x = 0; x < res; x++)
            {
                wet[z, x] = origin.y + heights[z, x] * size.y < water.waterLevel;
            }
        }

        // 2. 영역 나누기(4방향), 작은 웅덩이 제외
        var keep = new bool[res, res];
        var visited = new bool[res, res];
        var stack = new Stack<Vector2Int>();
        var region = new List<Vector2Int>();
        int regions = 0;
        int skipped = 0;
        for (int z = 0; z < res; z++)
        {
            for (int x = 0; x < res; x++)
            {
                if (!wet[z, x] || visited[z, x])
                {
                    continue;
                }

                region.Clear();
                stack.Push(new Vector2Int(x, z));
                visited[z, x] = true;
                while (stack.Count > 0)
                {
                    Vector2Int p = stack.Pop();
                    region.Add(p);
                    TryPush(p.x + 1, p.y); TryPush(p.x - 1, p.y); TryPush(p.x, p.y + 1); TryPush(p.x, p.y - 1);
                }

                if (region.Count >= water.minRegionCells)
                {
                    regions++;
                    foreach (Vector2Int p in region)
                    {
                        keep[p.y, p.x] = true;
                    }
                }
                else
                {
                    skipped++;
                }
            }
        }

        void TryPush(int px, int pz)
        {
            if (px < 0 || pz < 0 || px >= res || pz >= res || visited[pz, px] || !wet[pz, px])
            {
                return;
            }

            visited[pz, px] = true;
            stack.Push(new Vector2Int(px, pz));
        }

        // 3. 물가 쪽으로 넓히기
        for (int i = 0; i < water.edgeExpand; i++)
        {
            var grown = (bool[,])keep.Clone();
            for (int z = 0; z < res; z++)
            {
                for (int x = 0; x < res; x++)
                {
                    if (keep[z, x])
                    {
                        continue;
                    }

                    if ((x > 0 && keep[z, x - 1]) || (x < res - 1 && keep[z, x + 1]) || (z > 0 && keep[z - 1, x]) || (z < res - 1 && keep[z + 1, x]))
                    {
                        grown[z, x] = true;
                    }
                }
            }

            keep = grown;
        }

        // 4. 수면 메시(오브젝트 로컬: 원점 = Terrain 원점 XZ, y = waterLevel)
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        var index = new Dictionary<int, int>();
        int Vertex(int x, int z)
        {
            int key = z * res + x;
            if (!index.TryGetValue(key, out int id))
            {
                id = vertices.Count;
                index[key] = id;
                vertices.Add(new Vector3(x * stepX, 0f, z * stepZ));
                uvs.Add(new Vector2((origin.x + x * stepX) * 0.1f, (origin.z + z * stepZ) * 0.1f));
            }

            return id;
        }

        int quads = 0;
        for (int z = 0; z < res - 1; z++)
        {
            for (int x = 0; x < res - 1; x++)
            {
                if (!keep[z, x] && !keep[z, x + 1] && !keep[z + 1, x] && !keep[z + 1, x + 1])
                {
                    continue;
                }

                int v00 = Vertex(x, z), v10 = Vertex(x + 1, z), v01 = Vertex(x, z + 1), v11 = Vertex(x + 1, z + 1);
                triangles.Add(v00); triangles.Add(v01); triangles.Add(v11);
                triangles.Add(v00); triangles.Add(v11); triangles.Add(v10);
                quads++;
            }
        }

        var mesh = new Mesh { name = "Town_RiverWater", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        var normals = new Vector3[vertices.Count];
        for (int i = 0; i < normals.Length; i++)
        {
            normals[i] = Vector3.up;
        }

        mesh.normals = normals;
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();

        EnsureFolder(Folder);
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            mesh = existing;
        }
        else
        {
            AssetDatabase.CreateAsset(mesh, MeshPath);
        }

        Material material = LoadOrCreateMaterial();
        AssetDatabase.SaveAssets();

        Undo.RecordObject(water.transform, "Build River Water");
        water.transform.SetPositionAndRotation(new Vector3(origin.x, water.waterLevel, origin.z), Quaternion.identity);
        water.transform.localScale = Vector3.one;
        int waterLayer = LayerMask.NameToLayer("Water");
        if (waterLayer >= 0)
        {
            water.gameObject.layer = waterLayer;
        }

        var filter = water.GetComponent<MeshFilter>();
        var renderer = water.GetComponent<MeshRenderer>();
        Undo.RecordObject(filter, "Build River Water");
        Undo.RecordObject(renderer, "Build River Water");
        filter.sharedMesh = mesh;
        if (renderer.sharedMaterial == null)
        {
            renderer.sharedMaterial = material;
        }

        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        SettlementRiverbankBaker.Bake(water);
        EditorSceneManager.MarkSceneDirty(water.gameObject.scene);

        return $"[TownRiverWater] 수면 y={water.waterLevel}, 영역 {regions}개(작은 웅덩이 {skipped}개 제외), 사각형 {quads}개, 꼭짓점 {vertices.Count}";
    }

    // 로우폴리 지형에 맞춘 단색 반투명 물(URP Lit Transparent). 이미 있으면 그대로 쓴다(색은 머티리얼에서 조정).
    private static Material LoadOrCreateMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_env_town_water" };
        material.SetColor("_BaseColor", new Color(0.16f, 0.52f, 0.58f, 0.78f));
        material.SetFloat("_Smoothness", 0.8f);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", 2f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(material, MaterialPath);
        return material;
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

[CustomEditor(typeof(TownRiverWater))]
public class TownRiverWaterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("강을 다시 파거나 수면 높이를 바꾸면 아래 버튼을 누르세요. 지형은 바꾸지 않습니다.", MessageType.Info);
        if (GUILayout.Button("물 메시 다시 만들기", GUILayout.Height(28)))
        {
            Debug.Log(TownRiverWaterBuilder.Build((TownRiverWater)target));
        }
    }
}
