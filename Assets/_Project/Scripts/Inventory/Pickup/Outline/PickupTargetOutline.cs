using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Renders the actual target meshes without changing their materials or adding
// physics objects. All parts write one stencil silhouette before any rim draws.
[DisallowMultipleComponent]
public sealed class PickupTargetOutline : MonoBehaviour
{
    [SerializeField, Range(1f, 6f)] private float widthPixels = 2.5f;

    private readonly Dictionary<Transform, Transform> mirrors = new Dictionary<Transform, Transform>();
    private readonly Dictionary<Mesh, Mesh> smoothMeshes = new Dictionary<Mesh, Mesh>();
    private readonly List<RenderPart> parts = new List<RenderPart>();
    private WorldItem target;
    private GameObject outlineRoot;
    private Material maskMaterial;
    private Material rimMaterial;
    private bool warnedMissingShader;

    public WorldItem Target => target;

    public void Show(WorldItem item)
    {
        if (!isActiveAndEnabled || item == null || !item.isActiveAndEnabled)
        {
            Clear();
            return;
        }
        if (target == item && outlineRoot != null) return;
        Clear();

        Transform model = item.transform.Find("Model_TEMP");
        if (model == null) model = item.transform;
        // Capture before adding children so generated renderers never recurse.
        MeshRenderer[] sources = model.GetComponentsInChildren<MeshRenderer>(true);
        if (!CreateMaterials()) return;

        target = item;
        try
        {
            outlineRoot = new GameObject("Pickup silhouette");
            outlineRoot.hideFlags = HideFlags.HideAndDontSave;
            outlineRoot.transform.SetParent(item.transform, false);
            mirrors.Add(item.transform, outlineRoot.transform);

            foreach (MeshRenderer source in sources)
            {
                var filter = source.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || filter.sharedMesh.subMeshCount < 1) continue;
                Transform parent = MirrorTransform(source.transform);
                Mesh mesh = GetSmoothMesh(filter.sharedMesh);
                var part = new RenderPart
                {
                    Source = source,
                    Mask = CreateRenderer("Silhouette mask", parent, source.gameObject.layer, mesh, maskMaterial),
                    Rim = CreateRenderer("White rim", parent, source.gameObject.layer, mesh, rimMaterial)
                };
                parts.Add(part);
            }
            if (parts.Count == 0) { Clear(); return; }
            SyncRenderers();
        }
        catch (Exception exception)
        {
            Clear();
            Debug.LogException(exception, this);
        }
    }

    public void Clear()
    {
        target = null;
        if (outlineRoot != null)
        {
            outlineRoot.SetActive(false);
            Release(outlineRoot);
        }
        outlineRoot = null;
        mirrors.Clear();
        parts.Clear();
        foreach (Mesh mesh in smoothMeshes.Values) Release(mesh);
        smoothMeshes.Clear();
        Release(maskMaterial);
        Release(rimMaterial);
        maskMaterial = null;
        rimMaterial = null;
    }

    private void LateUpdate()
    {
        if (target == null || !target.isActiveAndEnabled)
        {
            if (outlineRoot != null || maskMaterial != null) Clear();
            return;
        }
        // Preserve nested rotations/nonuniform scales and follow animated parts.
        foreach (var mirror in mirrors)
        {
            if (mirror.Key == null || mirror.Value == null || mirror.Key == target.transform) continue;
            mirror.Value.localPosition = mirror.Key.localPosition;
            mirror.Value.localRotation = mirror.Key.localRotation;
            mirror.Value.localScale = mirror.Key.localScale;
        }
        if (rimMaterial != null) rimMaterial.SetFloat("_OutlineWidth", Mathf.Clamp(widthPixels, 1f, 6f));
        SyncRenderers();
    }

    private void OnDisable() => Clear();
    private void OnDestroy() => Clear();

    private bool CreateMaterials()
    {
        // Resources retains the shader in player builds; no Camera.main is needed.
        Shader shader = Resources.Load<Shader>("NutNutPickupSilhouette");
        if (shader == null || !shader.isSupported)
        {
            if (!warnedMissingShader)
            {
                warnedMissingShader = true;
                Debug.LogWarning("[PickupTargetOutline] Pickup silhouette shader is unavailable.", this);
            }
            return false;
        }
        maskMaterial = new Material(shader) { name = "Pickup silhouette mask (runtime)", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3050 };
        maskMaterial.SetFloat("_OutlineWidth", 0f);
        maskMaterial.SetInt("_ColorMask", 0);
        maskMaterial.SetInt("_StencilComp", (int)CompareFunction.Always);
        maskMaterial.SetInt("_StencilPass", (int)StencilOp.Replace);
        maskMaterial.SetInt("_StencilWriteMask", 1);

        rimMaterial = new Material(shader) { name = "Pickup white rim (runtime)", hideFlags = HideFlags.HideAndDontSave, renderQueue = 3051 };
        rimMaterial.SetFloat("_OutlineWidth", Mathf.Clamp(widthPixels, 1f, 6f));
        rimMaterial.SetInt("_ColorMask", 15);
        rimMaterial.SetInt("_StencilComp", (int)CompareFunction.NotEqual);
        rimMaterial.SetInt("_StencilPass", (int)StencilOp.Keep);
        rimMaterial.SetInt("_StencilWriteMask", 0);
        return true;
    }

    private Transform MirrorTransform(Transform source)
    {
        if (mirrors.TryGetValue(source, out Transform mirror)) return mirror;
        Transform parent = MirrorTransform(source.parent);
        var copy = new GameObject(source.name) { hideFlags = HideFlags.HideAndDontSave };
        copy.transform.SetParent(parent, false);
        copy.transform.localPosition = source.localPosition;
        copy.transform.localRotation = source.localRotation;
        copy.transform.localScale = source.localScale;
        mirrors.Add(source, copy.transform);
        return copy.transform;
    }

    private static MeshRenderer CreateRenderer(string name, Transform parent, int layer, Mesh mesh, Material material)
    {
        var copy = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave, layer = layer };
        copy.transform.SetParent(parent, false);
        copy.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = copy.AddComponent<MeshRenderer>();
        var materials = new Material[mesh.subMeshCount];
        for (int i = 0; i < materials.Length; i++) materials[i] = material;
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        renderer.allowOcclusionWhenDynamic = false;
        return renderer;
    }

    private void SyncRenderers()
    {
        foreach (RenderPart part in parts)
        {
            bool visible = part.Source != null && part.Source.enabled && part.Source.gameObject.activeInHierarchy;
            part.Mask.enabled = visible;
            part.Rim.enabled = visible;
        }
    }

    private Mesh GetSmoothMesh(Mesh source)
    {
        // Unreadable imported meshes still receive an outline with their normals.
        if (!source.isReadable) return source;
        if (smoothMeshes.TryGetValue(source, out Mesh cached)) return cached;

        Mesh mesh = Instantiate(source);
        mesh.name = source.name + " (pickup silhouette)";
        mesh.hideFlags = HideFlags.HideAndDontSave;
        smoothMeshes.Add(source, mesh);
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        if (normals.Length != vertices.Length) { mesh.RecalculateNormals(); normals = mesh.normals; }
        float tolerance = Mathf.Max(source.bounds.size.magnitude * .00001f, .000001f);
        var keys = new Vector3Int[vertices.Length];
        var sums = new Dictionary<Vector3Int, Vector3>();
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 position = vertices[i] / tolerance;
            var key = new Vector3Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.y), Mathf.RoundToInt(position.z));
            keys[i] = key;
            sums.TryGetValue(key, out Vector3 sum);
            sums[key] = sum + normals[i];
        }
        for (int i = 0; i < normals.Length; i++)
        {
            Vector3 sum = sums[keys[i]];
            if (sum.sqrMagnitude > .000001f) normals[i] = sum.normalized;
        }
        mesh.normals = normals;
        return mesh;
    }

    private static void Release(UnityEngine.Object value)
    {
        if (value == null) return;
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }

    private sealed class RenderPart
    {
        public MeshRenderer Source;
        public MeshRenderer Mask;
        public MeshRenderer Rim;
    }
}
