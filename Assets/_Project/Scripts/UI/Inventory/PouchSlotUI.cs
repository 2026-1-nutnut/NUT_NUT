using UnityEngine;
using UnityEngine.UI;

public sealed class PouchSlotUI : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private Text itemLabel;
    [SerializeField] private Color emptyColor = new Color(0.12f, 0.16f, 0.14f);
    [SerializeField] private Color occupiedColor = new Color(0.40f, 0.31f, 0.17f);

    public ItemData DisplayedItem { get; private set; }
    public string DisplayedName => itemLabel != null ? itemLabel.text : string.Empty;

    public void Refresh(PlayerInventory inventory)
    {
        DisplayedItem = inventory != null ? inventory.GetPouch() : null;
        if (background != null)
            background.color = DisplayedItem != null ? occupiedColor : emptyColor;
        if (itemLabel != null)
            itemLabel.text = DisplayedItem != null ? DisplayedItem.name : "EMPTY";
    }
}
