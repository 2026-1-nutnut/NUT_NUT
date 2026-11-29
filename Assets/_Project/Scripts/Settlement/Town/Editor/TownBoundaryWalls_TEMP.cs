using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// TEMP: 03_Settlement 마을 경계 투명벽 가이드를 한 번 만든다. 만든 뒤 위치·크기는 Scene 뷰에서 직접 조정한다.
// 이 메뉴를 다시 누를 때만 벽을 새로 만들고(확인 창을 띄운다), 그 밖에는 벽을 건드리지 않는다.
// 둘레: 마을 평지(건물·상호작용 지점·스폰 위치 + villageMargin, Greybox_Parked_TEMP 등 제외)의 중심에서 방향마다 바깥으로 나가며
// 지형이 올라가기 시작하는 곳을 찾고, 숲 첫 줄(treeInnerGap) 바로 뒤까지는 밀어낸다. 못 찾으면 평지 + 여유 거리로 한다.
public static class TownBoundaryWalls_TEMP
{
    private const string SceneFileName = "03_Settlement.unity";
    private const string RootName = "Boundary_TEMP";
    private const int WallCount = 12;
    private const float WallThickness = 1.5f;
    private const float WallHeightAboveGround = 6f;
    private const float BuryDepth = 1f;
    // 이웃 벽과 모서리를 겹치는 길이. 두께 절반만큼 더 늘려 꺾이는 각도와 상관없이 0.5m 이상 겹치게 한다.
    private const float CornerOverlap = 0.75f;
    private const float HillRise = 0.5f;
    private const float BeyondFirstTreeRow = 1f;
    private const float FallbackExtra = 2f;
    private const float MarchStep = 0.5f;

    [MenuItem("NutNut/Town/Create Boundary Walls (TEMP)")]
    private static void CreateFromMenu()
    {
        try
        {
            string result = Create(true);
            if (result != null)
            {
                Debug.Log(result);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[TownBoundary] 생성 실패: {e.Message}");
        }
    }

    // 확인 창에서 취소하면 null.
    public static string Create(bool confirmOverwrite)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.EndsWith(SceneFileName))
        {
            throw new System.InvalidOperationException($"{SceneFileName}을 열고 실행하세요. 현재 씬: {scene.path}");
        }

        // 이름을 바꿔도 찾을 수 있게 BoundaryGizmo_TEMP가 붙은 오브젝트(없으면 RootName 루트)를 기존 경계벽으로 본다.
        GameObject existing = null;
        foreach (BoundaryGizmo_TEMP gizmo in Object.FindObjectsByType<BoundaryGizmo_TEMP>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (gizmo.gameObject.scene == scene)
            {
                existing = gizmo.gameObject;
                break;
            }
        }

