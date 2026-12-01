using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// Baked grass clumps, seed heads and stones share meshes and have no individual
// GameObjects or colliders. Spatial batches let Unity cull them around the village.
[ExecuteAlways, DisallowMultipleComponent]
public sealed class SettlementGroundCover : MonoBehaviour
{
    [SerializeField] private Mesh[] meshes;
    [SerializeField] private Mesh[] distantMeshes;
    [SerializeField] private Material[] materials;
    [SerializeField] private TextAsset placementData;

    private const int RecordSize = 2 + 9 * sizeof(float);
    private const float CellSize = 12f;
    private const float CoverDistance = 100f;
    private const float FallbackDistance = 24f;
    // Leave space for both the object-to-world and inverse matrices on a 64 KiB buffer.
    private const int InstancesPerDraw = 500;
    private readonly List<Batch> batches = new List<Batch>();
    private readonly Plane[] frustum = new Plane[6];
    private bool rebuild;
    private Matrix4x4 previousTransform;

    private sealed class Batch
    {
        public Mesh Mesh;
        public Mesh DistantMesh;
        public Material Material;
        public Matrix4x4[] Local;
        public Matrix4x4[] World;
        public Bounds[] InstanceBounds;
        public Bounds WorldBounds;
        public float TallestInstance;
    }

    private void OnEnable()
    {
        rebuild = true;
        RenderPipelineManager.beginCameraRendering += Draw;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.projectChanged += Invalidate;
#endif
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Draw;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.projectChanged -= Invalidate;
#endif
        batches.Clear();
    }

    private void Invalidate() => rebuild = true;
    private void OnValidate() => Invalidate();

    private void Draw(ScriptableRenderContext context, Camera targetCamera)
    {
        if ((targetCamera.cullingMask & (1 << gameObject.layer)) == 0)
            return;
#if UNITY_EDITOR
        if (!UnityEditor.SceneManagement.StageUtility.IsGameObjectRenderedByCamera(gameObject, targetCamera))
            return;
#endif

        Matrix4x4 localToWorld = transform.localToWorldMatrix;
        if (rebuild)
        {
            rebuild = false;
            BuildBatches();
            UpdateWorldMatrices(localToWorld);
        }
        else if (!localToWorld.Equals(previousTransform))
        {
            UpdateWorldMatrices(localToWorld);
        }

        GeometryUtility.CalculateFrustumPlanes(targetCamera.cullingMatrix, frustum);
        Vector3 eye = targetCamera.transform.position;
        Light sun = RenderSettings.sun;
        Vector3 sunlight = sun && sun.enabled && sun.shadows != LightShadows.None
            ? sun.transform.forward : Vector3.zero;
        bool gpuInstancing = SystemInfo.supportsInstancing;
        foreach (Batch batch in batches)
        {
            bool instanced = gpuInstancing && batch.Material.enableInstancing;
            bool meadow = batch.DistantMesh != null;
            float distance = meadow ? (instanced ? 48f : 12f) : (instanced ? CoverDistance : FallbackDistance);
            if (!meadow && instanced && targetCamera.cameraType == CameraType.SceneView)
                distance = float.PositiveInfinity;
            else if (targetCamera.orthographic)
                distance += targetCamera.orthographicSize;

            // Include casters just outside the view. The extra meter accounts for
            // receivers downhill from a clump. Cap grazing-angle projections.
            Vector3 shadow = meadow ? Vector3.zero : sunlight * Mathf.Min(12f, (batch.TallestInstance + 1f) / Mathf.Max(0.15f, Mathf.Abs(sunlight.y)));
            float distanceSquared = distance * distance;
            if (!Visible(batch.WorldBounds, shadow, eye, distanceSquared))
                continue;

            var parameters = new RenderParams(batch.Material)
            {
                camera = targetCamera,
                layer = gameObject.layer,
                worldBounds = batch.WorldBounds,
                shadowCastingMode = meadow ? ShadowCastingMode.Off : ShadowCastingMode.On,
                receiveShadows = true,
                motionVectorMode = MotionVectorGenerationMode.Camera
            };
            Mesh mesh = meadow && (!instanced || batch.WorldBounds.SqrDistance(eye) > 13f * 13f)
                ? batch.DistantMesh : batch.Mesh;
            if (instanced)
            {
                Graphics.RenderMeshInstanced(parameters, mesh, 0, batch.World);
            }
            else
            {
                for (int i = 0; i < batch.World.Length; i++)
                {
                    if (!Visible(batch.InstanceBounds[i], shadow, eye, distanceSquared))
                        continue;
                    parameters.worldBounds = batch.InstanceBounds[i];
                    Graphics.RenderMesh(parameters, mesh, 0, batch.World[i]);
                }
            }
        }
    }

