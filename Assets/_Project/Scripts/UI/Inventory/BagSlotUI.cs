using UnityEngine;
using UnityEngine.UI;

public sealed class BagSlotUI : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private Text itemLabel;
    [SerializeField] private Color emptyColor = new Color(0.12f, 0.16f, 0.14f);
    [SerializeField] private Color occupiedColor = new Color(0.40f, 0.31f, 0.17f);

    public ItemData Item { get; private set; }
    public string DisplayedName => itemLabel != null ? itemLabel.text : string.Empty;

    public void Show(ItemData item)
    {
        Item = item;
        if (background != null)
            background.color = item != null ? occupiedColor : emptyColor;
        if (itemLabel != null)
            itemLabel.text = item != null ? item.name : string.Empty;
    }
}