        if (existing == null)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == RootName)
                {
                    existing = root;
                    break;
                }
            }
        }

        if (existing != null && confirmOverwrite &&
            !EditorUtility.DisplayDialog("마을 경계벽 다시 만들기",
                $"기존 {existing.name}(벽 {existing.GetComponentsInChildren<BoxCollider>(true).Length}개)를 지우고 다시 만들까요?\n직접 조정한 위치·크기는 사라집니다(Undo로 되돌릴 수 있어요).",
                "지우고 다시 만들기", "취소"))
        {
            return null;
        }

        SettlementTerrainSettings settings = LoadSettings();
        Rect flat = SettlementTerrainGenerator.VillageFlatRect(settings, scene);
        Terrain terrain = FindTerrain(scene, settings.terrainName);
        MeshCollider lowPoly = terrain != null ? terrain.GetComponentInChildren<MeshCollider>(true) : null;
        Physics.SyncTransforms();

        // 1. 둘레 꼭짓점
        Vector2 center = flat.center;
        var corners = new Vector2[WallCount];
        int found = 0;
        for (int i = 0; i < WallCount; i++)
        {
            // 첫 꼭짓점이 모서리가 아닌 변 가운데 근처에 오도록 반 칸 돌린다.
            float angle = (i + 0.5f) * Mathf.PI * 2f / WallCount;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float edgeDistance = DistanceToRectEdge(flat, center, dir);
            Vector2 edge = center + dir * edgeDistance;
            float edgeHeight = GroundHeight(edge.x, edge.y, terrain, lowPoly);

            float hillStart = -1f;
            for (float d = 0f; d <= settings.slopeWidth; d += MarchStep)
            {
                Vector2 p = edge + dir * d;
                if (GroundHeight(p.x, p.y, terrain, lowPoly) >= edgeHeight + HillRise)
                {
                    hillStart = d;
                    break;
                }
            }

            float beyond;
            if (hillStart >= 0f)
            {
                beyond = Mathf.Max(hillStart, settings.treeInnerGap + BeyondFirstTreeRow);
                found++;
            }
            else
            {
                beyond = settings.treeInnerGap + FallbackExtra;
            }

            corners[i] = edge + dir * beyond;
        }

        // 2. 기존 벽 제거 후 새로 만들기
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }

        var rootGo = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(rootGo, "Create Boundary Walls");
        SceneManager.MoveGameObjectToScene(rootGo, scene);
        rootGo.AddComponent<BoundaryGizmo_TEMP>();
        int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");
        rootGo.layer = ignoreRaycast;

        float xMin = float.MaxValue, zMin = float.MaxValue, xMax = float.MinValue, zMax = float.MinValue;
        var log = new StringBuilder();
        for (int i = 0; i < WallCount; i++)
        {
            Vector2 a = corners[i];
            Vector2 b = corners[(i + 1) % WallCount];
            Vector2 along = b - a;
            float length = along.magnitude;
            Vector2 dir = along / length;
            float extend = WallThickness * 0.5f + CornerOverlap;
            Vector2 start = a - dir * extend;
            float total = length + extend * 2f;

            float minH = float.MaxValue, maxH = float.MinValue;
            int samples = Mathf.Max(2, Mathf.CeilToInt(total));
            for (int s = 0; s <= samples; s++)
            {
                Vector2 p = start + dir * (total * s / samples);
                float h = GroundHeight(p.x, p.y, terrain, lowPoly);
                minH = Mathf.Min(minH, h);
                maxH = Mathf.Max(maxH, h);
            }

            float bottom = minH - BuryDepth;
            float top = maxH + WallHeightAboveGround;
            Vector2 mid = (a + b) * 0.5f;

            var wall = new GameObject($"Wall_{i + 1:00}");
            wall.layer = ignoreRaycast;
            wall.transform.SetParent(rootGo.transform, false);
            wall.transform.SetPositionAndRotation(new Vector3(mid.x, (bottom + top) * 0.5f, mid.y),
                Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y), Vector3.up));
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(WallThickness, top - bottom, total);

            foreach (Vector2 p in new[] { a, b })
            {
                xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
                zMin = Mathf.Min(zMin, p.y); zMax = Mathf.Max(zMax, p.y);
            }

            log.AppendLine($"  {wall.name}: 중심 ({mid.x:0.0}, {mid.y:0.0}) 길이 {total:0.0}m 높이 {top - bottom:0.0}m (바닥 {bottom:0.0} ~ 위 {top:0.0})");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = rootGo;
        return $"[TownBoundary] 벽 {WallCount}개 생성 ({RootName}, 레이어 Ignore Raycast)\n" +
               $"마을 평지 x {flat.xMin:0.0}~{flat.xMax:0.0}, z {flat.yMin:0.0}~{flat.yMax:0.0}\n" +
               $"둘레(꼭짓점) x {xMin:0.0}~{xMax:0.0}, z {zMin:0.0}~{zMax:0.0} / 언덕 시작 찾음 {found}방향, 여유 거리로 대체 {WallCount - found}방향\n" +
               log;
    }

    private static SettlementTerrainSettings LoadSettings()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:SettlementTerrainSettings"))
        {
            var s = AssetDatabase.LoadAssetAtPath<SettlementTerrainSettings>(AssetDatabase.GUIDToAssetPath(guid));
            if (s != null)
            {
                return s;
            }
        }

        throw new System.InvalidOperationException("SettlementTerrainSettings 에셋을 찾지 못했습니다.");
    }

    private static Terrain FindTerrain(Scene scene, string name)
    {
        foreach (Terrain t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.gameObject.scene == scene && t.name == name)
            {
                return t;
            }
        }

        return null;
    }

    // 보이는 바닥(로우폴리 MeshCollider) 높이. 없으면 Terrain 높이맵, 그것도 없으면 0.
    private static float GroundHeight(float x, float z, Terrain terrain, MeshCollider lowPoly)
    {
        if (lowPoly != null && lowPoly.enabled &&
            lowPoly.Raycast(new Ray(new Vector3(x, 500f, z), Vector3.down), out RaycastHit hit, 1000f))
        {
            return hit.point.y;
        }

        if (terrain != null)
        {
            return terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        }

        return 0f;
    }

    // center에서 dir 방향으로 사각형 테두리까지의 거리.
    private static float DistanceToRectEdge(Rect r, Vector2 center, Vector2 dir)
    {
        float tx = Mathf.Abs(dir.x) > 1e-5f ? (dir.x > 0f ? r.xMax - center.x : r.xMin - center.x) / dir.x : float.MaxValue;
        float tz = Mathf.Abs(dir.y) > 1e-5f ? (dir.y > 0f ? r.yMax - center.y : r.yMin - center.y) / dir.y : float.MaxValue;
        return Mathf.Min(tx, tz);
    }
}
