using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

internal sealed class RaidDecorAuthoring : EditorWindow
{
    private const string Menu = "GameObject/NutNut/선택한 소품을 방별 배치 후보로 등록";
    private const string PrefabParent = "Assets/_Project/Prefabs/Items";
    private const string PrefabFolder = PrefabParent + "/RaidDecor";

    private GameObject[] selection;
    private RaidLootSpawner spawner;
    private RoomZone[] rooms;
    private string[] roomLabels;
    private int roomChoice;
    private string result;

    [MenuItem(Menu, true)]
    private static bool CanOpen() =>
        !EditorApplication.isPlayingOrWillChangePlaymode &&
        Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid() &&
        PrefabStageUtility.GetCurrentPrefabStage() == null;

    [MenuItem(Menu, false, 30)]
    private static void Open()
    {
        var window = GetWindow<RaidDecorAuthoring>(true, "방별 랜덤 소품");
        window.selection = Selection.gameObjects;
        window.spawner = FindSpawner(Selection.activeGameObject.scene);
        window.rooms = FindRooms(window.spawner);
        window.roomLabels = new string[window.rooms.Length + 1];
        window.roomLabels[0] = "자동 (현재 위치)";
        for (int i = 0; i < window.rooms.Length; i++) window.roomLabels[i + 1] = window.rooms[i].RoomId;
        window.roomChoice = 0;
        window.result = null;
        window.minSize = new Vector2(350f, 150f);
    }

    private void OnGUI()
    {
        if (result != null)
        {
            EditorGUILayout.HelpBox(result, MessageType.Info);
            return;
        }
        if (spawner == null || rooms == null || rooms.Length == 0)
        {
            EditorGUILayout.HelpBox("선택한 씬의 RaidLoot에 방이 연결된 배치 표면이 필요합니다.", MessageType.Warning);
            return;
        }

        EditorGUILayout.LabelField($"선택한 소품 {selection.Length}개", EditorStyles.boldLabel);
        roomChoice = EditorGUILayout.Popup("등록할 방", roomChoice, roomLabels);
        EditorGUILayout.HelpBox("소품 프리팹을 저장한 뒤 씬의 고정 배치를 제거합니다.", MessageType.None);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (!GUILayout.Button("배치 후보로 등록")) return;
        }

