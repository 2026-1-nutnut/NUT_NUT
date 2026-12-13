using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// The village uses URP. This optional DXR pass owns its static scene and never
// changes the renderer asset or the original materials on the village meshes.
internal sealed class TownRiverReflections : System.IDisposable
{
    private readonly TownRiverWater river;
    private readonly MeshRenderer surface;
    private readonly Plane[] planes = new Plane[6];
    private readonly Dictionary<Material, Material> materials = new();
    private RayTracingAccelerationStructure banks;
    private RayTracingShader rays;
    private Shader geometry;
    private Texture profile;
    private RenderTexture buffer;
    private bool failed;

    internal TownRiverReflections(TownRiverWater river)
    {
        this.river = river;
        surface = river ? river.GetComponent<MeshRenderer>() : null;
    }

    internal RenderTexture Render(Camera camera, Vector3 sun, bool evening, Texture2D canopy, Texture3D lamps)
    {
        if (failed || !surface || !surface.enabled || !river.isActiveAndEnabled ||
            camera.orthographic || !SystemInfo.supportsRayTracingShaders ||
            !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf)) return null;
        Vector3 eye = camera.transform.position;
        if (eye.y <= river.waterLevel) return null;
        GeometryUtility.CalculateFrustumPlanes(camera, planes);
        if (!GeometryUtility.TestPlanesAABB(planes, surface.bounds)) return null;

