using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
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

    public event Action<int> StorageItemClicked;
    public event Action<int> BagItemClicked;
    public event Action CloseClicked;

    public float CellSize => cellSize;

    private void Awake()
    {
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        if (closeButton != null)
        {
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
            HideStatus();
        }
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
        RebuildItems(storageGrid, items, storageItemObjects, index => StorageItemClicked?.Invoke(index));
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

        bagContent.sizeDelta = new Vector2(bagColumns * cellSize, bagRows * cellSize);
        EnsureCells(bagContent, new Vector2Int(bagColumns, bagRows), ref bagCellsBuilt);
        RebuildItems(bagContent, items, bagItemObjects, index => BagItemClicked?.Invoke(index));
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

        float bagTop = storageTop + storageRows * cellSize + gridGap;
        float available = referenceHeight - bagTop - bottomMargin;
        float minHeight = Mathf.Min(3, Mathf.Max(1, bagRows)) * cellSize;
        float viewportHeight = Mathf.Max(minHeight, available);
        bagArea.anchoredPosition = new Vector2(0f, -bagTop);
        bagArea.sizeDelta = new Vector2(bagColumns * cellSize, viewportHeight);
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
                Stretch(inner);
                inner.offsetMin = new Vector2(2f, 2f);
                inner.offsetMax = new Vector2(-2f, -2f);
            }
        }

        built = dims;
    }

    private void RebuildItems(RectTransform grid, IReadOnlyList<StorageViewItem> items, List<GameObject> objects, Action<int> onLeftClick)
    {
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
            image.color = LabelColor(data.label);
            if (data.icon != null)
            {
                // 아이콘은 바탕 위에 비율을 지켜 얹는다.
                RectTransform iconRect = Box("Icon", rect, Color.white);
                Stretch(iconRect);
                iconRect.offsetMin = new Vector2(4f, 4f);
                iconRect.offsetMax = new Vector2(-4f, -4f);
                Image icon = iconRect.GetComponent<Image>();
                icon.sprite = data.icon;
                icon.preserveAspect = true;
            }

            Text label = Label("Label", rect, data.label, 18, TextAnchor.LowerCenter, new Color(0.1f, 0.08f, 0.05f));
            Stretch((RectTransform)label.transform);
            ((RectTransform)label.transform).offsetMin = new Vector2(2f, 2f);
            ((RectTransform)label.transform).offsetMax = new Vector2(-2f, -2f);

            // 좌클릭만 이동. 우클릭·가운데 클릭은 무시한다.
            var click = rect.gameObject.AddComponent<StorageItemClick_TEMP>();
            click.Clicked += button =>
            {
                if (button == PointerEventData.InputButton.Left)
                {
                    onLeftClick(index);
                }
            };
            objects.Add(rect.gameObject);
        }
    }

    // 이름으로 정한 임시 색(실행마다 같은 색).
    private static Color LabelColor(string label)
    {
        int sum = 0;
        if (label != null)
        {
            foreach (char c in label)
            {
                sum = sum * 31 + c;
            }
        }

        float hue = Mathf.Abs(sum % 360) / 360f;
        return Color.HSVToRGB(hue, 0.4f, 0.85f);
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
