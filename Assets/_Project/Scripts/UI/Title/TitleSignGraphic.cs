using UnityEngine;
using UnityEngine.UI;

// Trace the planks in the original 1024 x 1536 sign illustration.
// Around the post the cut follows the painted seam; elsewhere the sprite supplies the silhouette.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class TitleSignGraphic : MaskableGraphic
{
    private const float Width = 1024f, Height = 1536f;
    private Sprite artwork;
    private int piece;

    public override Texture mainTexture => artwork != null ? artwork.texture : base.mainTexture;

    internal void Configure(Sprite sprite, int plank)
    {
        artwork = sprite;
        piece = plank;
        raycastTarget = false;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (artwork == null) return;
        if (piece < 0)
        {
            // Continue the shaft behind the moving planks using clear grain farther down the post.
            Shaft(mesh, 0, 132, 0, 132);
            Shaft(mesh, 132, 745, 780, 1393);
            Shaft(mesh, 745, Height, 745, Height);
            return;
        }

        float leftTop, leftBottom, rightTop, rightBottom, outerTop, outerBottom;
        switch (piece)
        {
            case 0:
                leftTop = 149; leftBottom = 287; rightTop = 136; rightBottom = 273;
                outerTop = 75; outerBottom = 350; break;
            case 1:
                leftTop = 407; leftBottom = 536; rightTop = 415; rightBottom = 542;
                outerTop = 358; outerBottom = 563; break;
            default:
                leftTop = 615; leftBottom = 729; rightTop = 609; rightBottom = 723;
                outerTop = 575; outerBottom = 750; break;
        }

        float farLeft = piece == 0 ? 345 : 0;
        float farRight = piece == 0 ? 700 : Width;
        // The first arrow points uphill: keep its tips and avoid including either end of the post.
        Strip(mesh, 0, farLeft, outerTop, outerBottom, outerTop, outerBottom);
        Strip(mesh, farLeft, 458, outerTop, outerBottom, leftTop, leftBottom);
        Strip(mesh, 458, 558, leftTop, leftBottom, rightTop, rightBottom);
        Strip(mesh, 558, farRight, rightTop, rightBottom, outerTop, outerBottom);
        Strip(mesh, farRight, Width, outerTop, outerBottom, outerTop, outerBottom);
    }

    private void Shaft(VertexHelper mesh, float top, float bottom, float sampleTop, float sampleBottom)
    {
        int start = mesh.currentVertCount;
        Vertex(mesh, 462, top, sampleTop);
        Vertex(mesh, 556, top, sampleTop);
        Vertex(mesh, 556, bottom, sampleBottom);
        Vertex(mesh, 462, bottom, sampleBottom);
        Quad(mesh, start);
    }

    private void Strip(VertexHelper mesh, float x0, float x1, float t0, float b0, float t1, float b1)
    {
        if (x0 == x1) return;
        int start = mesh.currentVertCount;
        Vertex(mesh, x0, t0, t0);
        Vertex(mesh, x1, t1, t1);
        Vertex(mesh, x1, b1, b1);
        Vertex(mesh, x0, b0, b0);
        Quad(mesh, start);
    }

    private void Vertex(VertexHelper mesh, float x, float y, float sampleY)
    {
        var bounds = rectTransform.rect;
        var pos = new Vector2(bounds.xMin + bounds.width * x / Width, bounds.yMax - bounds.height * y / Height);
        mesh.AddVert(pos, color, new Vector2(x / Width, 1f - sampleY / Height));
    }

    private static void Quad(VertexHelper mesh, int start)
    {
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
}
