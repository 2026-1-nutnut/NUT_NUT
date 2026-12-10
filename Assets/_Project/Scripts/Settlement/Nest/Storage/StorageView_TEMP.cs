using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// TEMP: 창고 화면의 간이 uGUI 구현. 창고 로직(StorageController)은 IStorageView로만 부르므로
// 이 컴포넌트와 StorageCanvas_TEMP를 지우고 다른 IStorageView 구현으로 바꿔도 로직은 그대로 동작한다.
// 고정 요소는 BuildLayout()(에디터 셋업 메뉴가 호출)으로 씬에 만들고, 칸과 물건은 실행 중에 만든다.
// 칸 크기는 고정이다. 창고 9행(10열)과 가방 3행 이상이 1920×1080에 함께 들어가도록 정했다.
public class StorageView_TEMP : MonoBehaviour, IStorageView
{
    [Header("루트")]
    [SerializeField] private GameObject panelRoot;

    [Header("창고")]
    [SerializeField] private RectTransform storageGrid;
    [SerializeField] private Text storageTitle;

    [Header("가방")]
    [SerializeField] private RectTransform bagArea;
    [SerializeField] private RectTransform bagViewport;
    [SerializeField] private RectTransform bagContent;
    [SerializeField] private ScrollRect bagScroll;
    [SerializeField] private Text bagTitle;

    [Header("상단")]
    [SerializeField] private Text statusText;
    [SerializeField] private Button closeButton;

    [Header("배치")]
    [Tooltip("칸 한 변 길이(기준 해상도 1920×1080 기준 px).")]
    [SerializeField, Min(16f)] private float cellSize = 60f;
    [Tooltip("화면 위에서 창고 그리드 윗변까지.")]
    [SerializeField] private float storageTop = 110f;
    [Tooltip("창고 그리드 아랫변과 가방 그리드 윗변 사이(가방 제목 포함).")]
    [SerializeField] private float gridGap = 70f;
    [Tooltip("가방 영역 아래 여백.")]
    [SerializeField] private float bottomMargin = 30f;
    [SerializeField] private float referenceHeight = 1080f;

    [Header("스타일")]
    [SerializeField] private Font font;
    [SerializeField] private Color cellBorderColor = new Color(0.45f, 0.4f, 0.33f, 1f);
    [SerializeField] private Color cellColor = new Color(0.12f, 0.11f, 0.1f, 0.95f);
    [SerializeField] private Color textColor = new Color(0.96f, 0.93f, 0.86f);

    private readonly List<GameObject> storageItemObjects = new List<GameObject>();
    private readonly List<GameObject> bagItemObjects = new List<GameObject>();
    private Vector2Int storageCellsBuilt = new Vector2Int(-1, -1);
    private Vector2Int bagCellsBuilt = new Vector2Int(-1, -1);
    private int storageRows;
    private int storageColumns;
    private int bagRows;
    private int bagColumns;
    private Coroutine statusRoutine;
    private RectTransform storageCard;
    private RectTransform bagCard;

    public event Action<int> StorageItemClicked;
    public event Action<int> BagItemClicked;
    public event Action CloseClicked;
    public event Action<StorageArea, int, StorageArea, Vector2Int, bool> ItemDropped;

    [Header("드래그")]
    [Tooltip("드래그 중 고스트의 불투명도.")]
    [SerializeField, Range(0.1f, 1f)] private float ghostAlpha = 0.6f;
    [Tooltip("드래그 중 원래 자리 물건의 불투명도.")]
    [SerializeField, Range(0f, 1f)] private float sourceDimAlpha = 0.35f;

    // 진행 중인 드래그(없으면 dragging=false).
    private bool dragging;
    private int dragPointerId;
    private StorageArea dragFrom;
    private int dragIndex;
    private bool dragRotated;
    private Vector2Int dragFootprint;   // 지금 고스트가 차지하는 칸 수
    private RectTransform dragGhostIcon;
    private Vector2 dragGrabOffset;     // 패널 좌표: 포인터 - 물건 칸 영역의 왼쪽 위
    private RectTransform dragGhost;
    private CanvasGroup dragSourceGroup;

    public float CellSize => cellSize;

