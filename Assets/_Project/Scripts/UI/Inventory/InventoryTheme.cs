using UnityEngine;
using UnityEngine.UI;

// Shared presentation colors for the cozy inventory and its drag feedback.
public static class InventoryTheme
{
    public static readonly Color Panel = new Color(1f, .985f, .92f);
    public static readonly Color Card = new Color(.94f, .965f, .87f);
    public static readonly Color Ink = new Color(.17f, .23f, .18f);
    public static readonly Color Muted = new Color(.32f, .38f, .30f);
    public static readonly Color Border = new Color32(0x7A, 0x4F, 0x2E, 0xFF);
    public static readonly Vector2 BorderStroke = new Vector2(2f, -2f);
    public static readonly Color Button = new Color(.73f, .87f, .71f);
    public static readonly Color Cell = new Color(1f, .995f, .95f);
    public static readonly Color Item = new Color(.79f, .89f, .70f);
    public static readonly Color Pocket = new Color(1f, .91f, .80f);
    public static readonly Color Bag = new Color(.86f, .93f, .78f);
    public static readonly Color Shoes = new Color(.83f, .93f, .88f);
    public static readonly Color Valid = new Color(.24f, .56f, .37f);
    public static readonly Color Invalid = new Color(.85f, .36f, .28f);
    public static readonly Color ValidFill = new Color(.76f, .90f, .76f);
    public static readonly Color InvalidFill = new Color(1f, .82f, .74f);

    public static void ApplyBorder(Graphic surface)
    {
        if (surface == null) return;
        var outline = surface.GetComponent<Outline>() ?? surface.gameObject.AddComponent<Outline>();
        outline.enabled = true;
        outline.effectColor = Border;
        outline.effectDistance = BorderStroke;
        outline.useGraphicAlpha = false;
        // ColorTint multiplies the outline too. Keep the border identical in
        // normal, hovered and disabled controls; their fills convey state.
        var control = surface.GetComponent<Selectable>();
        if (control == null) return;
        control.transition = Selectable.Transition.None;
        if (control.targetGraphic != null) control.targetGraphic.canvasRenderer.SetColor(Color.white);
    }
}
