using System;
using System.Collections.Generic;
using UnityEngine;

// A scene-local layout recipe. Prefabs contain asset references and room/model
// identifiers only; live colliders are resolved in the spawner's own scene.
public sealed class RaidLootLayout : MonoBehaviour
{
    [Serializable]
    private struct Route
    {
        public string roomId;
        public string surfaceName;
        public Pushable prefab;
        public Vector3 startPosition;
        public Vector3 rotation;
        public Vector3 dock;
        public Vector3 landing;
        public Vector3 takeoff;
    }
    [Serializable]
    private struct FurnitureMove
    {
        public string roomId;
        public string modelName;
        public Vector3 position;
        public Vector3 rotation;
    }
    [SerializeField] private Route[] routes = Array.Empty<Route>();
    [SerializeField] private FurnitureMove[] furnitureMoves = Array.Empty<FurnitureMove>();
    [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("disabledTestObjects")]
    private string[] disabledObjects = Array.Empty<string>();

    public RaidLootStepRoute[] Install(RaidLootSpawner owner)
    {
        var scene = owner.gameObject.scene;
        var transforms = new List<Transform>();
        var rooms = new List<RoomZone>();
        foreach (var root in scene.GetRootGameObjects())
        {
            transforms.AddRange(root.GetComponentsInChildren<Transform>(true));
            rooms.AddRange(root.GetComponentsInChildren<RoomZone>(true));
        }
        foreach (var name in disabledObjects)
            foreach (var t in transforms)
                if (t.name == name) t.gameObject.SetActive(false);
        foreach (var move in furnitureMoves)
        {
            var room = rooms.Find(r => r.RoomId == move.roomId);
            if (room == null) continue;
            var model = transforms.Find(t => t.name == move.modelName && room.Contains(t.position + Vector3.up * 0.1f));
            if (model == null) continue;
            // Imported household models are statically batched in the original
            // scene. Moving only their collider leaves the drawing at the old
            // location, so use the original collision mesh for a movable visual.
            if (model.TryGetComponent(out MeshRenderer renderer) && renderer.isPartOfStaticBatch &&
                model.TryGetComponent(out MeshCollider meshCollider) && meshCollider.sharedMesh != null)
            {
                var visual = new GameObject("Relocated Visual", typeof(MeshFilter), typeof(MeshRenderer));
                visual.transform.SetParent(model, false);
                visual.GetComponent<MeshFilter>().sharedMesh = meshCollider.sharedMesh;
                var movedRenderer = visual.GetComponent<MeshRenderer>();
                movedRenderer.sharedMaterials = renderer.sharedMaterials;
                movedRenderer.shadowCastingMode = renderer.shadowCastingMode;
                movedRenderer.receiveShadows = renderer.receiveShadows;
                renderer.enabled = false;
            }
            model.SetPositionAndRotation(move.position, Quaternion.Euler(move.rotation));
        }
        var installed = new List<RaidLootStepRoute>();
        foreach (var spec in routes)
        {
            var room = rooms.Find(r => r.RoomId == spec.roomId);
            if (room == null || spec.prefab == null) continue;
            var model = transforms.Find(t => t.name == spec.surfaceName &&
                t.TryGetComponent(out Collider collider) && room.Contains(collider.bounds.center));
            if (model == null || !model.TryGetComponent(out Collider surface)) continue;
            var step = Instantiate(spec.prefab, spec.startPosition, Quaternion.Euler(spec.rotation), transform);
            step.name = room.RoomId + "_" + spec.prefab.name;
            var route = new GameObject(room.RoomId + "_StepRoute").AddComponent<RaidLootStepRoute>();
            route.transform.SetParent(transform, false);
            route.Configure(surface, step, room, spec.dock, spec.landing, spec.takeoff);
            installed.Add(route);
        }
        Physics.SyncTransforms();
        return installed.ToArray();
    }
}
