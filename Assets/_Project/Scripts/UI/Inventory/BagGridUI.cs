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
    [SerializeField] private Vector2 cellSize = new Vector2(35.28f, 35.28f);
    [SerializeField] private Vector2 spacing = new Vector2(3f, 3f);
    [SerializeField] private Vector2 maxDisplaySize = new Vector2(312f, 270f);
    [SerializeField] private Text capacityLabel;
    [SerializeField] private Text interactionLabel;
    [SerializeField] private PouchSlotUI pouchSlot;
    [SerializeField] private BagEquipmentUI bagEquipment;
    [SerializeField] private FootwearEquipmentUI footwearEquipment;
    [SerializeField] private Text detailLabel;
    [SerializeField] private Text detailTitle;
    [SerializeField] private Text detailMeta;
    [SerializeField] private Image detailIcon;
    [SerializeField] private InventoryWorldDropper worldDropper;
    [SerializeField, Range(0f, 1f)] private float magnetStrength = .65f;
    [SerializeField, Range(.05f, .5f)] private float magnetRadius = .38f;
    private readonly List<BagSlotUI> slots = new List<BagSlotUI>();
    private readonly List<BagSlotUI> itemViews = new List<BagSlotUI>();
    private readonly List<RaycastResult> activationHits = new List<RaycastResult>();
    private readonly Image[] quickSlotBadges = new Image[PlayerInventory.QuickSlotCount];

    public int Columns { get; private set; }
    public int Rows { get; private set; }
    public int SlotCount => slots.Count;
    public int ItemViewCount { get; private set; }
    public bool IsDragging => draggedView != null;
    internal float HideBoxCooldownRemaining => inventory != null ? inventory.HideBoxCooldownRemaining : 0f;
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
    private bool dropToBag;
    private bool dropToShoes;
    private bool dropToWorld;
    private string worldDropReason;
    private BagSlotUI pouchDragView;
    private RectTransform dropHint;
    private RectTransform scrollViewport;
    private RectTransform scrollFrame;
    private ScrollRect scrollRect;
    private Scrollbar horizontalScrollbar;
    private Scrollbar verticalScrollbar;
    [SerializeField] private InventoryItemPopup itemPopup;
    private bool placingFromMenu;
    private Button equipmentMenu;
    private long equipmentMenuPlacementId;
    private Camera equipmentMenuCamera;

    public void HoverItem(BagSlotUI source)
    {
        if (itemPopup == null || IsDragging || source.Item == null ||
            (equipmentMenu != null && equipmentMenu.gameObject.activeSelf)) return;
        var item = source.Item;
        bool canUse = RaidUtilityItems.Current != null && item is RaidUtilityItemData;
        bool canPlace = NestInteriorPlacement.CanStartHere && item.category == ItemCategory.Interior;
        string hint = canPlace ? (canUse ? "[E] 배치  ·  [F] 사용" : "[E] 배치") : (canUse ? "[F] 사용" : null);
        itemPopup.Open(source, hint);
    }

    internal void UnhoverItem(BagSlotUI source)
    {
        if (itemPopup != null) itemPopup.Close(source);
    }

    internal void OpenPouchEquipmentMenu(PointerEventData pointer)
    {
        if (inventory?.PouchPlacement is InventoryPlacement placement)
            OpenEquipmentMenu(placement.Id, pointer);
    }

    internal void OpenEquipmentMenu(long placementId, PointerEventData pointer)
    {
        CloseEquipmentMenu();
        if (IsDragging || inventory == null || !inventory.TryGetPlacement(placementId, out var placement) ||
            (bagEquipment?.IsBag(placement.Item) != true && footwearEquipment?.IsFootwear(placement.Item) != true))
            return;

        var parent = GetComponentInParent<InventoryUI>()?.EquipmentMenuBoundary;
        if (parent == null) return;
        equipmentMenuCamera = pointer.pressEventCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, pointer.position, equipmentMenuCamera, out var local))
            return;
        if (itemPopup != null) itemPopup.Close();
        if (equipmentMenu == null) BuildEquipmentMenu(parent);

        var rect = (RectTransform)equipmentMenu.transform;
        var size = rect.sizeDelta;
        var bounds = parent.rect;
        float x = local.x + 4f;
        if (x + size.x > bounds.xMax) x = local.x - size.x - 4f;
        rect.anchoredPosition = new Vector2(
            Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x)) - bounds.xMin,
            Mathf.Clamp(local.y, Mathf.Min(bounds.yMax, bounds.yMin + size.y), bounds.yMax) - bounds.yMax);
        rect.SetAsLastSibling();
        equipmentMenuPlacementId = placementId;
        equipmentMenu.gameObject.SetActive(true);
    }

    private void BuildEquipmentMenu(RectTransform parent)
    {
        var menu = new GameObject("Equipment Context Menu", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)menu.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(154f, 42f);
        var background = menu.GetComponent<Image>();
        background.color = InventoryTheme.Button;
        equipmentMenu = menu.GetComponent<Button>();
        equipmentMenu.targetGraphic = background;
        equipmentMenu.navigation = new Navigation { mode = Navigation.Mode.None };
        InventoryTheme.ApplyBorder(background);
        equipmentMenu.onClick.AddListener(EquipFromMenu);

        var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.font = Resources.Load<PickupFeedbackStyle>("NutNutPickupFeedbackStyle")?.Font ??
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 22;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = InventoryTheme.Ink;
        label.text = "장비 착용";
        label.raycastTarget = false;
    }

    private void EquipFromMenu()
    {
        long id = equipmentMenuPlacementId;
        CloseEquipmentMenu();
        if (inventory == null || !inventory.TryGetPlacement(id, out var placement)) return;
        if (!Equip(placement) && interactionLabel != null)
            interactionLabel.text = "지금은 이 아이템을 착용할 수 없어요.";
    }

    private bool Equip(InventoryPlacement placement)
    {
        if (bagEquipment?.IsBag(placement.Item) == true)
            return bagEquipment.EquipItem(placement.Item, placement.Id);
        return footwearEquipment != null && footwearEquipment.TryEquip(placement.Item, placement.Id);
    }

    private void CloseEquipmentMenu()
    {
        if (equipmentMenu != null) equipmentMenu.gameObject.SetActive(false);
        equipmentMenuPlacementId = 0;
    }

    internal void UseItemAtPointer(bool placingInterior)
    {
        var eventSystem = EventSystem.current;
        var mouse = Mouse.current;
        if (inventory == null || eventSystem == null || mouse == null) return;

        var pointer = new PointerEventData(eventSystem) { position = mouse.position.ReadValue() };
        eventSystem.RaycastAll(pointer, activationHits);
        var source = activationHits.Count > 0 ? activationHits[0].gameObject.GetComponentInParent<BagSlotUI>() : null;
        activationHits.Clear();
        if (source == null || !itemViews.Contains(source) ||
            !inventory.TryGetPlacement(source.PlacementId, out var placement))
        {
            if (placingInterior && NestInteriorPlacement.CanStartHere && inventory.TryGetQuickItem(out var held) &&
                held.Item.category == ItemCategory.Interior)
                BeginInteriorPlacement(held);
            return;
        }

        if (placingInterior)
        {
            if (placement.Item.category == ItemCategory.Interior && NestInteriorPlacement.CanStartHere)
            {
                string reason = BeginInteriorPlacement(placement);
                if (itemPopup != null) itemPopup.ShowFeedback(source, reason);
            }
            return;
        }

        var raid = RaidUtilityItems.Current;
        if (raid != null && placement.Item is RaidUtilityItemData utility &&
            !raid.TryUse(inventory, placement, utility) && itemPopup != null)
            itemPopup.ShowFeedback(source, raid.LastUseFailure);
    }

    private string BeginInteriorPlacement(InventoryPlacement placement)
    {
        if (worldDropper == null || !worldDropper.TryFindPrefab(placement.Item, out var prefab))
            return "배치 모델을 찾을 수 없어요.";
        return NestInteriorPlacement.StartPlacement(inventory, placement, prefab);
    }

    public string UsePopupAction(BagSlotUI source, InventoryItemPopup.Action action)
    {
        if (inventory == null || !inventory.TryGetPlacement(source.PlacementId, out var item))
            return "아이템을 찾을 수 없어요.";
        switch (action)
        {
            case InventoryItemPopup.Action.ToPouch:
                return inventory.TryMoveToPouch(item.Id) ? null : "볼주머니를 먼저 비워 주세요.";
            case InventoryItemPopup.Action.Equip:
                return Equip(item) ? null : "지금은 이 아이템을 착용할 수 없어요.";
            case InventoryItemPopup.Action.BeginPlacement:
                if (item.Item.category == ItemCategory.Interior)
                    return BeginInteriorPlacement(item);
                if (Mouse.current == null) return "마우스로 놓을 위치를 선택해 주세요.";
                var pointer = new PointerEventData(EventSystem.current);
                pointer.position = Mouse.current.position.ReadValue();
                pointer.pressPosition = RectTransformUtility.WorldToScreenPoint(null, source.transform.TransformPoint(((RectTransform)source.transform).rect.center));
                BeginItemDrag(source, pointer);
                placingFromMenu = IsDragging;
                return null;
            case InventoryItemPopup.Action.DiscardStack:
                // Preserve recoverable world drops wherever the scene supports them.
                if (FindFirstObjectByType<PlayerInteractor>() != null && worldDropper != null)
                    return worldDropper.TryDrop(inventory, item.Id, out string reason) ? null : reason;
                return inventory.TryDiscardPlacement(item.Id, out _) ? null : "작은 가방 밖의 아이템을 먼저 옮겨 주세요.";
            default:
                throw new System.ArgumentOutOfRangeException(nameof(action));
        }
    }

    private void Update()
    {
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        if (equipmentMenu != null && equipmentMenu.gameObject.activeSelf &&
            (IsDragging || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) &&
                !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)equipmentMenu.transform,
                    mouse.position.ReadValue(), equipmentMenuCamera))))
            CloseEquipmentMenu();
        if (keyboard == null || !IsDragging) return;
        if (placingFromMenu && Mouse.current != null)
        {
            var pointer = new PointerEventData(EventSystem.current) { position = Mouse.current.position.ReadValue() };
            if (Mouse.current.leftButton.wasPressedThisFrame) { EndItemDrag(pointer); return; }
            DragItem(pointer);
        }
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (!DebugPanel_TEMP.BlocksEscape) CancelDrag();
            return;
        }
        if (keyboard.rKey.wasPressedThisFrame) RotateDrag();
    }

    private void OnDisable()
    {
        CloseEquipmentMenu();
        if (itemPopup != null) itemPopup.Close();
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

    private void RotateDrag()
    {
        var rect = (RectTransform)draggedView.transform;
        Vector2 topLeft = new Vector2(rect.anchoredPosition.x, -rect.anchoredPosition.y);
        Vector2 center = topLeft + rect.rect.size * .5f;
        dragRotated = !dragRotated;
        grabOffset = ScreenLocal(lastPointerPosition) - center + ViewSize(DragSize) * .5f;
        UpdateDragPreview(applyMagnet: false);
    }

    public void BeginItemDrag(BagSlotUI view, PointerEventData pointer)
    {
        if (inventory == null || IsDragging) return;
        foreach (InventoryPlacement placement in inventory.Placements)
        {
            if (placement.Id != view.PlacementId) continue;
            dragOrigin = placement;
            if (itemPopup != null) itemPopup.Close();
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
        draggedView.ShowStackCount(dragOrigin.Count);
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
        if (!IsDragging || pointer.position == lastPointerPosition) return;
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
        bool toBag = dropToBag;
        bool toShoes = dropToShoes;
        bool toWorld = dropToWorld;
        string feedback = toBag ? bagEquipment.DropMessage(dragOrigin.Item, canDrop) :
            toShoes ? footwearEquipment.DropMessage(dragOrigin.Item) : toWorld ? worldDropReason : null;
        draggedView = null;
        if (canDrop)
        {
            if (toWorld)
            {
                bool dropped = worldDropper.TryDrop(inventory, id, out string reason);
                feedback = dropped ? $"{BagSlotUI.ItemName(dragOrigin.Item)} {dragOrigin.Count}개를 버렸어요" : reason;
            }
            else if (toBag)
                feedback = bagEquipment.EquipItem(dragOrigin.Item, id) ? "가방을 착용했어요" : bagEquipment.DropMessage(dragOrigin.Item, false);
            else if (toShoes)
                feedback = footwearEquipment.TryEquip(dragOrigin.Item, id) ? "신발을 착용했어요 · 효과 적용" : footwearEquipment.DropMessage(dragOrigin.Item);
            else if (toPouch)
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
        if (feedback != null && interactionLabel != null) interactionLabel.text = feedback;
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

    private void UpdateDragPreview(bool applyMagnet = true)
    {
        Vector2 freePosition = ScreenLocal(lastPointerPosition) - grabOffset;
        dropPosition = new Vector2Int(Mathf.RoundToInt(freePosition.x / Pitch.x), Mathf.RoundToInt(freePosition.y / Pitch.y));
        dropToBag = bagEquipment != null && bagEquipment.Contains(lastPointerPosition, eventCamera);
        dropToShoes = !dropToBag && footwearEquipment != null && footwearEquipment.Contains(lastPointerPosition, eventCamera);
        dropToPouch = !dropToBag && !dropToShoes && pouchSlot != null && pouchSlot.Contains(lastPointerPosition, eventCamera);
        bool insideGrid = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, lastPointerPosition, eventCamera) &&
            (scrollViewport == null || RectTransformUtility.RectangleContainsScreenPoint(scrollViewport, lastPointerPosition, eventCamera));
        bool onScreen = lastPointerPosition.x >= 0 && lastPointerPosition.x < Screen.width &&
            lastPointerPosition.y >= 0 && lastPointerPosition.y < Screen.height;
        // The storage grid is the inventory's drop boundary. Empty panel space
        // also discards, while equipment and pouch targets keep their meaning.
        dropToWorld = onScreen && !insideGrid && !dropToBag && !dropToShoes && !dropToPouch;
        worldDropReason = "지금은 아이템을 버릴 수 없어요";
        bool canDropToWorld = dropToWorld && worldDropper != null &&
            worldDropper.CanDrop(inventory, dragOrigin.Id, out worldDropReason);
        validDrop = dropToBag ? bagEquipment.CanEquip(dragOrigin.Item, dragOrigin.Id) :
            dropToShoes ? footwearEquipment.CanEquip(dragOrigin.Item) :
            dropToPouch ? (dragFromPouch || inventory.CanMoveToPouch(dragOrigin.Id)) :
            dropToWorld ? canDropToWorld :
            insideGrid && (dragFromPouch ? inventory.CanMoveFromPouch(dropPosition, dragRotated) :
                inventory.CanMove(dragOrigin.Id, dropPosition, dragRotated));

        Vector2 snapped = Vector2.Scale(dropPosition, Pitch);
        Vector2 delta = snapped - freePosition;
        bool gridDrop = insideGrid && !dropToPouch && !dropToBag && !dropToShoes;
        float influence = applyMagnet && validDrop && gridDrop
            ? Mathf.Clamp01(1f - delta.magnitude / (Mathf.Min(Pitch.x, Pitch.y) * magnetRadius)) : 0;
        influence = influence * influence * (3f - 2f * influence) * magnetStrength;
        PositionView(draggedView, freePosition + delta * influence, DragSize);
        draggedView.ShowFootprint(DragSize);
        draggedView.ShowOrientation(dragRotated);
        draggedView.ShowDragPreview(validDrop);
        ShowDropHint(gridDrop, snapped, DragSize, validDrop);
        if (pouchSlot != null) pouchSlot.PreviewDrop(dropToPouch, validDrop, dragFromPouch);
        if (bagEquipment != null) bagEquipment.PreviewDrop(dropToBag, dropToBag && validDrop);
        if (footwearEquipment != null) footwearEquipment.PreviewDrop(dropToShoes, dragOrigin.Item);
        if (interactionLabel != null) interactionLabel.text = dropToWorld ?
            (validDrop ? $"놓으면 {dragOrigin.Count}개 버리기 · Esc 닫기" : worldDropReason) :
            dropToBag ? bagEquipment.DropMessage(dragOrigin.Item, validDrop) :
            dropToShoes ? footwearEquipment.DropMessage(dragOrigin.Item) : dropToPouch ?
            (validDrop ? "볼주머니에 쏙!  크기에 상관없이 한 개" : "볼주머니가 가득 찼어요") :
            validDrop ? "여기에 놓기   ·   R 회전   ·   Esc 닫기" :
            "여기에는 놓을 수 없어요   ·   Esc 닫기";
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
            if (itemPopup == null) InventoryTheme.ApplyBorder(go.GetComponent<Image>());
            else go.GetComponent<Outline>().enabled = false;
        }
        if (dropHint == null) return;
        dropHint.gameObject.SetActive(visible);
        if (!visible) return;
        dropHint.anchorMin = dropHint.anchorMax = dropHint.pivot = new Vector2(0, 1);
        dropHint.anchoredPosition = new Vector2(position.x, -position.y);
        dropHint.sizeDelta = ViewSize(size);
        Color tint = valid ? new Color(.28f, .68f, .50f, .2f) : new Color(.95f, .53f, .46f, .2f);
        if (itemPopup != null) tint = valid ? new Color32(246,180,56,128) : Color.clear;
        dropHint.GetComponent<Image>().color = tint;
        if (itemPopup == null) InventoryTheme.ApplyBorder(dropHint.GetComponent<Image>());
    }

    private void ResetDragVisuals()
    {
        placingFromMenu = false;
        CloseEquipmentMenu();
        if (itemPopup != null) itemPopup.Close();
        foreach (var view in itemViews) view.SetFloating(false);
        if (pouchDragView != null)
        {
            pouchDragView.SetFloating(false);
            pouchDragView.gameObject.SetActive(false);
        }
        if (dropHint != null) dropHint.gameObject.SetActive(false);
        if (pouchSlot != null) pouchSlot.PreviewDrop(false, false, false);
        if (bagEquipment != null) bagEquipment.PreviewDrop(false, false);
        if (footwearEquipment != null) footwearEquipment.PreviewDrop(false, null);
        dragFromPouch = false;
        dropToBag = dropToShoes = false;
        dropToWorld = false;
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
        ShowItemDetails(null);
        this.inventory = inventory;
        if (pouchSlot != null) pouchSlot.BindDrag(this);
        if (interactionLabel != null) interactionLabel.text = "위 슬롯에 놓기 · 장비 착용\n칸 밖에 놓기 · 묶음 버리기";
        int width = inventory != null ? inventory.BagWidth : 0;
        int height = inventory != null ? inventory.BagHeight : 0;
        if (width != Columns || height != Rows || slots.Count != width * height ||
            CountActiveCells() != width * height)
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
            view.ShowStackCount(placement.Count);
            view.BindPlacement(this, placement.Id);
            view.transform.SetAsLastSibling();
        }
        ItemViewCount = viewIndex;
        for (int i = viewIndex; i < itemViews.Count; i++) itemViews[i].gameObject.SetActive(false);
        ShowQuickSlots();
        if (capacityLabel != null) capacityLabel.text = itemPopup != null ? $"{occupied}/{width * height}" : $"{occupied} / {width * height} 칸";
    }

    internal void ShowQuickSlots()
    {
        int selected = inventory != null ? inventory.SelectedQuickSlot : -1;
        for (int i = 0; i < quickSlotBadges.Length; i++)
        {
            bool visible = i < Columns && Rows > 0 && slots.Count > i;
            var badge = quickSlotBadges[i];
            if (badge == null && visible)
                quickSlotBadges[i] = badge = CreateQuickSlotBadge(i);
            if (badge == null) continue;
            badge.gameObject.SetActive(visible);
            if (!visible) continue;

            float size = Mathf.Clamp(cellSize.x * .31f, 15f, 28f);
            badge.rectTransform.anchoredPosition = new Vector2(i * Pitch.x + 3f, -3f);
            badge.rectTransform.sizeDelta = new Vector2(size, size);
            badge.color = selected == i ? new Color32(245, 185, 58, 255) : InventoryTheme.Panel;
            badge.GetComponentInChildren<Text>().fontSize = Mathf.RoundToInt(size * .8f);
            badge.transform.SetAsLastSibling();
        }
    }

    private Image CreateQuickSlotBadge(int index)
    {
        var badge = new GameObject($"Quick Slot {index + 1}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        badge.transform.SetParent(transform, false);
        badge.GetComponent<LayoutElement>().ignoreLayout = true;
        var background = badge.GetComponent<Image>();
        background.raycastTarget = false;
        var rect = background.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        InventoryTheme.ApplyBorder(background);

        var text = new GameObject("Number", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(rect, false);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        text.text = (index + 1).ToString();
        text.font = capacityLabel != null && capacityLabel.font != null ? capacityLabel.font :
            Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = InventoryTheme.Ink;
        text.raycastTarget = false;
        return background;
    }

    public void ShowItemDetails(ItemData item)
    {
        if (detailLabel == null || IsDragging) return;
        if (detailTitle == null)
        {
            detailLabel.text = item == null ? "아이템에 마우스를 올리면 이름과 설명을 확인할 수 있어요" :
                $"{BagSlotUI.ItemName(item)} · {item.iconSize.x}×{item.iconSize.y}\n{item.description}";
            return;
        }
        detailTitle.text = item != null ? BagSlotUI.ItemName(item) : "아이템 정보";
        if (detailMeta != null) detailMeta.text = item != null ?
            $"{item.iconSize.x} × {item.iconSize.y} 칸" : "마우스를 올려 확인";
        if (detailIcon != null)
        {
            detailIcon.sprite = item != null ? item.icon : null;
            detailIcon.enabled = detailIcon.sprite != null;
        }
        detailLabel.text = item != null ? item.description :
            "아이템에 마우스를 올리면\n이름과 설명을 크게 볼 수 있어요.";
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

    private int CountActiveCells()
    {
        int count = 0;
        foreach (Transform child in transform)
            if (child.gameObject.activeSelf && child.name.StartsWith("BagSlot_TEMP_") &&
                child.GetComponent<BagSlotUI>() != null) count++;
        return count;
    }

    private void Rebuild(int width, int height)
    {
        // A script reload can clear the view caches while their scene objects
        // survive. Retire owned children too, so refreshing cannot stack grids.
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            bool tile = child.GetComponent<BagSlotUI>() != null &&
                (child.name.StartsWith("BagSlot_TEMP_") || child.name == "InventoryItem_TEMP" ||
                 child.name == "PouchDragPreview_TEMP");
            if (!tile && child.name != "InventoryDropHint_TEMP") continue;
            // Destroy is deferred in Play mode; exclude retired views now.
            child.SetActive(false);
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
        slots.Clear();
        itemViews.Clear();
        pouchDragView = null;
        dropHint = null;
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
        // Convert once while retaining the authored upper-left corner. Future
        // size changes then extend right/down from the same point.
        if (rect.pivot != new Vector2(0f, 1f))
        {
            Vector2 size = rect.rect.size;
            Vector2 delta = new Vector2(-rect.pivot.x * size.x, (1f - rect.pivot.y) * size.y);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition += delta;
        }
        rect.sizeDelta = new Vector2(width * cellSize.x + Mathf.Max(0, width - 1) * spacing.x,
            height * cellSize.y + Mathf.Max(0, height - 1) * spacing.y);
        rect.localScale = Vector3.one;
        ConfigureScrolling(rect);
        if (slotPrefab == null)
            return;
        for (int i = 0; i < width * height; i++)
        {
            BagSlotUI slot = Instantiate(slotPrefab, transform, false);
            slot.name = $"BagSlot_TEMP_{i % width}_{i / width}";
            slots.Add(slot);
        }
    }

    private void ConfigureScrolling(RectTransform content)
    {
        const float thickness = 14f;
        // Reserve scrollbar width outside the cells, so a vertical overflow
        // cannot introduce horizontal scrolling for an otherwise fitting bag.
        Vector2 displaySize = Vector2.Min(content.sizeDelta, maxDisplaySize);
        if (content.sizeDelta.y > maxDisplaySize.y)
            displaySize.x = Mathf.Min(maxDisplaySize.x, content.sizeDelta.x + thickness);
        bool needsHorizontal = content.sizeDelta.x > displaySize.x;
        bool needsVertical = content.sizeDelta.y > displaySize.y;
        if (scrollFrame == null && !needsHorizontal && !needsVertical) return;

        if (scrollFrame == null)
        {
            var frameObject = new GameObject("BagScrollFrame", typeof(RectTransform), typeof(ScrollRect));
            scrollFrame = (RectTransform)frameObject.transform;
            scrollFrame.SetParent(content.parent, false);
            scrollFrame.SetSiblingIndex(content.GetSiblingIndex());
            scrollFrame.anchorMin = content.anchorMin;
            scrollFrame.anchorMax = content.anchorMax;
            scrollFrame.pivot = content.pivot;
            scrollFrame.anchoredPosition = content.anchoredPosition;

            var viewportObject = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            scrollViewport = (RectTransform)viewportObject.transform;
            scrollViewport.SetParent(scrollFrame, false);
            scrollViewport.anchorMin = Vector2.zero;
            scrollViewport.anchorMax = Vector2.one;
            viewportObject.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);

            content.SetParent(scrollViewport, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = Vector2.zero;
            scrollRect = frameObject.GetComponent<ScrollRect>();
            scrollRect.content = content;
            scrollRect.viewport = scrollViewport;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.inertia = false;
            scrollRect.scrollSensitivity = 32f;
            scrollRect.onValueChanged.AddListener(OnGridScrolled);
            horizontalScrollbar = CreateScrollbar("Horizontal scrollbar", false);
            verticalScrollbar = CreateScrollbar("Vertical scrollbar", true);
            scrollRect.horizontalScrollbar = horizontalScrollbar;
            scrollRect.verticalScrollbar = verticalScrollbar;
        }

        scrollFrame.sizeDelta = displaySize;
        // Either scrollbar reduces the other axis's available viewport area.
        needsHorizontal |= needsVertical && content.sizeDelta.x > displaySize.x - thickness;
        needsVertical |= needsHorizontal && content.sizeDelta.y > displaySize.y - thickness;
        scrollViewport.offsetMin = new Vector2(0f, needsHorizontal ? thickness : 0f);
        scrollViewport.offsetMax = new Vector2(needsVertical ? -thickness : 0f, 0f);
        horizontalScrollbar.gameObject.SetActive(needsHorizontal);
        verticalScrollbar.gameObject.SetActive(needsVertical);
        scrollRect.horizontal = needsHorizontal;
        scrollRect.vertical = needsVertical;
        ((RectTransform)horizontalScrollbar.transform).offsetMax = new Vector2(needsVertical ? -thickness : 0f, thickness);
        ((RectTransform)verticalScrollbar.transform).offsetMin = new Vector2(-thickness, needsHorizontal ? thickness : 0f);
        content.anchoredPosition = Vector2.zero;
        scrollRect.StopMovement();
    }

    private Scrollbar CreateScrollbar(string name, bool vertical)
    {
        var barObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        var barRect = (RectTransform)barObject.transform;
        barRect.SetParent(scrollFrame, false);
        barRect.anchorMin = vertical ? new Vector2(1f, 0f) : Vector2.zero;
        barRect.anchorMax = vertical ? Vector2.one : new Vector2(1f, 0f);
        barRect.offsetMin = vertical ? new Vector2(-14f, 0f) : Vector2.zero;
        barRect.offsetMax = vertical ? Vector2.zero : new Vector2(0f, 14f);
        barObject.GetComponent<Image>().color = new Color(0.78f, 0.72f, 0.59f, 0.65f);

        var track = new GameObject("Sliding area", typeof(RectTransform)).GetComponent<RectTransform>();
        track.SetParent(barRect, false);
        track.anchorMin = Vector2.zero;
        track.anchorMax = Vector2.one;
        track.offsetMin = Vector2.one * 2f;
        track.offsetMax = Vector2.one * -2f;
        var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        handle.SetParent(track, false);
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = Vector2.one;
        handle.offsetMin = handle.offsetMax = Vector2.zero;
        handle.GetComponent<Image>().color = new Color(0.35f, 0.49f, 0.39f);
        var scrollbar = barObject.GetComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handle.GetComponent<Image>();
        scrollbar.direction = vertical ? Scrollbar.Direction.BottomToTop : Scrollbar.Direction.LeftToRight;
        InventoryTheme.ApplyBorder(barObject.GetComponent<Image>());
        InventoryTheme.ApplyBorder(handle.GetComponent<Image>());
        return scrollbar;
    }

    private void OnGridScrolled(Vector2 position)
    {
        if (IsDragging) UpdateDragPreview();
    }
}