        try
        {
            if (banks == null) Build();
            // Cap both dimensions. Keep reflections independent of MSAA and supersampling.
            float scale = Mathf.Min(.25f, Mathf.Min(480f / camera.pixelWidth, 270f / camera.pixelHeight));
            int w = Mathf.Max(1, Mathf.RoundToInt(camera.pixelWidth * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(camera.pixelHeight * scale));
            if (!buffer || buffer.width != w || buffer.height != h || !buffer.IsCreated())
            {
                ReleaseBuffer();
                buffer = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "Settlement river DXR", enableRandomWrite = true, filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
                };
                if (!buffer.Create()) throw new System.InvalidOperationException("Cannot allocate reflection target.");
            }

            Vector3 Direction(float x, float y)
            {
                Vector3 d = camera.ViewportPointToRay(new Vector3(x, y)).direction;
                return d / Vector3.Dot(camera.transform.forward, d);
            }
            // URP's normalized screen UVs already account for the projection flip.
            Vector3 corner = Direction(0, 0);
            rays.SetShaderPass("RiverGeometry");
            rays.SetAccelerationStructure("_Banks", banks);
            rays.SetTexture("_Channel", profile);
            rays.SetTexture("_Canopy", canopy);
            rays.SetTexture("_Lamps", lamps);
            rays.SetTexture("_Reflections", buffer);
            rays.SetVector("_EyeAndWater", new Vector4(eye.x, eye.y, eye.z, river.waterLevel));
            rays.SetVector("_Corner", corner);
            rays.SetVector("_Across", Direction(1, 0) - corner);
            rays.SetVector("_Up", Direction(0, 1) - corner);
            rays.SetVector("_SunAndNight", new Vector4(sun.x, sun.y, sun.z, evening ? 1 : 0));
            rays.SetMatrix("_VillageProjection", TownAtmosphere.LightProjection(sun));
            rays.Dispatch("ReflectRiver", w, h, 1, camera);
            return buffer;
        }
        catch (System.Exception e)
        {
            failed = true;
            Dispose();
            Debug.LogWarning("[Settlement] Using screen-space river reflections. " + e.Message, river);
            return null;
        }
    }

    private void Build()
    {
        profile = surface.sharedMaterial.GetTexture("_RiverProfile");
        rays = Resources.Load<RayTracingShader>("TownRiverDXR");
        geometry = Resources.Load<Shader>("TownRiverGeometry");
        if (!profile || !rays || !geometry || !geometry.isSupported)
            throw new System.InvalidOperationException("Missing river reflection assets.");

        banks = new RayTracingAccelerationStructure();
        var skip = new HashSet<Renderer>();
        foreach (var group in Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
        {
            var levels = group.GetLODs();
            for (int i = 1; i < levels.Length; ++i)
                foreach (var renderer in levels[i].renderers) skip.Add(renderer);
        }
        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (renderer.gameObject.scene != river.gameObject.scene || !renderer.enabled || renderer == surface ||
                renderer.GetComponentInParent<TownTreeGrove>() ||
                renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly || skip.Contains(renderer) ||
                renderer.bounds.SqrDistance(new Vector3(0, 0, -6)) > 50 * 50 ||
                renderer.GetComponentInParent<Animator>() || renderer.GetComponentInParent<Rigidbody>() ||
                !renderer.TryGetComponent<MeshFilter>(out var filter)) continue;
            AddMesh(filter.sharedMesh, renderer, renderer.isPartOfStaticBatch ? Matrix4x4.identity : renderer.localToWorldMatrix);
        }
        // Terrain trees have no scene MeshRenderer. Reuse their prototype meshes.
        if (river.terrain && river.terrain.terrainData)
        {
            var data = river.terrain.terrainData;
            var prototypes = data.treePrototypes;
            foreach (var tree in data.treeInstances)
            {
                var prefab = prototypes[tree.prototypeIndex].prefab;
                if (!prefab) continue;
                Vector3 p = river.terrain.transform.position + Vector3.Scale(tree.position, data.size);
                if ((p - new Vector3(0, 0, -6)).sqrMagnitude > 50 * 50) continue;
                var filter = prefab.GetComponentInChildren<MeshFilter>();
                if (!filter || !filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var transform = Matrix4x4.TRS(p, Quaternion.AngleAxis(tree.rotation * Mathf.Rad2Deg, Vector3.up),
                    new Vector3(tree.widthScale, tree.heightScale, tree.widthScale));
                AddMesh(filter.sharedMesh, renderer, transform * filter.transform.localToWorldMatrix);
            }
        }
        if (banks.GetInstanceCount() == 0) throw new System.InvalidOperationException("Empty river geometry.");
        banks.Build();
    }

    private void AddMesh(Mesh mesh, MeshRenderer renderer, Matrix4x4 matrix)
    {
        if (!mesh) return;
        var originals = renderer.sharedMaterials;
        int first = renderer.isPartOfStaticBatch ? renderer.subMeshStartIndex : 0;
        for (int i = 0; i < originals.Length && first + i < mesh.subMeshCount; ++i)
        {
            Material source = originals[i];
            if (!source || source.renderQueue > 2500 || mesh.GetTopology(first + i) != MeshTopology.Triangles ||
                mesh.GetIndexCount(first + i) == 0) continue;
            if (!materials.TryGetValue(source, out var material))
            {
                material = new Material(geometry) { hideFlags = HideFlags.HideAndDontSave };
                materials.Add(source, material);
                Texture map = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") :
                    source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
                Color tint = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor").linear : Color.white;
                float glow = source.HasProperty("_EmissionColor") && source.IsKeywordEnabled("_EMISSION")
                    ? Mathf.Min(3, source.GetColor("_EmissionColor").maxColorComponent) : 0;
                material.SetVector("_RiverTint", new Vector4(tint.r, tint.g, tint.b, glow));
                material.SetTexture("_RiverAlbedo", map ? map : Texture2D.whiteTexture);
            }
            var config = new RayTracingMeshInstanceConfig(mesh, (uint)(first + i), material)
            {
                enableTriangleCulling = false,
                subMeshFlags = RayTracingSubMeshFlags.Enabled | RayTracingSubMeshFlags.ClosestHitOnly
            };
            banks.AddInstance(config, matrix);
        }
    }

    private void ReleaseBuffer()
    {
        if (!buffer) return;
        buffer.Release();
        Object.Destroy(buffer);
        buffer = null;
    }

    public void Dispose()
    {
        ReleaseBuffer();
        banks?.Dispose();
        banks = null;
        foreach (var material in materials.Values) Object.Destroy(material);
        materials.Clear();
    }
}
