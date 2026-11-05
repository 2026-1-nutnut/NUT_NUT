using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(GridLayoutGroup))]
public sealed class BagGridUI : MonoBehaviour
{
    [SerializeField] private BagSlotUI slotPrefab;
    [SerializeField] private GridLayoutGroup layout;
    [SerializeField] private Vector2 cellSize = new Vector2(112f, 112f);
    [SerializeField] private Vector2 spacing = new Vector2(2f, 2f);
    [SerializeField] private Vector2 maxDisplaySize = new Vector2(568f, 348f);
    [SerializeField] private Text capacityLabel;
    private readonly List<BagSlotUI> slots = new List<BagSlotUI>();
    private readonly List<BagSlotUI> itemViews = new List<BagSlotUI>();

    public int Columns { get; private set; }
    public int Rows { get; private set; }
    public int SlotCount => slots.Count;
    public int ItemViewCount { get; private set; }

    public BagSlotUI GetSlot(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Columns || y >= Rows)
            return null;
        int index = y * Columns + x;
        return index < slots.Count ? slots[index] : null;
    }

    public void Refresh(PlayerInventory inventory)
    {
        int width = inventory != null ? inventory.BagWidth : 0;
        int height = inventory != null ? inventory.BagHeight : 0;
        if (width != Columns || height != Rows || slots.Count != width * height)
            Rebuild(width, height);

        foreach (BagSlotUI slot in slots)
            slot.ShowCell(null);
        int viewIndex = 0;
        int occupied = 0;

        if (inventory != null) foreach (InventoryPlacement placement in inventory.Placements)
        {
            for (int y = 0; y < placement.Size.y; y++)
            {
                for (int x = 0; x < placement.Size.x; x++)
                {
                    BagSlotUI slot = GetSlot(placement.Position.x + x, placement.Position.y + y);
                    if (slot != null)
                        slot.ShowCell(placement.Item);
                }
            }
            occupied += placement.Size.x * placement.Size.y;
            BagSlotUI view = GetItemView(viewIndex++);
            view.gameObject.SetActive(true);
            var itemRect = (RectTransform)view.transform;
            itemRect.anchorMin = itemRect.anchorMax = itemRect.pivot = new Vector2(0, 1);
            itemRect.anchoredPosition = new Vector2(placement.Position.x * (cellSize.x + spacing.x),
                -placement.Position.y * (cellSize.y + spacing.y));
            itemRect.sizeDelta = new Vector2(placement.Size.x * cellSize.x + (placement.Size.x - 1) * spacing.x,
                placement.Size.y * cellSize.y + (placement.Size.y - 1) * spacing.y);
            view.Show(placement.Item);
            view.ShowFootprint(placement.Size);
            view.transform.SetAsLastSibling();
        }
        ItemViewCount = viewIndex;
        for (int i = viewIndex; i < itemViews.Count; i++) itemViews[i].gameObject.SetActive(false);
        if (capacityLabel != null) capacityLabel.text = $"{width} x {height}   /   {occupied:00} OF {width * height:00} CELLS";
    }

    private BagSlotUI GetItemView(int index)
    {
        if (index < itemViews.Count) return itemViews[index];
        BagSlotUI view = Instantiate(slotPrefab, transform, false);
        view.name = "InventoryItem_TEMP";
        view.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        itemViews.Add(view);
        return view;
    }

    private void Rebuild(int width, int height)
    {
        foreach (BagSlotUI slot in slots)
        {
            // Destroy is deferred in Play mode; hide retired cells immediately.
            slot.gameObject.SetActive(false);
            if (Application.isPlaying)
                Destroy(slot.gameObject);
            else
                DestroyImmediate(slot.gameObject);
        }
        slots.Clear();
        foreach (BagSlotUI view in itemViews)
        {
            view.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(view.gameObject);
            else DestroyImmediate(view.gameObject);
        }
        itemViews.Clear();
        ItemViewCount = 0;
        Columns = width;
        Rows = height;
        if (layout == null)
            layout = GetComponent<GridLayoutGroup>();
        layout.cellSize = cellSize;
        layout.spacing = spacing;
        layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
        layout.startAxis = GridLayoutGroup.Axis.Horizontal;
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = Mathf.Max(1, width);
        var rect = (RectTransform)transform;
        rect.sizeDelta = new Vector2(width * cellSize.x + Mathf.Max(0, width - 1) * spacing.x,
            height * cellSize.y + Mathf.Max(0, height - 1) * spacing.y);
        float fitX = Mathf.Max(1f, maxDisplaySize.x) / Mathf.Max(1f, rect.sizeDelta.x);
        float fitY = Mathf.Max(1f, maxDisplaySize.y) / Mathf.Max(1f, rect.sizeDelta.y);
        rect.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(fitX, fitY));
        if (slotPrefab == null)
            return;
        for (int i = 0; i < width * height; i++)
        {
            BagSlotUI slot = Instantiate(slotPrefab, transform, false);
            slot.name = $"BagSlot_TEMP_{i % width}_{i / width}";
            slots.Add(slot);
        }
    }
}