    private void Awake()
    {
        var style = GamePanelStyle.Current;
        font = style.Body;
        cellBorderColor = GamePanelStyle.Walnut;
        cellColor = new Color32(154, 113, 91, 255);
        if (panelRoot != null)
        {
            panelRoot.GetComponent<Image>().color = new Color(0, 0, 0, .4f);
            storageCard = InventoryCard("Storage card");
            bagCard = InventoryCard("Bag card");
        }
        foreach (var title in new[] { storageTitle, bagTitle })
        {
            if (title == null) continue;
            title.font = style.Heading;
            title.fontSize = 32;
            title.color = GamePanelStyle.Ink;
        }
        if (statusText != null)
        {
            statusText.font = font;
            statusText.color = GamePanelStyle.Cream;
        }

        if (closeButton != null)
        {
            var close = (RectTransform)closeButton.transform;
            close.sizeDelta = new Vector2(64f, 64f);
            close.anchoredPosition = new Vector2(-32f, -24f);
            closeButton.GetComponent<Image>().raycastTarget = true;
            style.SetCloseIcon(closeButton);
            closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
        }

        if (statusText != null)
        {
            statusText.gameObject.SetActive(false);
        }
    }

    public void SetOpen(bool open)
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(open);
        }

        if (!open)
        {
            CancelDrag();
            HideStatus();
        }
    }

    private void Update()
    {
        // 드래그 중 R: 물건을 90도 돌린다(총명 인벤토리와 같은 키). 창고 칸에 놓을 때만 적용된다.
        if (dragging && dragGhost != null && KeyboardBindings.Pressed(KeyboardAction.RotateItem))
        {
            ToggleDragRotation();
        }
    }

    // 물건의 중심을 고정한 채 돌린다(어디를 잡았든 물건 위치는 그대로, 가로·세로만 바뀐다).
    // 잡은 지점은 포인터와의 상대 위치를 유지해 오프셋만 보정한다(패널 좌표는 y가 위로 커서 오프셋의 y는 음수다).
    private void ToggleDragRotation()
    {
        float w = dragFootprint.x * cellSize;
        float h = dragFootprint.y * cellSize;
        dragGrabOffset = new Vector2(dragGrabOffset.x - (w - h) * 0.5f, dragGrabOffset.y + (h - w) * 0.5f);
        dragRotated = !dragRotated;
        dragFootprint = new Vector2Int(dragFootprint.y, dragFootprint.x);
        dragGhost.sizeDelta = new Vector2(dragFootprint.x * cellSize - 6f, dragFootprint.y * cellSize - 6f);
        if (dragGhostIcon != null)
        {
            FitIcon(dragGhostIcon, dragGhostIcon.GetComponent<Image>().sprite, dragFootprint, dragRotated);
        }

        Vector2 screen = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)panelRoot.transform, screen, null, out Vector2 pointer))
        {
            MoveGhost(pointer);
        }
    }

    // 아이콘을 칸 수(footprint, 이미 돌린 크기)에 맞춘다. rotated면 가로·세로를 맞바꾼 사각형을 90도 돌려 그린다.
    private void FitIcon(RectTransform iconRect, Sprite sprite, Vector2Int footprint, bool rotated)
    {
        Image icon = iconRect.GetComponent<Image>();
        icon.sprite = sprite;
        icon.preserveAspect = true;
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        float w = footprint.x * cellSize - 14f;
        float h = footprint.y * cellSize - 14f;
        iconRect.sizeDelta = rotated ? new Vector2(h, w) : new Vector2(w, h);
        iconRect.localRotation = rotated ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity;
    }

    private void OnDisable()
    {
        // 화면이 꺼지거나 파괴되면 진행 중인 드래그를 취소한다(고스트 제거).
        CancelDrag();
    }

    public void ShowStorage(int columns, int rows, IReadOnlyList<StorageViewItem> items)
    {
        storageColumns = Mathf.Max(1, columns);
        storageRows = Mathf.Max(1, rows);
        if (storageGrid == null)
        {
            return;
        }

        storageGrid.sizeDelta = new Vector2(storageColumns * cellSize, storageRows * cellSize);
        if (storageTitle != null)
        {
            storageTitle.text = $"창고  {storageColumns} × {storageRows}";
        }

        EnsureCells(storageGrid, new Vector2Int(storageColumns, storageRows), ref storageCellsBuilt);
        RebuildItems(storageGrid, items, storageItemObjects, StorageArea.Storage, index => StorageItemClicked?.Invoke(index));
        Relayout();
    }

    public void ShowBag(int columns, int rows, IReadOnlyList<StorageViewItem> items)
    {
        bagColumns = Mathf.Max(1, columns);
        bagRows = Mathf.Max(1, rows);
        if (bagContent == null)
        {
            return;
        }

        if (bagTitle != null) bagTitle.text = $"가방  {bagColumns} × {bagRows}";
        bagContent.sizeDelta = new Vector2(bagColumns * cellSize, bagRows * cellSize);
        EnsureCells(bagContent, new Vector2Int(bagColumns, bagRows), ref bagCellsBuilt);
        RebuildItems(bagContent, items, bagItemObjects, StorageArea.Bag, index => BagItemClicked?.Invoke(index));
        Relayout();
    }

    public void ShowStatus(string message, float seconds)
    {
        if (statusText == null)
        {
            return;
        }

        if (statusRoutine != null)
        {
            StopCoroutine(statusRoutine);
            statusRoutine = null;
        }

        bool visible = !string.IsNullOrEmpty(message);
        statusText.text = visible ? message : string.Empty;
        statusText.gameObject.SetActive(visible);
        if (visible && isActiveAndEnabled)
        {
            statusRoutine = StartCoroutine(HideStatusAfter(seconds));
        }
    }

    private IEnumerator HideStatusAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        statusRoutine = null;
        if (statusText != null)
        {
            statusText.gameObject.SetActive(false);
        }
    }

    private void HideStatus()
    {
        ShowStatus(string.Empty, 0f);
    }

    // 창고가 자라면 가방 영역이 그 아래로 따라 내려간다. 가방 영역은 화면 아래까지 쓰고, 넘치면 가방만 스크롤한다.
    private void Relayout()
    {
        if (bagArea == null || bagViewport == null)
        {
            return;
        }

        float storageWidth = storageColumns * cellSize;
        float bagWidth = bagColumns * cellSize;
        float storageHeight = storageRows * cellSize;
        var panel = (RectTransform)panelRoot.transform;
        bool adjacent = panel.rect.width >= storageWidth + bagWidth + 144f;
        float top = adjacent ? Mathf.Max(storageTop, (panel.rect.height - storageHeight) * .5f) : storageTop;
        float bagTop = adjacent ? top : top + storageHeight + gridGap + 16f;
        float viewportHeight = Mathf.Clamp(panel.rect.height - bagTop - bottomMargin,
            cellSize, Mathf.Max(1, bagRows) * cellSize);
        const float gap = 72f;
        storageGrid.anchoredPosition = new Vector2(adjacent ? -(bagWidth + gap) * .5f : 0f, -top);
        bagArea.anchoredPosition = new Vector2(adjacent ? (storageWidth + gap) * .5f : 0f, -bagTop);
        bagArea.sizeDelta = new Vector2(bagWidth, viewportHeight);
        LayoutCard(storageCard, storageGrid);
        LayoutCard(bagCard, bagArea);
        if (bagScroll != null)
        {
            // 가방이 영역보다 작으면 스크롤하지 않는다.
            bagScroll.vertical = bagRows * cellSize > viewportHeight + 0.5f;
            if (!bagScroll.vertical)
            {
                bagContent.anchoredPosition = Vector2.zero;
            }
        }
    }

    // ───────── 칸과 물건 ─────────

    private RectTransform InventoryCard(string name)
    {
        var rect = Box(name, panelRoot.transform, GamePanelStyle.Cream);
        var image = rect.GetComponent<Image>();
        image.sprite = GamePanelStyle.Current.InventoryCard;
        image.type = Image.Type.Sliced;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
        rect.SetAsFirstSibling();
        return rect;
    }

    private static void LayoutCard(RectTransform card, RectTransform contents)
    {
        if (card == null) return;
        card.anchoredPosition = contents.anchoredPosition + Vector2.up * 56f;
        card.sizeDelta = contents.sizeDelta + new Vector2(32f, 72f);
    }

    private void EnsureCells(RectTransform grid, Vector2Int dims, ref Vector2Int built)
    {
        if (built == dims)
        {
            return;
        }

        Transform cells = grid.Find("Cells");
        if (cells == null)
        {
            cells = NewRect("Cells", grid, Vector2.zero, Vector2.zero);
            Stretch((RectTransform)cells);
            cells.SetAsFirstSibling();
        }

        for (int i = cells.childCount - 1; i >= 0; i--)
        {
            Destroy(cells.GetChild(i).gameObject);
        }

        for (int y = 0; y < dims.y; y++)
        {
            for (int x = 0; x < dims.x; x++)
            {
                RectTransform border = Box($"Cell_{x}_{y}", cells, cellBorderColor);
                PlaceTopLeft(border, new Vector2(x * cellSize, -y * cellSize), new Vector2(cellSize, cellSize));
                RectTransform inner = Box("Inner", border, cellColor);
                var fill = inner.GetComponent<Image>();
                fill.sprite = GamePanelStyle.Current.InventoryCell;
                fill.type = Image.Type.Sliced;
                Stretch(inner);
                inner.offsetMin = new Vector2(2f, 2f);
                inner.offsetMax = new Vector2(-2f, -2f);
            }
        }

        built = dims;
    }

    private void RebuildItems(RectTransform grid, IReadOnlyList<StorageViewItem> items, List<GameObject> objects, StorageArea area, Action<int> onLeftClick)
    {
        // 드래그 중에 목록이 다시 그려지면 끌던 물건 오브젝트가 사라지고 순서가 바뀔 수 있으므로 드래그를 취소한다.
        if (dragging)
        {
            CancelDrag();
        }

        foreach (GameObject go in objects)
        {
            if (go != null)
            {
                Destroy(go);
            }
        }

        objects.Clear();
        Transform layer = grid.Find("Items");
        if (layer == null)
        {
            layer = NewRect("Items", grid, Vector2.zero, Vector2.zero);
            Stretch((RectTransform)layer);
        }

        layer.SetAsLastSibling();
        for (int i = 0; i < items.Count; i++)
        {
            StorageViewItem data = items[i];
            int index = i;
            RectTransform rect = Box($"Item_{i}", layer, Color.white);
            PlaceTopLeft(rect, new Vector2(data.origin.x * cellSize + 3f, -data.origin.y * cellSize - 3f),
                new Vector2(data.size.x * cellSize - 6f, data.size.y * cellSize - 6f));
            // 바탕: 물건이 차지하는 칸 전체를 이름으로 정한 색으로 칠한다(여러 칸 물건의 크기가 보이게).
            Image image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            GamePanelStyle.Current.Paint(image, GamePanelStyle.Tan);
            if (data.icon != null)
            {
                // 아이콘은 바탕 위에 비율을 지켜 얹는다.
                FitIcon(Box("Icon", rect, Color.white), data.icon, data.size, data.rotated);
            }

            // 아이콘이 있으면 이름은 그리지 않는다(아이콘이 없는 물건만 이름으로 구분한다).
            // 이름을 그릴 때 숫자가 보이면 이름은 위쪽으로 올려 아래쪽 숫자와 겹치지 않게 한다.
            if (data.icon == null)
            {
                Text label = Label("Label", rect, data.label, 18, data.count > 1 ? TextAnchor.UpperCenter : TextAnchor.LowerCenter, new Color(0.1f, 0.08f, 0.05f));
                Stretch((RectTransform)label.transform);
                ((RectTransform)label.transform).offsetMin = new Vector2(2f, 2f);
                ((RectTransform)label.transform).offsetMax = new Vector2(-2f, -2f);
            }

            AddCountLabel(rect, data.count);

            // 좌클릭만 이동. 우클릭·가운데 클릭은 무시한다.
            var click = rect.gameObject.AddComponent<StorageItemClick_TEMP>();
            click.Clicked += button =>
            {
                if (button == PointerEventData.InputButton.Left)
                {
                    onLeftClick(index);
                }
            };

            // 드래그(좌클릭만). 임계값을 넘으면 EventSystem이 클릭 대신 드래그를 보낸다.
            Vector2Int footprint = data.size;
            click.DragBegan += e => BeginItemDrag(e, area, index, rect, footprint, data);
            click.Dragged += UpdateItemDrag;
            click.DragEnded += EndItemDrag;
            objects.Add(rect.gameObject);
        }
    }

    // ───────── 드래그 ─────────

    private void BeginItemDrag(PointerEventData e, StorageArea area, int index, RectTransform source, Vector2Int footprint, StorageViewItem data)
    {
        // 좌클릭만 드래그. 이미 드래그 중이면(다른 포인터) 무시한다.
        if (e.button != PointerEventData.InputButton.Left || dragging || panelRoot == null || source == null)
        {
            return;
        }

        var panel = (RectTransform)panelRoot.transform;
        // 물건이 차지한 칸 영역(사각형은 3px 안쪽으로 그렸다)의 왼쪽 위.
        Vector2 footprintTopLeft = ToLocal(panel, source.TransformPoint(new Vector3(source.rect.xMin - 3f, source.rect.yMax + 3f, 0f)));
        // 잡은 위치는 처음 누른 곳(pressPosition)으로 정한다. 드래그는 임계값을 넘은 뒤 시작되므로
        // 그 시점의 포인터를 쓰면 이동한 만큼 오프셋이 어긋난다.
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, e.pressPosition, null, out Vector2 pressed)
            || !RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, e.position, null, out Vector2 pointer))
        {
            return;
        }

        dragging = true;
        dragPointerId = e.pointerId;
        dragFrom = area;
        dragIndex = index;
        dragRotated = data.rotated;
        dragFootprint = footprint;
        dragGrabOffset = pressed - footprintTopLeft;

        // 원래 자리는 흐리게.
        dragSourceGroup = source.GetComponent<CanvasGroup>();
        if (dragSourceGroup == null)
        {
            dragSourceGroup = source.gameObject.AddComponent<CanvasGroup>();
        }

        dragSourceGroup.alpha = sourceDimAlpha;

        // 고스트: 물건 모양, 반투명, 클릭을 받지 않는다. 패널 맨 위에 그린다.
        dragGhost = Box("DragGhost_TEMP", panel, GamePanelStyle.Tan);
        dragGhost.anchorMin = dragGhost.anchorMax = new Vector2(0.5f, 0.5f);
        dragGhost.pivot = new Vector2(0f, 1f);
        dragGhost.sizeDelta = new Vector2(footprint.x * cellSize - 6f, footprint.y * cellSize - 6f);
        dragGhostIcon = null;
        if (data.icon != null)
        {
            dragGhostIcon = Box("Icon", dragGhost, Color.white);
            FitIcon(dragGhostIcon, data.icon, footprint, data.rotated);
        }
        else
        {
            Text label = Label("Label", dragGhost, data.label, 18, data.count > 1 ? TextAnchor.UpperCenter : TextAnchor.LowerCenter, new Color(0.1f, 0.08f, 0.05f));
            Stretch((RectTransform)label.transform);
        }

        AddCountLabel(dragGhost, data.count);
        CanvasGroup ghostGroup = dragGhost.gameObject.AddComponent<CanvasGroup>();
        ghostGroup.alpha = ghostAlpha;
        ghostGroup.blocksRaycasts = false;
        ghostGroup.interactable = false;
        dragGhost.SetAsLastSibling();
        MoveGhost(pointer);
    }

    private void UpdateItemDrag(PointerEventData e)
    {
        if (!dragging || e.pointerId != dragPointerId || panelRoot == null)
        {
            return;
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)panelRoot.transform, e.position, null, out Vector2 pointer))
        {
            MoveGhost(pointer);
        }
    }

    private void EndItemDrag(PointerEventData e)
    {
        if (!dragging || e.pointerId != dragPointerId || panelRoot == null)
        {
            return;
        }

        var panel = (RectTransform)panelRoot.transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, e.position, null, out Vector2 pointer);
        Vector2 ghostTopLeft = pointer - dragGrabOffset;

        // 놓은 영역은 포인터 위치로 정한다.
        StorageArea to = StorageArea.None;
        Vector2Int origin = default;
        if (storageGrid != null && RectTransformUtility.RectangleContainsScreenPoint(storageGrid, e.position, null))
        {
            to = StorageArea.Storage;
            // 고스트 왼쪽 위 모서리에 가장 가까운 창고 칸(일부가 밖으로 나가면 범위 밖 칸이 된다).
            Vector2 local = ToLocal(storageGrid, panel.TransformPoint(ghostTopLeft));
            Rect r = storageGrid.rect;
            origin = new Vector2Int(Mathf.RoundToInt((local.x - r.xMin) / cellSize), Mathf.RoundToInt((r.yMax - local.y) / cellSize));
        }
        else if (bagArea != null && RectTransformUtility.RectangleContainsScreenPoint(bagArea, e.position, null))
        {
            to = StorageArea.Bag;
        }

        StorageArea from = dragFrom;
        int index = dragIndex;
        bool rotatedNow = dragRotated;
        // 표시를 먼저 원래대로 돌린 뒤 결과를 알린다(결과 처리로 목록이 다시 그려져도 안전하다).
        CancelDrag();
        ItemDropped?.Invoke(from, index, to, origin, rotatedNow);
    }

    public void CancelDrag()
    {
        if (dragGhost != null)
        {
            Destroy(dragGhost.gameObject);
        }

        if (dragSourceGroup != null)
        {
            dragSourceGroup.alpha = 1f;
        }

        dragGhost = null;
        dragGhostIcon = null;
        dragSourceGroup = null;
        dragging = false;
    }

    private void MoveGhost(Vector2 pointer)
    {
        if (dragGhost != null)
        {
            // 패널은 화면 전체(가운데 기준)이므로 패널 로컬 좌표 = 고스트 anchoredPosition(앵커 가운데).
            dragGhost.anchoredPosition = pointer - dragGrabOffset + new Vector2(3f, -3f);
        }
    }

    // 수량 숫자: 오른쪽 아래, 배경·외곽선 없는 작은 볼드 글자, 2개 이상일 때만. 클릭을 가로채지 않는다.
    private void AddCountLabel(RectTransform parent, int count)
    {
        if (count <= 1)
        {
            return;
        }

        Text text = Label("Count", parent, count.ToString(), 20, TextAnchor.LowerRight, new Color(0.1f, 0.08f, 0.05f));
        text.fontStyle = FontStyle.Bold;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        Stretch((RectTransform)text.transform);
        ((RectTransform)text.transform).offsetMin = new Vector2(2f, 1f);
        ((RectTransform)text.transform).offsetMax = new Vector2(-4f, -1f);
    }

    private static Vector2 ToLocal(RectTransform target, Vector3 world)
    {
        Vector3 local = target.InverseTransformPoint(world);
        return new Vector2(local.x, local.y);
    }

    // ───────── 고정 요소 만들기 (에디터 셋업 메뉴가 호출) ─────────

    // 이미 만들어져 있으면 아무것도 하지 않는다. 캔버스(이 오브젝트)는 셋업 메뉴가 만든다.
    public void BuildLayout(Font layoutFont)
    {
        if (panelRoot != null)
        {
            // 이미 만들어진 화면 보정: [닫기]가 클릭을 받게 한다.
            if (closeButton != null && closeButton.targetGraphic != null)
            {
                closeButton.targetGraphic.raycastTarget = true;
            }

            return;
        }

        font = layoutFont;
        var canvasRect = (RectTransform)transform;

        // 캔버스 배율(1920×1080 기준)과 클릭 판정.
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler == null)
        {
            scaler = gameObject.AddComponent<CanvasScaler>();
        }

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, referenceHeight);
        scaler.matchWidthOrHeight = 0.5f;
        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        // 화면 전체 반투명 배경(상점과 같은 스타일).
        RectTransform panel = Box("StoragePanel_TEMP", canvasRect, new Color(0.08f, 0.07f, 0.06f, 0.88f));
        Stretch(panel);
        panel.GetComponent<Image>().raycastTarget = true;
        panelRoot = panel.gameObject;

        // 위쪽 가운데 상태 줄, 오른쪽 위 [닫기].
        statusText = Label("Status", panel, string.Empty, 32, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.55f));
        AnchorTop((RectTransform)statusText.transform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 50f));

        RectTransform close = Box("CloseButton", panel, new Color(0.35f, 0.3f, 0.25f));
        AnchorTop(close, new Vector2(1f, 1f), new Vector2(-90f, -50f), new Vector2(120f, 60f));
        closeButton = close.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = close.GetComponent<Image>();
        closeButton.targetGraphic.raycastTarget = true; // Box()는 레이캐스트를 끄므로 버튼은 다시 켠다.
        Text closeLabel = Label("Text", close, "닫기", 30, TextAnchor.MiddleCenter, Color.white);
        Stretch((RectTransform)closeLabel.transform);

        // 창고 그리드(위쪽 가운데, 스크롤 없음). 칸 크기 고정.
        storageGrid = NewRect("StorageGrid", panel, Vector2.zero, Vector2.zero);
        storageGrid.anchorMin = storageGrid.anchorMax = new Vector2(0.5f, 1f);
        storageGrid.pivot = new Vector2(0.5f, 1f);
        storageGrid.anchoredPosition = new Vector2(0f, -storageTop);
        storageGrid.sizeDelta = Vector2.zero; // 실제 크기는 ShowStorage가 정한다.
        storageTitle = Label("Title", storageGrid, "창고", 30, TextAnchor.LowerLeft, Color.white);
        AnchorTop((RectTransform)storageTitle.transform, new Vector2(0f, 1f), new Vector2(0f, 4f), new Vector2(400f, 40f));
        ((RectTransform)storageTitle.transform).pivot = new Vector2(0f, 0f);

        // 가방 영역(창고 아래, 넘치면 이 영역만 세로 스크롤).
        bagArea = NewRect("BagArea", panel, Vector2.zero, Vector2.zero);
        bagArea.anchorMin = bagArea.anchorMax = new Vector2(0.5f, 1f);
        bagArea.pivot = new Vector2(0.5f, 1f);
        bagTitle = Label("Title", bagArea, "가방", 30, TextAnchor.LowerLeft, Color.white);
        AnchorTop((RectTransform)bagTitle.transform, new Vector2(0f, 1f), new Vector2(0f, 4f), new Vector2(400f, 40f));
        ((RectTransform)bagTitle.transform).pivot = new Vector2(0f, 0f);

        bagViewport = NewRect("Viewport", bagArea, Vector2.zero, Vector2.zero);
        Stretch(bagViewport);
        bagViewport.gameObject.AddComponent<RectMask2D>();
        // 휠 스크롤을 받도록 완전히 투명한 이미지(레이캐스트는 받는다).
        Image viewportImage = bagViewport.gameObject.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0f);

        bagContent = NewRect("Content", bagViewport, Vector2.zero, Vector2.zero);
        bagContent.anchorMin = bagContent.anchorMax = new Vector2(0f, 1f);
        bagContent.pivot = new Vector2(0f, 1f);
        bagContent.anchoredPosition = Vector2.zero;

        bagScroll = bagArea.gameObject.AddComponent<ScrollRect>();
        bagScroll.viewport = bagViewport;
        bagScroll.content = bagContent;
        bagScroll.horizontal = false;
        bagScroll.vertical = false;
        bagScroll.movementType = ScrollRect.MovementType.Clamped;
        bagScroll.scrollSensitivity = 30f;

        panel.gameObject.SetActive(false);
        statusText.gameObject.SetActive(false);
    }

    // ───────── 헬퍼 ─────────

    private RectTransform NewRect(string objectName, Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.layer = gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private RectTransform Box(string objectName, Transform parent, Color color)
    {
        RectTransform rect = NewRect(objectName, parent, Vector2.zero, Vector2.zero);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private Text Label(string objectName, Transform parent, string text, int fontSize, TextAnchor anchor, Color color)
    {
        RectTransform rect = NewRect(objectName, parent, Vector2.zero, Vector2.zero);
        Text label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.alignment = anchor;
        label.color = color;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }

    private static void PlaceTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void AnchorTop(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(anchor.x, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
