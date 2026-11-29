using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class RaidLootSpawnPreview
{
    private const string MenuPath = "Tools/NutNut/전리품 생성 가능 영역";
    private const string SessionKey = "NutNut.RaidLootSpawnPreview";
    private const int SampleCount = 64;
    private const float TileSize = 0.12f;
    private const float HeightBand = 0.035f;
    private static readonly Color Reachable = new Color(0.16f, 0.91f, 0.55f, 0.48f);
    private static readonly Color RequiresPush = new Color(1f, 0.66f, 0.14f, 0.55f);
    private static readonly List<RaidLootSpawner.SpawnPreviewPatch> Patches = new();
    private static readonly List<RaidLootSpawner.SpawnPreviewPatch> Scratch = new();
    private static readonly Dictionary<Vector3Int, (float y, bool requiresPush)> Tiles = new();
    private static readonly Dictionary<int, (int value, HashSet<string> rooms)> SeedSummaries = new();
    private static readonly List<int> Seeds = new();
    private static readonly Vector3[] Corners = new Vector3[4];

    private static bool enabled = SessionState.GetBool(SessionKey, false);
    private static bool showAreas;
    private static int seedIndex;
    private static double refreshAt;
    private static int previewSceneHandle;
    private static bool hasSpawner;

    static RaidLootSpawnPreview()
    {
        SceneView.duringSceneGui += Draw;
        EditorApplication.update += Refresh;
        EditorApplication.hierarchyChanged += QueueRefresh;
        EditorApplication.playModeStateChanged += _ => QueueRefresh();
        SceneManager.activeSceneChanged += (_, _) => QueueRefresh();
        ObjectChangeEvents.changesPublished += OnObjectChanges;
        Undo.undoRedoPerformed += QueueRefresh;
        QueueRefresh();
    }

    private static bool InSceneStage => PrefabStageUtility.GetCurrentPrefabStage() == null;

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        enabled = !enabled;
        SessionState.SetBool(SessionKey, enabled);
        QueueRefresh();
        SceneView.RepaintAll();
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateToggle()
    {
        Menu.SetChecked(MenuPath, enabled);
        return InSceneStage;
    }

    private static void OnObjectChanges(ref ObjectChangeEventStream changes)
    {
        if (!EditorApplication.isPlaying) QueueRefresh();
    }

    private static void QueueRefresh()
    {
        refreshAt = EditorApplication.timeSinceStartup + 0.25d;
    }

    private static void Refresh()
    {
        if (!enabled || !InSceneStage || EditorApplication.timeSinceStartup < refreshAt) return;
        if (EditorApplication.isPlaying && EditorWindow.focusedWindow is not SceneView) return;
        refreshAt = double.PositiveInfinity;
        Patches.Clear();
        Tiles.Clear();
        Seeds.Clear();
        SeedSummaries.Clear();
        hasSpawner = false;
        var scene = SceneManager.GetActiveScene();
        previewSceneHandle = scene.handle;
        foreach (var spawner in Object.FindObjectsByType<RaidLootSpawner>(FindObjectsSortMode.None))
        {
            if (spawner.gameObject.scene != scene) continue;
            hasSpawner = true;
            spawner.CollectSpawnPreview(SampleCount, Scratch);
            Patches.AddRange(Scratch);
        }
        foreach (var patch in Patches)
        {
            if (!SeedSummaries.TryGetValue(patch.Seed, out var summary))
            {
                Seeds.Add(patch.Seed);
                summary.rooms = new HashSet<string>();
            }
            summary.value += patch.Value;
            summary.rooms.Add(patch.RoomId);
            SeedSummaries[patch.Seed] = summary;
            AddTiles(patch);
        }
        Seeds.Sort();
        seedIndex = Mathf.Clamp(seedIndex, 0, Mathf.Max(0, Seeds.Count - 1));
        SceneView.RepaintAll();
    }

    private static void AddTiles(RaidLootSpawner.SpawnPreviewPatch patch)
    {
        Vector3 right = patch.Rotation * Vector3.right;
        Vector3 forward = patch.Rotation * Vector3.forward;
        Vector2 half = patch.Size * 0.5f;
        float extentX = Mathf.Abs(right.x) * half.x + Mathf.Abs(forward.x) * half.y;
        float extentZ = Mathf.Abs(right.z) * half.x + Mathf.Abs(forward.z) * half.y;
        int minX = Mathf.FloorToInt((patch.Center.x - extentX) / TileSize);
        int maxX = Mathf.FloorToInt((patch.Center.x + extentX) / TileSize);
        int minZ = Mathf.FloorToInt((patch.Center.z - extentZ) / TileSize);
        int maxZ = Mathf.FloorToInt((patch.Center.z + extentZ) / TileSize);
        int level = Mathf.RoundToInt(patch.Center.y / HeightBand);
        bool sampled = false;
        for (int x = minX; x <= maxX; x++)
        for (int z = minZ; z <= maxZ; z++)
        {
            var center = new Vector3((x + 0.5f) * TileSize, patch.Center.y, (z + 0.5f) * TileSize);
            Vector3 delta = center - patch.Center;
            if (Mathf.Abs(Vector3.Dot(delta, right)) > half.x ||
                Mathf.Abs(Vector3.Dot(delta, forward)) > half.y) continue;
            AddTile(new Vector3Int(x, level, z), patch.Center.y, patch.RequiresPush);
            sampled = true;
        }
        if (!sampled)
            AddTile(new Vector3Int(Mathf.FloorToInt(patch.Center.x / TileSize), level,
                Mathf.FloorToInt(patch.Center.z / TileSize)), patch.Center.y, patch.RequiresPush);
    }

    private static void AddTile(Vector3Int cell, float y, bool requiresPush)
    {
        if (!Tiles.TryGetValue(cell, out var existing) || (existing.requiresPush && !requiresPush))
            Tiles[cell] = (y, requiresPush);
    }

    private static void Draw(SceneView view)
    {
        if (!enabled || !hasSpawner || !InSceneStage ||
            SceneManager.GetActiveScene().handle != previewSceneHandle) return;

        if (Event.current.type == EventType.Repaint && Seeds.Count > 0)
        {
            CompareFunction previousDepth = Handles.zTest;
            Handles.zTest = CompareFunction.LessEqual;
            if (showAreas)
            {
                foreach (var tile in Tiles)
                {
                    var center = new Vector3((tile.Key.x + 0.5f) * TileSize,
                        tile.Value.y, (tile.Key.z + 0.5f) * TileSize);
                    DrawPatch(center, Vector2.one * (TileSize - 0.006f), Quaternion.identity,
                        tile.Value.requiresPush);
                }
            }
            else
            {
                int seed = Seeds[seedIndex];
                foreach (var patch in Patches)
                    if (patch.Seed == seed) DrawPatch(patch.Center, patch.Size, patch.Rotation, patch.RequiresPush);
            }
            Handles.zTest = previousDepth;
        }

        Handles.BeginGUI();
        var legend = new Rect(12f, Mathf.Max(12f, view.position.height - 104f), 287f, 76f);
        GUI.Box(legend, GUIContent.none, EditorStyles.helpBox);
        string summary = "미리 볼 수 있는 전리품 배치 없음";
        if (Seeds.Count > 0)
        {
            int seed = Seeds[seedIndex];
            var layout = SeedSummaries[seed];
            summary = showAreas ? $"후보 영역 · {Seeds.Count}개 시드"
                : $"시드 {seed} · {layout.rooms.Count}개 방 · {layout.value} 도토리";
        }
        GUI.Label(new Rect(legend.x + 8f, legend.y + 3f, 272f, 18f), summary);
        if (GUI.Button(new Rect(legend.x + 8f, legend.y + 24f, 107f, 22f),
                showAreas ? "한 판 보기" : "후보 영역 보기"))
        {
            showAreas = !showAreas;
            view.Repaint();
        }
        using (new EditorGUI.DisabledScope(showAreas || Seeds.Count < 2))
        {
            if (GUI.Button(new Rect(legend.x + 123f, legend.y + 24f, 71f, 22f), "이전 시드"))
            {
                seedIndex = (seedIndex + Seeds.Count - 1) % Seeds.Count;
                view.Repaint();
            }
            if (GUI.Button(new Rect(legend.x + 202f, legend.y + 24f, 76f, 22f), "다음 시드"))
            {
                seedIndex = (seedIndex + 1) % Seeds.Count;
                view.Repaint();
            }
        }
        EditorGUI.DrawRect(new Rect(legend.x + 9f, legend.y + 57f, 11f, 11f), Reachable);
        GUI.Label(new Rect(legend.x + 24f, legend.y + 52f, 110f, 22f), "바닥에서 접근");
        EditorGUI.DrawRect(new Rect(legend.x + 142f, legend.y + 57f, 11f, 11f), RequiresPush);
        GUI.Label(new Rect(legend.x + 157f, legend.y + 52f, 120f, 22f), "밀기 경로 필요");
        Handles.EndGUI();
    }

    private static void DrawPatch(Vector3 center, Vector2 size, Quaternion rotation, bool requiresPush)
    {
        center += Vector3.up * 0.005f;
        var x = rotation * Vector3.right * (size.x * 0.5f);
        var z = rotation * Vector3.forward * (size.y * 0.5f);
        Corners[0] = center - x - z;
        Corners[1] = center - x + z;
        Corners[2] = center + x + z;
        Corners[3] = center + x - z;
        var color = requiresPush ? RequiresPush : Reachable;
        Handles.DrawSolidRectangleWithOutline(Corners, color, new Color(color.r, color.g, color.b, 0.75f));
    }
}
