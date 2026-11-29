using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Only the settlement gameplay camera requests the short contact ray. Its cost is independent of light count.
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera), typeof(UniversalAdditionalCameraData))]
public sealed class SettlementContactLight : MonoBehaviour
{
    [SerializeField] private Material contactMaterial;
    [SerializeField] private UniversalRenderPipelineAsset contactPipeline;
    private Camera townCamera;
    private UniversalAdditionalCameraData cameraData;
    private ContactPass pass;
    private static readonly int SunDirection = Shader.PropertyToID("_SettlementSun");
    private static readonly int BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");

    private void OnEnable()
    {
        townCamera = GetComponent<Camera>();
        cameraData = GetComponent<UniversalAdditionalCameraData>();
        pass = new ContactPass();
        RenderPipelineManager.beginCameraRendering += QueueContactPass;
    }

    private void OnDisable() => RenderPipelineManager.beginCameraRendering -= QueueContactPass;

    private void QueueContactPass(ScriptableRenderContext context, Camera camera)
    {
        Light sun = RenderSettings.sun;
        if (camera != townCamera || !contactMaterial || !sun || !sun.enabled ||
            !contactPipeline || GraphicsSettings.currentRenderPipeline != contactPipeline)
            return;

        if (cameraData.scriptableRenderer is UniversalRenderer renderer)
        {
            pass.Surface = contactMaterial;
            pass.Properties.SetVector(SunDirection, -sun.transform.forward);
            renderer.EnqueuePass(pass);
        }
    }

    private sealed class ContactPass : ScriptableRenderPass
    {
        internal Material Surface;
        internal readonly MaterialPropertyBlock Properties = new MaterialPropertyBlock();
        private sealed class PassData
        {
            internal Material Surface;
            internal MaterialPropertyBlock Properties;
        }

        internal ContactPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            profilingSampler = new ProfilingSampler("Settlement directional contacts");
            ConfigureInput(ScriptableRenderPassInput.Depth);
            Properties.SetVector(BlitScaleBias, new Vector4(1, 1, 0, 0));
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (!resources.cameraDepthTexture.IsValid()) return;
            using var builder = graph.AddRasterRenderPass<PassData>("Settlement directional contacts", out var data, profilingSampler);
            data.Surface = Surface;
            data.Properties = Properties;
            builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
            // Hardware blending preserves the existing HDR color; no extra color buffer or copy.
            builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext ctx) =>
                ctx.cmd.DrawProcedural(Matrix4x4.identity, data.Surface, 0, MeshTopology.Triangles, 3, 1, data.Properties));
        }
    }
}
