using UnityEngine;

public sealed partial class TownCardHall
{
    private GUIStyle surfaceStyle, labelStyle;
    private static Color Cream => GamePanelStyle.Cream;
    private static Color Ink => GamePanelStyle.Ink;
    private static Color Tan => GamePanelStyle.Tan;
    private static Color Walnut => GamePanelStyle.Walnut;
    private static Color Leather => GamePanelStyle.Leather;

    // Draw the inventory's sliced Round24 surface. Scaling the slice keeps small controls compact.
    private void Surface(float x, float y, float width, float height, Color tint)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (surfaceStyle == null)
        {
            var sprite = panelSkin.Surface;
            var edge = sprite.border;
            surfaceStyle = new GUIStyle { border = new RectOffset((int)edge.x,(int)edge.z,(int)edge.w,(int)edge.y) };
            surfaceStyle.normal.background = sprite.texture;
        }
        const float scale = .36f;
        var matrix = GUI.matrix;
        var color = GUI.color;
        GUI.matrix = matrix * Matrix4x4.Scale(new Vector3(scale,scale,1));
        GUI.color = tint;
        surfaceStyle.Draw(new Rect(x/scale,y/scale,width/scale,height/scale),GUIContent.none,false,false,false,false);
        GUI.color = color;
        GUI.matrix = matrix;
    }

    private void Label(float x, float y, float w, float h, string value, int size, Color color,
        TextAnchor align = TextAnchor.MiddleLeft, bool heading = false)
    {
        if (Event.current.type != EventType.Repaint) return;
        labelStyle ??= new GUIStyle { clipping = TextClipping.Clip };
        labelStyle.font = heading ? panelSkin.Heading : panelSkin.Body;
        labelStyle.fontSize = size;
        labelStyle.alignment = align;
        labelStyle.normal.textColor = color;
        GUI.Label(new Rect(x,y,w,h), value, labelStyle);
    }

    private bool ActionButton(float x, float y, float w, string caption, bool primary=false, bool available=true, float h=36)
    {
        var bounds = new Rect(x,y,w,h);
        bool hover = available && bounds.Contains(Event.current.mousePosition);
        Color surface = primary ? Leather : Cream;
        if (hover) surface = primary ? Walnut : Tan;
        Surface(x,y,w,h,available ? surface : Tan);
        Label(x+4,y,w-8,h,caption,16,primary && available ? Cream : Ink,TextAnchor.MiddleCenter,primary);
        return available && Click(bounds);
    }

    private void Wallet(int acorns)
    {
        float x=uiWidth-(table==Table.Slots?460:376);
        Surface(x,16,176,36,Walnut);
        if (acornIcon) GUI.DrawTexture(new Rect(x+12,22,24,24),acornIcon,ScaleMode.ScaleToFit);
        Label(x+44,16,120,36,acorns.ToString("N0"),18,Cream,TextAnchor.MiddleRight,true);
    }

    private void PrintedCard(float x,float y,int id)
    {
        var atlas=cardPrint.mainTexture;
        float u=(id%8*128+3)/1024f, v=1-(id/8*144+141)/1024f;
        GUI.DrawTextureWithTexCoords(new Rect(x,y,44,56),atlas,new Rect(u,v,122/1024f,138/1024f));
    }
}
