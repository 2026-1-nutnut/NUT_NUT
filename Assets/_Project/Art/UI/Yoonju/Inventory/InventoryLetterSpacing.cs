using UnityEngine;
using UnityEngine.UI;

// Paperlogy labels in the reference use tracking of -4% of their font size.
[RequireComponent(typeof(Text))]
public sealed class InventoryLetterSpacing : BaseMeshEffect
{
    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount < 4) return;
        Text label = (Text)graphic;
        var lines = label.cachedTextGenerator.lines;
        int glyphs = mesh.currentVertCount / 4;
        float gap = -.04f * label.fontSize;
        float alignment = ((int)label.alignment % 3) * .5f;
        for (int line = 0; line < lines.Count; line++)
        {
            int start = lines[line].startCharIdx;
            int end = line + 1 < lines.Count ? Mathf.Min(lines[line+1].startCharIdx, glyphs) : glyphs;
            for (int glyph = start; glyph < end; glyph++)
            {
                float offset = gap * (glyph - start - (end - start - 1) * alignment);
                for (int corner = 0; corner < 4; corner++)
                {
                    int index = glyph * 4 + corner;
                    UIVertex vertex = default;
                    mesh.PopulateUIVertex(ref vertex, index);
                    vertex.position.x += offset;
                    mesh.SetUIVertex(vertex, index);
                }
            }
        }
    }
}

