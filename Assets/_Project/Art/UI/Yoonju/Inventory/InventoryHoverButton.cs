using UnityEngine.EventSystems;
using UnityEngine.UI;

// Availability controls clicks. The inventory palette follows the pointer on every button.
public sealed class InventoryHoverButton : Button
{
    private bool pointerInside;

    public override void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
        base.OnPointerEnter(eventData);
        DoStateTransition(SelectionState.Highlighted, true);
    }

    public override void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        base.OnPointerExit(eventData);
        DoStateTransition(SelectionState.Normal, true);
    }

    protected override void OnDisable()
    {
        pointerInside = false;
        base.OnDisable();
    }

    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        base.DoStateTransition(pointerInside ? SelectionState.Highlighted : SelectionState.Normal, instant);
    }
}

