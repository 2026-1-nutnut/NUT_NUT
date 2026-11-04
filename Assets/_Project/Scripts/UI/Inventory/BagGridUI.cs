using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(GridLayoutGroup))]
public sealed class BagGridUI : MonoBehaviour
{
    [SerializeField] private BagSlotUI slotPrefab;
    [SerializeField] private GridLayoutGroup layout;
    [SerializeField] private Vector2 cellSize = new Vector2(82f, 82f);
    [SerializeField] private Vector2 spacing = new Vector2(8f, 8f);
    [SerializeField] private Vector2 maxDisplaySize = new Vector2(432f, 280f);
    private readonly List<BagSlotUI> slots = new List<BagSlotUI>();

    public int Columns { get; private set; }
    public int Rows { get; private set; }
    public int SlotCount => slots.Count;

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
            slot.Show(null);
        if (inventory == null)
            return;

        foreach (InventoryPlacement placement in inventory.Placements)
        {
            for (int y = 0; y < placement.Size.y; y++)
            {
                for (int x = 0; x < placement.Size.x; x++)
                {
                    BagSlotUI slot = GetSlot(placement.Position.x + x, placement.Position.y + y);
                    if (slot != null)
                        slot.Show(placement.Item);
                }
            }
        }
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
