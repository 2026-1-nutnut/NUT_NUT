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
    [SerializeField] private PouchSlotUI pouchSlot;
    [SerializeField, Range(0f, 1f)] private float magnetStrength = .65f;
    [SerializeField, Range(.05f, .5f)] private float magnetRadius = .38f;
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
    private Vector2 grabOffset;
    private Vector2Int dropPosition;
    private bool dragRotated;
    private bool validDrop;
    private Vector2 lastPointerPosition;
    private Camera eventCamera;
    private bool dragFromPouch;
    private bool dropToPouch;
    private BagSlotUI pouchDragView;
    private RectTransform dropHint;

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
            Vector2 oldBounds = ViewSize(DragSize);
            grabOffset = dragRotated ? new Vector2(grabOffset.y, oldBounds.x - grabOffset.x) :
                new Vector2(oldBounds.y - grabOffset.y, grabOffset.x);
            dragRotated = !dragRotated;
            UpdateDragPreview();
        }
    }

    private void OnDisable()
    {
        if (!IsDragging) return;
        draggedView = null;
        ResetDragVisuals();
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
            dragFromPouch = false;
            dragRotated = placement.IsRotated;
            eventCamera = pointer.pressEventCamera;
            lastPointerPosition = pointer.position;
            grabOffset = ScreenLocal(pointer.pressPosition) - Vector2.Scale(placement.Position, Pitch);
            Vector2 bounds = ViewSize(placement.Size);
            grabOffset = new Vector2(Mathf.Clamp(grabOffset.x, 0, bounds.x), Mathf.Clamp(grabOffset.y, 0, bounds.y));
            view.transform.SetAsLastSibling();
            view.SetFloating(true);
            UpdateDragPreview();
            return;
        }
    }

    public void BeginPouchDrag(PointerEventData pointer)
    {
        if (inventory == null || IsDragging || !inventory.PouchPlacement.HasValue) return;
        dragOrigin = inventory.PouchPlacement.Value;
        dragFromPouch = true;
        dragRotated = dragOrigin.IsRotated;
        eventCamera = pointer.pressEventCamera;
        lastPointerPosition = pointer.position;
        if (pouchDragView == null)
        {
            pouchDragView = Instantiate(slotPrefab, transform, false);
            pouchDragView.name = "PouchDragPreview_TEMP";
            pouchDragView.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }
        draggedView = pouchDragView;
        draggedView.gameObject.SetActive(true);
        draggedView.Show(dragOrigin.Item);
        draggedView.BindPlacement(this, dragOrigin.Id);
        SetPouchGrabOffset(pointer.pressPosition);
        draggedView.SetFloating(true);
        UpdateDragPreview();
    }

    private void SetPouchGrabOffset(Vector2 pressPosition)
    {
        Vector2 fraction = pouchSlot != null ? pouchSlot.GrabFraction(pressPosition, eventCamera) : new Vector2(.5f, .5f);
        grabOffset = Vector2.Scale(fraction, ViewSize(DragSize));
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
        bool fromPouch = dragFromPouch;
        bool toPouch = dropToPouch;
        draggedView = null;
        if (canDrop)
        {
            if (toPouch)
            {
                if (!fromPouch) inventory.TryMoveToPouch(id, rotated);
            }
            else if (fromPouch) inventory.TryMoveFromPouch(target, rotated);
            else inventory.TryMove(id, target, rotated);
        }
        // Re-render also handles invalid drops and successful no-ops, which do
        // not emit inventory events. The model stays untouched until this point.
        Refresh(inventory);
        if (pouchSlot != null) pouchSlot.Refresh(inventory);
    }

    public void CancelDrag()
    {
        if (!IsDragging) return;
        draggedView = null;
        Refresh(inventory);
    }

    private Vector2 Pitch => cellSize + spacing;
    private Vector2 ViewSize(Vector2Int size) => Vector2.Scale(size, cellSize) +
        Vector2.Scale(new Vector2(size.x - 1, size.y - 1), spacing);

    private Vector2 ScreenLocal(Vector2 position)
    {
        var rect = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, position, eventCamera, out Vector2 local);
        return new Vector2(local.x - rect.rect.xMin, rect.rect.yMax - local.y);
    }

    private void UpdateDragPreview()
    {
        Vector2 freePosition = ScreenLocal(lastPointerPosition) - grabOffset;
        dropPosition = new Vector2Int(Mathf.RoundToInt(freePosition.x / Pitch.x), Mathf.RoundToInt(freePosition.y / Pitch.y));
        dropToPouch = pouchSlot != null && pouchSlot.Contains(lastPointerPosition, eventCamera);
        bool insideGrid = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, lastPointerPosition, eventCamera);
        validDrop = dropToPouch ? (dragFromPouch || inventory.CanMoveToPouch(dragOrigin.Id)) :
            insideGrid && (dragFromPouch ? inventory.CanMoveFromPouch(dropPosition, dragRotated) :
                inventory.CanMove(dragOrigin.Id, dropPosition, dragRotated));

        Vector2 snapped = Vector2.Scale(dropPosition, Pitch);
        Vector2 delta = snapped - freePosition;
        float influence = validDrop && !dropToPouch ? Mathf.Clamp01(1f - delta.magnitude / (Mathf.Min(Pitch.x, Pitch.y) * magnetRadius)) : 0;
        influence = influence * influence * (3f - 2f * influence) * magnetStrength;
        PositionView(draggedView, freePosition + delta * influence, DragSize);
        draggedView.ShowFootprint(DragSize);
        draggedView.ShowOrientation(dragRotated);
        draggedView.ShowDragPreview(validDrop);
        ShowDropHint(insideGrid && !dropToPouch, snapped, DragSize, validDrop);
        if (pouchSlot != null) pouchSlot.PreviewDrop(dropToPouch, validDrop, dragFromPouch);
        if (interactionLabel != null) interactionLabel.text = dropToPouch ?
            (validDrop ? "DROP IN CHEEK POUCH   /   ONE ITEM, ANY SIZE" : "POUCH FULL   /   ONE ITEM ONLY") :
            validDrop ? "DROP TO PLACE   /   [ R ] ROTATE   /   [ ESC ] CANCEL" :
            "BLOCKED   /   [ R ] ROTATE   /   [ ESC ] CANCEL";
    }

    private void PositionView(BagSlotUI view, Vector2Int position, Vector2Int size) => PositionView(view, Vector2.Scale(position, Pitch), size);

    private void PositionView(BagSlotUI view, Vector2 position, Vector2Int size)
    {
        var rect = (RectTransform)view.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(position.x, -position.y);
        rect.sizeDelta = ViewSize(size);
    }

    private void ShowDropHint(bool visible, Vector2 position, Vector2Int size, bool valid)
    {
        if (dropHint == null && visible)
        {
            var go = new GameObject("InventoryDropHint_TEMP", typeof(RectTransform), typeof(Image), typeof(LayoutElement), typeof(Outline));
            dropHint = (RectTransform)go.transform;
            dropHint.SetParent(transform, false);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            go.GetComponent<Image>().raycastTarget = false;
            go.GetComponent<Outline>().effectDistance = new Vector2(1, -1);
        }
        if (dropHint == null) return;
        dropHint.gameObject.SetActive(visible);
        if (!visible) return;
        dropHint.anchorMin = dropHint.anchorMax = dropHint.pivot = new Vector2(0, 1);
        dropHint.anchoredPosition = new Vector2(position.x, -position.y);
        dropHint.sizeDelta = ViewSize(size);
        Color tint = valid ? new Color(.4f, .75f, .4f, .24f) : new Color(.9f, .25f, .2f, .24f);
        dropHint.GetComponent<Image>().color = tint;
        dropHint.GetComponent<Outline>().effectColor = new Color(tint.r, tint.g, tint.b, .8f);
    }

    private void ResetDragVisuals()
    {
        foreach (var view in itemViews) view.SetFloating(false);
        if (pouchDragView != null)
        {
            pouchDragView.SetFloating(false);
            pouchDragView.gameObject.SetActive(false);
        }
        if (dropHint != null) dropHint.gameObject.SetActive(false);
        if (pouchSlot != null) pouchSlot.PreviewDrop(false, false, false);
        dragFromPouch = false;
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
        ResetDragVisuals();
        this.inventory = inventory;
        if (pouchSlot != null) pouchSlot.BindDrag(this);
        if (interactionLabel != null) interactionLabel.text = "DRAG TO MOVE / POUCH   /   [ R ] ROTATE";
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