        try
        {
            var room = roomChoice > 0 ? rooms[roomChoice - 1] : null;
            int count = Register(spawner, selection, rooms, room);
            result = $"{count}개를 등록했습니다. RaidLoot의 Room Decor에서 방별 후보와 수량을 확인할 수 있습니다.";
        }
        catch (Exception error)
        {
            EditorUtility.DisplayDialog("소품 등록", error.Message, "확인");
        }
    }

    private static RaidLootSpawner FindSpawner(Scene scene)
    {
        if (!scene.isLoaded) return null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<RaidLootSpawner>() is { } spawner) return spawner;
        return null;
    }

    private static RoomZone[] FindRooms(RaidLootSpawner spawner)
    {
        if (spawner == null) return Array.Empty<RoomZone>();
        var surfaces = new SerializedObject(spawner).FindProperty("surfaces");
        var rooms = new List<RoomZone>();
        for (int i = 0; i < surfaces.arraySize; i++)
        {
            var room = surfaces.GetArrayElementAtIndex(i).FindPropertyRelative("room").objectReferenceValue as RoomZone;
            if (room != null && !rooms.Contains(room)) rooms.Add(room);
        }
        rooms.Sort((a, b) => string.CompareOrdinal(a.RoomId, b.RoomId));
        return rooms.ToArray();
    }

    private static int Register(RaidLootSpawner spawner, GameObject[] selected, RoomZone[] rooms, RoomZone chosen)
    {
        var props = new List<(GameObject source, RoomZone room)>();
        var surfaceProperties = new SerializedObject(spawner).FindProperty("surfaces");
        foreach (var source in selected)
        {
            if (source == null) continue;
            if (Array.Exists(selected, other => other != null && other != source &&
                    source.transform.IsChildOf(other.transform))) continue;
            if (source.scene != spawner.gameObject.scene ||
                source.GetComponentsInChildren<MonoBehaviour>(true).Length > 0)
                throw new InvalidOperationException($"{source.name}은 이 씬의 장식 소품으로 등록할 수 없습니다.");

            for (int i = 0; i < surfaceProperties.arraySize; i++)
            {
                var collider = surfaceProperties.GetArrayElementAtIndex(i)
                    .FindPropertyRelative("collider").objectReferenceValue as Collider;
                if (collider != null && collider.transform.IsChildOf(source.transform))
                    throw new InvalidOperationException($"{source.name}에는 아이템을 놓는 표면이 포함되어 있습니다.");
            }

            var renderers = source.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) throw new InvalidOperationException($"{source.name}에 배치할 모델이 없습니다.");
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var room = chosen != null ? chosen : Array.Find(rooms, candidate => candidate.Contains(bounds.center));
            if (room == null) throw new InvalidOperationException($"{source.name}의 방을 찾을 수 없습니다. 등록할 방을 선택하세요.");
            props.Add((source, room));
        }
        if (props.Count == 0) throw new InvalidOperationException("Hierarchy에서 소품을 선택하세요.");

        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder(PrefabParent, "RaidDecor");
        var created = new List<string>();
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Register Raid Decor");
        try
        {
            foreach (var prop in props)
            {
                string name = prop.room.RoomId + "_" + prop.source.name;
                foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
                string path = AssetDatabase.GenerateUniqueAssetPath($"{PrefabFolder}/{name}.prefab");
                created.Add(path);
                var prefab = SavePrefab(prop.source, path);
                if (prefab == null) throw new InvalidOperationException($"{prop.source.name} 프리팹을 저장하지 못했습니다.");
                AddToRoom(spawner, prop.room, prefab);
                Undo.DestroyObjectImmediate(prop.source);
                if (prop.source != null) throw new InvalidOperationException($"{prop.source.name}의 고정 배치를 제거하지 못했습니다.");
            }
            Undo.FlushUndoRecordObjects();
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
            return props.Count;
        }
        catch
        {
            Undo.RevertAllDownToGroup(group);
            foreach (string path in created) AssetDatabase.DeleteAsset(path);
            throw;
        }
    }

    private static GameObject SavePrefab(GameObject source, string path)
    {
        var root = new GameObject(source.name);
        try
        {
            var model = Object.Instantiate(source, root.transform);
            model.name = source.name;
            model.transform.localPosition = Vector3.zero;
            var yaw = Quaternion.Euler(0f, source.transform.eulerAngles.y, 0f);
            model.transform.localRotation = Quaternion.Inverse(yaw) * source.transform.rotation;
            model.transform.localScale = source.transform.lossyScale;
            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void AddToRoom(RaidLootSpawner spawner, RoomZone room, GameObject prefab)
    {
        var serialized = new SerializedObject(spawner);
        var pools = serialized.FindProperty("roomDecor");
        SerializedProperty pool = null;
        for (int i = 0; i < pools.arraySize; i++)
        {
            var entry = pools.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("room").objectReferenceValue != room) continue;
            pool = entry;
            break;
        }

        if (pool == null)
        {
            int index = pools.arraySize;
            pools.arraySize++;
            pool = pools.GetArrayElementAtIndex(index);
            pool.FindPropertyRelative("room").objectReferenceValue = room;
            pool.FindPropertyRelative("count").intValue = 2;
            pool.FindPropertyRelative("props").ClearArray();
        }
        var props = pool.FindPropertyRelative("props");
        int size = props.arraySize;
        props.arraySize++;
        props.GetArrayElementAtIndex(size).objectReferenceValue = prefab;
        serialized.ApplyModifiedProperties();
    }
}
