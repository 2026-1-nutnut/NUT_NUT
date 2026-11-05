using UnityEngine;
using UnityEngine.UI;

public sealed class PouchSlotUI : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private Text itemLabel;
    [SerializeField] private Image itemIcon;
    [SerializeField] private Text statusLabel;
    [SerializeField] private Color emptyColor = new Color(0.055f, 0.055f, 0.052f);
    [SerializeField] private Color occupiedColor = new Color(0.19f, 0.13f, 0.12f);

    public ItemData DisplayedItem { get; private set; }
    public string DisplayedName => itemLabel != null ? itemLabel.text : string.Empty;

    public void Refresh(PlayerInventory inventory)
    {
        DisplayedItem = inventory != null ? inventory.GetPouch() : null;
        if (background != null)
            background.color = DisplayedItem != null ? occupiedColor : emptyColor;
        if (itemLabel != null)
            itemLabel.text = DisplayedItem != null ? BagSlotUI.ItemName(DisplayedItem) : "EMPTY";
        if (itemIcon != null)
        {
            itemIcon.sprite = DisplayedItem != null ? DisplayedItem.icon : null;
            itemIcon.enabled = itemIcon.sprite != null;
        }
        if (statusLabel != null) statusLabel.text = DisplayedItem != null ? "1 / 1" : "0 / 1";
    }
}
