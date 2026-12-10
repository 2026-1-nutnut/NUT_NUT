using UnityEngine;
using UnityEngine.UI;

// A fixed ruler keeps the needle legible as the fish pulls against the line.
internal sealed class TownFishingHudEffects : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect = rectTransform.rect;
        Color32 ink = new Color32(243, 228, 196, 175);
        for (int i = 1; i < 8; i++)
        {
            float x = rect.xMin + rect.width * i / 8;
            float top = rect.yMin + (i == 4 ? 6f : 3f);
            int first = mesh.currentVertCount;
            mesh.AddVert(new Vector2(x - 1, rect.yMin), ink, Vector2.zero);
            mesh.AddVert(new Vector2(x - 1, top), ink, Vector2.zero);
            mesh.AddVert(new Vector2(x + 1, top), ink, Vector2.zero);
            mesh.AddVert(new Vector2(x + 1, rect.yMin), ink, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
