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
    private static readonly Color Reachable = new Color(0.16f, 0.91f, 0.55f, 0.48f);
    private static readonly Color RequiresPush = new Color(1f, 0.66f, 0.14f, 0.55f);
    private static readonly List<RaidLootSpawner.SpawnPreviewPatch> Patches = new();
    private static readonly List<RaidLootSpawner.SpawnPreviewPatch> Scratch = new();
    private static readonly Vector3[] Corners = new Vector3[4];

    private static bool enabled = SessionState.GetBool(SessionKey, false);
    private static double refreshAt;
    private static int layouts;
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
        layouts = 0;
        hasSpawner = false;
        var scene = SceneManager.GetActiveScene();
        previewSceneHandle = scene.handle;
        foreach (var spawner in Object.FindObjectsByType<RaidLootSpawner>(FindObjectsSortMode.None))
        {
            if (spawner.gameObject.scene != scene) continue;
            hasSpawner = true;
            layouts += spawner.CollectSpawnPreview(SampleCount, Scratch);
            Patches.AddRange(Scratch);
        }
        SceneView.RepaintAll();
    }

    private static void Draw(SceneView view)
    {
        if (!enabled || !hasSpawner || !InSceneStage || Event.current.type != EventType.Repaint ||
            SceneManager.GetActiveScene().handle != previewSceneHandle) return;
        CompareFunction previousDepth = Handles.zTest;
        Handles.zTest = CompareFunction.LessEqual;
        foreach (var patch in Patches)
        {
            var center = patch.Center + Vector3.up * 0.005f;
            var x = patch.Rotation * Vector3.right * (patch.Size.x * 0.5f);
            var z = patch.Rotation * Vector3.forward * (patch.Size.y * 0.5f);
            Corners[0] = center - x - z;
            Corners[1] = center - x + z;
            Corners[2] = center + x + z;
            Corners[3] = center + x - z;
            var color = patch.RequiresPush ? RequiresPush : Reachable;
            Handles.DrawSolidRectangleWithOutline(Corners, color, new Color(color.r, color.g, color.b, 0.75f));
        }
        Handles.zTest = previousDepth;

        Handles.BeginGUI();
        var legend = new Rect(12f, Mathf.Max(12f, view.position.height - 82f), 245f, 53f);
        GUI.Box(legend, GUIContent.none, EditorStyles.helpBox);
        GUI.Label(new Rect(legend.x + 8f, legend.y + 3f, 230f, 18f),
            layouts > 0 ? $"전리품 생성 영역 · 배치 {layouts}회 표본" : "미리 볼 수 있는 전리품 배치 없음");
        EditorGUI.DrawRect(new Rect(legend.x + 9f, legend.y + 29f, 11f, 11f), Reachable);
        GUI.Label(new Rect(legend.x + 24f, legend.y + 24f, 91f, 22f), "바닥에서 접근");
        EditorGUI.DrawRect(new Rect(legend.x + 120f, legend.y + 29f, 11f, 11f), RequiresPush);
        GUI.Label(new Rect(legend.x + 135f, legend.y + 24f, 106f, 22f), "밀기 경로 필요");
        Handles.EndGUI();
    }
}
