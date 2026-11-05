using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[RequireComponent(typeof(GridLayoutGroup))]
public sealed class BagGridUI : MonoBehaviour
{
    [SerializeField] private BagSlotUI slotPrefab;
    [SerializeField] private GridLayoutGroup layout;
    [SerializeField] private Vector2 cellSize = new Vector2(112f, 112f);
    [SerializeField] private Vector2 spacing = new Vector2(2f, 2f);
    [SerializeField] private Vector2 maxDisplaySize = new Vector2(568f, 348f);
    [SerializeField] private Text capacityLabel;
    [SerializeField] private Text interactionLabel;
    private readonly List<BagSlotUI> slots = new List<BagSlotUI>();
    private readonly List<BagSlotUI> itemViews = new List<BagSlotUI>();

    public int Columns { get; private set; }
    public int Rows { get; private set; }
    public int SlotCount => slots.Count;
    public int ItemViewCount { get; private set; }
    public bool IsDragging => draggedView != null;
    private PlayerInventory inventory;
    private BagSlotUI draggedView;
    private InventoryPlacement dragOrigin;
    private Vector2Int grabCell;
    private Vector2Int dropPosition;
    private bool dragRotated;
    private bool validDrop;
    private Vector2 lastPointerPosition;
    private Camera eventCamera;

    private void Update()
    {
        if (!IsDragging || Keyboard.current == null) return;
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelDrag();
            return;
        }
        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            Vector2Int oldSize = DragSize;
            grabCell = dragRotated ? new Vector2Int(grabCell.y, oldSize.x - 1 - grabCell.x) :
                new Vector2Int(oldSize.y - 1 - grabCell.y, grabCell.x);
            dragRotated = !dragRotated;
            UpdateDragPreview();
        }
    }

    private void OnDisable()
    {
        if (!IsDragging) return;
        draggedView = null;
        // Parent deactivation forbids sibling reordering. InventoryUI refreshes
        // all tiles when the panel opens again; the model was never changed.
        if (gameObject.activeInHierarchy) Refresh(inventory);
    }
    private void OnApplicationFocus(bool focused)
    {
        if (!focused) CancelDrag();
    }

    private Vector2Int DragSize => dragRotated == dragOrigin.IsRotated ? dragOrigin.Size :
        new Vector2Int(dragOrigin.Size.y, dragOrigin.Size.x);

    public void BeginItemDrag(BagSlotUI view, PointerEventData pointer)
    {
        if (inventory == null || IsDragging) return;
        foreach (InventoryPlacement placement in inventory.Placements)
        {
            if (placement.Id != view.PlacementId) continue;
            dragOrigin = placement;
            draggedView = view;
            dragRotated = placement.IsRotated;
            eventCamera = pointer.pressEventCamera;
            lastPointerPosition = pointer.position;
            grabCell = ScreenCell(pointer.pressPosition) - placement.Position;
            grabCell.x = Mathf.Clamp(grabCell.x, 0, placement.Size.x - 1);
            grabCell.y = Mathf.Clamp(grabCell.y, 0, placement.Size.y - 1);
            view.transform.SetAsLastSibling();
            UpdateDragPreview();
            return;
        }
    }

    public void DragItem(PointerEventData pointer)
    {
        if (!IsDragging) return;
        lastPointerPosition = pointer.position;
        UpdateDragPreview();
    }

    public void EndItemDrag(PointerEventData pointer)
    {
        if (!IsDragging) return;
        lastPointerPosition = pointer.position;
        UpdateDragPreview();
        long id = dragOrigin.Id;
        bool rotated = dragRotated;
        Vector2Int target = dropPosition;
        bool canDrop = validDrop;
        draggedView = null;
        if (canDrop) inventory.TryMove(id, target, rotated);
        // Re-render also handles invalid drops and successful no-ops, which do
        // not emit inventory events. The model stays untouched until this point.
        Refresh(inventory);
    }

    public void CancelDrag()
    {
        if (!IsDragging) return;
        draggedView = null;
        Refresh(inventory);
    }

    private Vector2Int ScreenCell(Vector2 position)
    {
        var rect = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, position, eventCamera, out Vector2 local);
        return new Vector2Int(Mathf.FloorToInt((local.x - rect.rect.xMin) / (cellSize.x + spacing.x)),
            Mathf.FloorToInt((rect.rect.yMax - local.y) / (cellSize.y + spacing.y)));
    }

    private void UpdateDragPreview()
    {
        dropPosition = ScreenCell(lastPointerPosition) - grabCell;
        validDrop = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, lastPointerPosition, eventCamera) &&
            inventory.CanMove(dragOrigin.Id, dropPosition, dragRotated);
        PositionView(draggedView, dropPosition, DragSize);
        draggedView.ShowFootprint(DragSize);
        draggedView.ShowOrientation(dragRotated);
        draggedView.ShowDragPreview(validDrop);
        if (interactionLabel != null) interactionLabel.text = validDrop ? "DROP TO PLACE   /   [ R ] ROTATE   /   [ ESC ] CANCEL" :
            "BLOCKED   /   [ R ] ROTATE   /   [ ESC ] CANCEL";
    }

    private void PositionView(BagSlotUI view, Vector2Int position, Vector2Int size)
    {
        var rect = (RectTransform)view.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(position.x * (cellSize.x + spacing.x), -position.y * (cellSize.y + spacing.y));
        rect.sizeDelta = new Vector2(size.x * cellSize.x + (size.x - 1) * spacing.x, size.y * cellSize.y + (size.y - 1) * spacing.y);
    }

    public BagSlotUI GetSlot(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Columns || y >= Rows)
            return null;
        int index = y * Columns + x;
        return index < slots.Count ? slots[index] : null;
    }

    public void Refresh(PlayerInventory inventory)
    {
        // Any external inventory change invalidates the current preview. Stable
        // placement IDs prevent accidentally moving another identical copy.
        draggedView = null;
        this.inventory = inventory;
        if (interactionLabel != null) interactionLabel.text = "DRAG TO MOVE   /   [ R ] ROTATE WHILE DRAGGING";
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
            PositionView(view, placement.Position, placement.Size);
            view.Show(placement.Item);
            view.ShowFootprint(placement.Size);
            view.ShowOrientation(placement.IsRotated);
            view.BindPlacement(this, placement.Id);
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
