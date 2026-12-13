using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Enqueued only for the outdoor village camera. No renderer feature or shared pipeline edits.
internal sealed class TownLightShaftPass : ScriptableRenderPass
{
    private readonly Material material;
    internal bool TraceLighting { private get; set; }

    internal bool High { private get; set; }

    private sealed class Draw
    {
        public Material material;
        public TextureHandle source;
        public int pass;
    }

    internal TownLightShaftPass(Material material)
    {
        this.material = material;
        renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        ConfigureInput(ScriptableRenderPassInput.Depth);
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
    {
        var resources = frame.Get<UniversalResourceData>();
        var depth = resources.cameraDepthTexture;
        var colour = resources.activeColorTexture;
        if (!material || !depth.IsValid() || !colour.IsValid()) return;

        var source = depth;
        if (TraceLighting)
        {
            // Red stores lit path length. Green rejects depth edges. Blue stores contact shadows.
            var desc = graph.GetTextureDesc(colour);
            desc.name = "Town shaft lengths";
            desc.width = (desc.width + 1) / 2;
            desc.height = (desc.height + 1) / 2;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.format = High ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.R8G8_UNorm;
            desc.filterMode = FilterMode.Bilinear;
            desc.clearBuffer = false;
            source = graph.CreateTexture(desc);
            AddDraw(graph, "Settlement • trace canopy", depth, depth, source, 0);
        }
        // Premultiplied blend directly over opaques and sky. No full-resolution colour copy.
        AddDraw(graph, "Settlement • valley air", depth, source, colour, TraceLighting ? 1 : 2);
    }

    private void AddDraw(RenderGraph graph, string label, TextureHandle depth, TextureHandle source,
                         TextureHandle target, int index)
    {
        using var builder = graph.AddRasterRenderPass<Draw>(label, out var draw);
        draw.material = material;
        draw.source = source;
        draw.pass = index;
        builder.UseTexture(depth);
        if (index == 1) builder.UseTexture(source);
        builder.SetRenderAttachment(target, 0, index == 0 ? AccessFlags.WriteAll : AccessFlags.Write);
        builder.SetRenderFunc(static (Draw data, RasterGraphContext ctx) =>
            Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, data.pass));
    }
}
