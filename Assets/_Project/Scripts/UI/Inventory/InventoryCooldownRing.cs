using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class InventoryCooldownRing : MaskableGraphic
{
    private const int Segments = 48;
    private static readonly Color32 Track = new(36, 39, 36, 230);
    private static readonly Color32 Progress = new(255, 248, 219, 255);
    private float fraction;

    internal void SetProgress(float remaining)
    {
        remaining = Mathf.Clamp01(remaining);
        if (Mathf.Approximately(fraction, remaining)) return;
        fraction = remaining;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = GetPixelAdjustedRect();
        float radius = Mathf.Min(rect.width, rect.height) * .5f;
        AddArc(mesh, rect.center, radius, 1f, 1f, Track);
        if (fraction > 0f)
            AddArc(mesh, rect.center, radius - 1f, .25f, fraction, Progress);
    }

    private static void AddArc(VertexHelper mesh, Vector2 center, float radius, float thickness, float amount, Color32 color)
    {
        int sides = Mathf.CeilToInt(Segments * amount);
        int start = mesh.currentVertCount;
        for (int i = 0; i <= sides; i++)
        {
            float angle = Mathf.PI * 2f * Mathf.Min((float)i / Segments, amount);
            var offset = radius * new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            mesh.AddVert(center + offset, color, Vector2.zero);
            mesh.AddVert(center + offset * (1f - thickness), color, Vector2.zero);
            if (i == 0) continue;
            int index = start + i * 2;
            mesh.AddTriangle(index - 2, index, index - 1);
            mesh.AddTriangle(index - 1, index, index + 1);
        }
    }
}