    private bool Visible(Bounds bounds, Vector3 shadow, Vector3 eye, float distanceSquared)
    {
        // The union of the object and its translated shadow bounds is itself an AABB.
        bounds.center += shadow * 0.5f;
        bounds.Expand(new Vector3(Mathf.Abs(shadow.x), Mathf.Abs(shadow.y), Mathf.Abs(shadow.z)));
        return bounds.SqrDistance(eye) <= distanceSquared && GeometryUtility.TestPlanesAABB(frustum, bounds);
    }

    private void BuildBatches()
    {
        batches.Clear();
        if (!placementData || meshes == null || materials == null)
            return;

        using var stream = new MemoryStream(placementData.bytes, false);
        using var reader = new BinaryReader(stream);
        int count = stream.Length >= sizeof(int) ? reader.ReadInt32() : -1;
        if (count < 0 || stream.Length != sizeof(int) + (long)count * RecordSize)
        {
            Debug.LogWarning($"Invalid ground cover record count or size in {placementData.name}.", this);
            return;
        }

        var groups = new Dictionary<(int x, int z, int mesh, int material), List<Matrix4x4>>();
        for (int i = 0; i < count; i++)
        {
            // Little-endian record: two palette indices, position, yaw, scale, pitch, roll.
            int mesh = reader.ReadByte();
            int material = reader.ReadByte();
            Vector3 position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            float yaw = reader.ReadSingle();
            Vector3 scale = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            Quaternion rotation = Quaternion.Euler(reader.ReadSingle(), yaw, reader.ReadSingle());
            if (mesh >= meshes.Length || !meshes[mesh] || material >= materials.Length || !materials[material])
            {
                Debug.LogWarning($"Missing mesh or material at ground cover record {i} in {placementData.name}.", this);
                return;
            }

            var key = (Mathf.FloorToInt(position.x / CellSize), Mathf.FloorToInt(position.z / CellSize), mesh, material);
            if (!groups.TryGetValue(key, out List<Matrix4x4> matrices))
                groups.Add(key, matrices = new List<Matrix4x4>());
            matrices.Add(Matrix4x4.TRS(position, rotation, scale));
        }

        foreach (var group in groups)
        {
            Mesh mesh = meshes[group.Key.mesh];
            List<Matrix4x4> matrices = group.Value;
            for (int offset = 0; offset < matrices.Count; offset += InstancesPerDraw)
            {
                int length = Math.Min(InstancesPerDraw, matrices.Count - offset);
                var batch = new Batch
                {
                    Mesh = mesh,
                    DistantMesh = distantMeshes != null && group.Key.mesh < distantMeshes.Length ? distantMeshes[group.Key.mesh] : null,
                    Material = materials[group.Key.material],
                    Local = new Matrix4x4[length],
                    World = new Matrix4x4[length],
                    InstanceBounds = new Bounds[length]
                };
                matrices.CopyTo(offset, batch.Local, 0, length);
                batches.Add(batch);
            }
        }
    }

    private void UpdateWorldMatrices(Matrix4x4 localToWorld)
    {
        previousTransform = localToWorld;
        foreach (Batch batch in batches)
        {
            float wind = batch.Material.HasProperty("_WindStrength") && batch.Material.HasProperty("_BladeHeight")
                ? Mathf.Abs(batch.Material.GetFloat("_WindStrength") * batch.Material.GetFloat("_BladeHeight")) : 0f;
            batch.TallestInstance = 0f;
            for (int i = 0; i < batch.Local.Length; i++)
            {
                batch.World[i] = localToWorld * batch.Local[i];
                Bounds bounds = TransformBounds(batch.Mesh.bounds, batch.World[i]);
                float bend = wind * batch.World[i].MultiplyVector(Vector3.up).magnitude;
                bounds.Expand(new Vector3(2f * bend, 0f, 2f * bend));
                batch.InstanceBounds[i] = bounds;
                batch.TallestInstance = Mathf.Max(batch.TallestInstance, bounds.size.y);
                if (i == 0)
                    batch.WorldBounds = bounds;
                else
                    batch.WorldBounds.Encapsulate(bounds);
            }
        }
    }

    private static Bounds TransformBounds(Bounds source, Matrix4x4 matrix)
    {
        Vector3 e = source.extents;
        Vector3 extents = new Vector3(
            Mathf.Abs(matrix.m00) * e.x + Mathf.Abs(matrix.m01) * e.y + Mathf.Abs(matrix.m02) * e.z,
            Mathf.Abs(matrix.m10) * e.x + Mathf.Abs(matrix.m11) * e.y + Mathf.Abs(matrix.m12) * e.z,
            Mathf.Abs(matrix.m20) * e.x + Mathf.Abs(matrix.m21) * e.y + Mathf.Abs(matrix.m22) * e.z);
        return new Bounds(matrix.MultiplyPoint3x4(source.center), extents * 2f);
    }
}
