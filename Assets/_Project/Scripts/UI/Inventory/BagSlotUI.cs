using UnityEngine;
using UnityEngine.UI;

public sealed class BagSlotUI : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private Text itemLabel;
    [SerializeField] private Image itemIcon;
    [SerializeField] private Text footprintLabel;
    [SerializeField] private Color emptyColor = new Color(0.055f, 0.055f, 0.052f);
    [SerializeField] private Color occupiedColor = new Color(0.16f, 0.17f, 0.145f);

    public ItemData Item { get; private set; }
    public string DisplayedName => itemLabel != null ? itemLabel.text : string.Empty;

    public void Show(ItemData item)
    {
        Item = item;
        if (background != null)
            background.color = item != null ? occupiedColor : emptyColor;
        if (itemLabel != null)
        {
            itemLabel.text = ItemName(item);
            itemLabel.enabled = item != null;
        }
        if (itemIcon != null)
        {
            itemIcon.sprite = item != null ? item.icon : null;
            itemIcon.enabled = itemIcon.sprite != null;
        }
        if (footprintLabel != null)
        {
            footprintLabel.text = item != null ? $"{item.iconSize.x}x{item.iconSize.y}" : string.Empty;
            footprintLabel.enabled = item != null;
        }
    }

    // Cells retain occupancy data for queries; only the placement overlay draws
    // the item's name and icon, once across its complete rectangular footprint.
    public void ShowCell(ItemData item)
    {
        Show(item);
        if (itemLabel != null) itemLabel.enabled = false;
        if (itemIcon != null) itemIcon.enabled = false;
        if (footprintLabel != null) footprintLabel.enabled = false;
    }

    public void ShowFootprint(Vector2Int size)
    {
        if (footprintLabel != null) footprintLabel.text = $"{size.x}x{size.y}";
    }

    public static string ItemName(ItemData item) => item == null ? string.Empty :
        string.IsNullOrWhiteSpace(item.displayName) ? item.name : item.displayName;
}
