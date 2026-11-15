using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// TEMP: 상점 화면의 간이 uGUI 구현. 상점 로직(ShopController)은 IShopView로만 부르므로
// 이 컴포넌트와 ShopCanvas_TEMP를 지우고 다른 IShopView 구현으로 바꿔도 로직은 그대로 동작한다.
// 고정 요소는 씬 오브젝트(에디터 셋업 메뉴로 생성)이고, 목록 행만 실행 중에 만든다.
public class ShopView_TEMP : MonoBehaviour, IShopView
{
    private const float RowHeight = 76f;

    [Header("루트")]
    [SerializeField] private GameObject panelRoot;

    [Header("두더지")]
    [SerializeField] private GameObject dialogueBubble;
    [SerializeField] private Text dialogueText;

    [Header("상단 정보")]
    [SerializeField] private Text acornText;
    [SerializeField] private Text dayText;
    [SerializeField] private Text trendText;
    [SerializeField] private Button dayMinusButton;
    [SerializeField] private Button dayPlusButton;
    [SerializeField] private Button closeButton;

    [Header("카테고리")]
    [SerializeField] private Button sellCategoryButton;
    [SerializeField] private Button buyCategoryButton;
    [SerializeField] private GameObject buyTabRoot;
    [SerializeField] private Button gearTabButton;
    [SerializeField] private Button materialTabButton;

    [Header("목록")]
    [SerializeField] private RectTransform listContent;
    [SerializeField] private ScrollRect listScroll;
    [SerializeField] private GameObject sellFooter;
    [SerializeField] private Text selectionText;
    [SerializeField] private Button sellButton;

    [Header("시스템 메시지")]
    [SerializeField] private GameObject toastRoot;
    [SerializeField] private Text toastText;

    [Header("스타일")]
    [SerializeField] private Font font;
    [SerializeField] private Color tabActiveColor = new Color(0.85f, 0.5f, 0.15f);
    [SerializeField] private Color tabIdleColor = new Color(0.35f, 0.3f, 0.25f);
    [SerializeField] private Color rowColor = new Color(0.22f, 0.2f, 0.18f, 0.95f);
    [SerializeField] private Color rowSelectedColor = new Color(0.55f, 0.42f, 0.18f, 0.95f);
    [SerializeField] private Color rowDimmedColor = new Color(0.25f, 0.25f, 0.25f, 0.6f);
    [SerializeField] private Color textColor = new Color(0.96f, 0.93f, 0.86f);
    [SerializeField] private Color dimmedTextColor = new Color(0.55f, 0.55f, 0.55f);
    [SerializeField] private Color upColor = new Color(0.95f, 0.4f, 0.35f);
    [SerializeField] private Color downColor = new Color(0.45f, 0.65f, 1f);
    [SerializeField] private Color soldOutColor = new Color(0.9f, 0.45f, 0.3f);

    [Header("구입 행 hover 확대")]
    [Tooltip("구입 행에 마우스를 올렸을 때 행 내용(이미지, 이름, 가격)의 확대 배율.")]
    [SerializeField, Min(1f)] private float hoverScale = 1.15f;
    [Tooltip("확대·복귀에 걸리는 시간(초, unscaled).")]
    [SerializeField, Min(0f)] private float hoverScaleDuration = 0.1f;

    private readonly List<RowWidgets> rows = new List<RowWidgets>();
    private Coroutine toastRoutine;
    private int selectedIndex = -1;

    public event Action<ShopCategory> CategorySelected;
    public event Action<ShopTab> BuyTabSelected;
    public event Action<int> RowClicked;
    public event Action SellClicked;
    public event Action<int> BuyClicked;
    public event Action<int> DayDeltaClicked;
    public event Action CloseClicked;

    private sealed class RowWidgets
    {
        public GameObject root;
        public RectTransform visual;   // 확대 대상(보이는 부분). 클릭 영역(root)은 원래 크기 그대로.
        public Image background;
        public Button rowButton;
        public Image icon;
        public Text label;
        public Text price;
        public Text change;
        public Text stock;
        public bool isBuyRow;
        public bool dimmed;
        public bool hovered;
    }

    private void Awake()
    {
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        Bind(sellCategoryButton, () => CategorySelected?.Invoke(ShopCategory.Sell));
        Bind(buyCategoryButton, () => CategorySelected?.Invoke(ShopCategory.Buy));
        Bind(gearTabButton, () => BuyTabSelected?.Invoke(ShopTab.Gear));
        Bind(materialTabButton, () => BuyTabSelected?.Invoke(ShopTab.Material));
        Bind(dayMinusButton, () => DayDeltaClicked?.Invoke(-1));
        Bind(dayPlusButton, () => DayDeltaClicked?.Invoke(1));
        Bind(closeButton, () => CloseClicked?.Invoke());
        Bind(sellButton, () => SellClicked?.Invoke());

        if (toastRoot != null)
        {
            toastRoot.SetActive(false);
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
            HideToast();
        }
    }

    public void ShowCategory(ShopCategory category, ShopTab buyTab)
    {
        bool buying = category == ShopCategory.Buy;
        Tint(sellCategoryButton, !buying);
        Tint(buyCategoryButton, buying);
        if (buyTabRoot != null)
        {
            buyTabRoot.SetActive(buying);
        }

        Tint(gearTabButton, buying && buyTab == ShopTab.Gear);
        Tint(materialTabButton, buying && buyTab == ShopTab.Material);
        if (sellFooter != null)
        {
            sellFooter.SetActive(!buying);
        }
    }

    public void ShowRows(IReadOnlyList<ShopRowData> data)
    {
        if (listContent == null)
        {
            return;
        }

        while (rows.Count < data.Count)
        {
            rows.Add(CreateRow(rows.Count));
        }

        for (int i = 0; i < rows.Count; i++)
        {
            bool used = i < data.Count;
            rows[i].root.SetActive(used);
            if (used)
            {
                ApplyRow(rows[i], data[i]);
            }
        }

        listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, data.Count * RowHeight);
        selectedIndex = Mathf.Min(selectedIndex, data.Count - 1);
        RefreshRowColors();
        // 목록이 다시 그려진 뒤(구매 직후 등) 마우스가 아직 행 위에 있으면 확대를 유지한다.
        RefreshHoverFromPointer();
    }

    private void Update()
    {
        // 구입 행만 hover 시 확대. 짧게 부드럽게(unscaled) 목표 배율로 움직인다.
        float range = Mathf.Max(0.0001f, hoverScale - 1f);
        float step = hoverScaleDuration <= 0f ? float.MaxValue : range / hoverScaleDuration * Time.unscaledDeltaTime;
        for (int i = 0; i < rows.Count; i++)
        {
            RowWidgets row = rows[i];
            if (row.visual == null)
            {
                continue;
            }

            float target = row.hovered && row.isBuyRow && row.root.activeInHierarchy ? hoverScale : 1f;
            float current = row.visual.localScale.x;
            if (Mathf.Approximately(current, target))
            {
                continue;
            }

            float next = Mathf.MoveTowards(current, target, step);
            row.visual.localScale = new Vector3(next, next, 1f);
        }
    }

    public void ShowSelection(int index, string summary, bool canSell)
    {
        selectedIndex = index;
        if (selectionText != null)
        {
            selectionText.text = summary ?? string.Empty;
        }

        if (sellButton != null)
        {
            sellButton.interactable = canSell;
        }

        RefreshRowColors();
    }

    public void ShowAcorns(int acorns)
    {
        if (acornText != null)
        {
            acornText.text = $"도토리 {acorns}";
        }
    }

    public void ShowDay(int day, PriceTrend? trend)
    {
        if (dayText != null)
        {
            dayText.text = $"Day {day}";
        }

        if (trendText == null)
        {
            return;
        }

        if (!trend.HasValue)
        {
            trendText.text = "오늘 시세 -";
            trendText.color = textColor;
            return;
        }

        switch (trend.Value)
        {
            case PriceTrend.Rising:
                trendText.text = "오늘 시세 ▲ 오름";
                trendText.color = upColor;
                break;
            case PriceTrend.Falling:
                trendText.text = "오늘 시세 ▼ 내림";
                trendText.color = downColor;
                break;
            default:
                trendText.text = "오늘 시세 － 유지";
                trendText.color = textColor;
                break;
        }
    }

    public void ShowDialogue(string line)
    {
        bool visible = !string.IsNullOrEmpty(line);
        if (dialogueText != null)
        {
            dialogueText.text = visible ? line : string.Empty;
        }

        if (dialogueBubble != null)
        {
            dialogueBubble.SetActive(visible);
        }
    }

    public void ShowToast(string message, float seconds)
    {
        if (toastRoot == null)
        {
            return;
        }

        if (toastText != null)
        {
            toastText.text = message;
        }

        if (toastRoutine != null)
        {
            StopCoroutine(toastRoutine);
        }

        toastRoot.SetActive(true);
        toastRoutine = StartCoroutine(HideToastAfter(seconds));
    }

    private IEnumerator HideToastAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        toastRoutine = null;
        if (toastRoot != null)
        {
            toastRoot.SetActive(false);
        }
    }

    private void HideToast()
    {
        if (toastRoutine != null)
        {
            StopCoroutine(toastRoutine);
            toastRoutine = null;
        }

        if (toastRoot != null)
        {
            toastRoot.SetActive(false);
        }
    }

    private void ApplyRow(RowWidgets row, ShopRowData data)
    {
        row.isBuyRow = data.isBuyRow;
        row.dimmed = data.dimmed;
        Color main = data.dimmed ? dimmedTextColor : textColor;

        row.label.text = data.label;
        row.label.color = main;
        row.price.text = data.priceText;
        row.price.color = main;
        row.change.text = data.changeText;
        row.change.color = data.change == ShopPriceChange.Up ? upColor
            : data.change == ShopPriceChange.Down ? downColor : main;
        row.stock.text = data.stockText;
        row.stock.color = data.soldOut ? soldOutColor : data.dimmed ? dimmedTextColor : main;

        if (data.icon != null)
        {
            row.icon.sprite = data.icon;
            row.icon.color = data.dimmed ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
        }
        else
        {
            // 아이콘이 없으면 이름으로 정한 임시 색 사각형.
            row.icon.sprite = null;
            Color fallback = Color.HSVToRGB(Mathf.Abs((data.label ?? string.Empty).GetHashCode() % 360) / 360f, 0.45f, 0.85f);
            row.icon.color = data.dimmed ? new Color(0.45f, 0.45f, 0.45f) : fallback;
        }

        if (!data.isBuyRow)
        {
            // 판매 행은 확대하지 않는다.
            row.visual.localScale = Vector3.one;
        }
    }

    // EventSystem 레이캐스트로 지금 마우스 아래에 있는 행을 다시 판단한다(다른 캔버스가 위에 있으면 제외된다).
    private void RefreshHoverFromPointer()
    {
        EventSystem eventSystem = EventSystem.current;
        Mouse mouse = Mouse.current;
        if (eventSystem == null || mouse == null)
        {
            return;
        }

        var pointer = new PointerEventData(eventSystem) { position = mouse.position.ReadValue() };
        var hits = new List<RaycastResult>();
        eventSystem.RaycastAll(pointer, hits);
        GameObject top = hits.Count > 0 ? hits[0].gameObject : null;
        for (int i = 0; i < rows.Count; i++)
        {
            RowWidgets row = rows[i];
            row.hovered = top != null && row.root.activeInHierarchy && top.transform.IsChildOf(row.root.transform);
            if (row.hovered && row.isBuyRow)
            {
                row.root.transform.SetAsLastSibling();
            }
        }
    }

    private void RefreshRowColors()
    {
        for (int i = 0; i < rows.Count; i++)
        {
            RowWidgets row = rows[i];
            row.background.color = row.dimmed ? rowDimmedColor
                : (!row.isBuyRow && i == selectedIndex) ? rowSelectedColor : rowColor;
        }
    }

    private RowWidgets CreateRow(int index)
    {
        var row = new RowWidgets();
        // root: 클릭·hover를 받는 영역(투명 이미지). 확대하지 않으므로 이웃 행과 hover 경계가 겹치지 않는다.
        row.root = new GameObject($"Row_{index}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopRowHover_TEMP));
        var rect = (RectTransform)row.root.transform;
        rect.SetParent(listContent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(8f, -(index + 1) * RowHeight + 4f);
        rect.offsetMax = new Vector2(-8f, -index * RowHeight - 4f);
        Image hitArea = row.root.GetComponent<Image>();
        hitArea.color = new Color(0f, 0f, 0f, 0f);
        hitArea.raycastTarget = true;

        // 판매 행: 행 선택(Button은 좌클릭에만 반응한다).
        row.rowButton = row.root.GetComponent<Button>();
        row.rowButton.transition = Selectable.Transition.None;
        row.rowButton.onClick.AddListener(() =>
        {
            if (!row.isBuyRow)
            {
                RowClicked?.Invoke(index);
            }
        });

        // visual: 보이는 부분(배경, 이미지, 문구). 가운데 기준으로 확대하며 레이캐스트를 받지 않는다.
        var visualObject = new GameObject("Visual", typeof(RectTransform), typeof(Image));
        row.visual = (RectTransform)visualObject.transform;
        row.visual.SetParent(rect, false);
        row.visual.anchorMin = Vector2.zero;
        row.visual.anchorMax = Vector2.one;
        row.visual.pivot = new Vector2(0.5f, 0.5f);
        row.visual.offsetMin = Vector2.zero;
        row.visual.offsetMax = Vector2.zero;
        row.background = visualObject.GetComponent<Image>();
        row.background.raycastTarget = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        var iconRect = (RectTransform)iconObject.transform;
        iconRect.SetParent(row.visual, false);
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(12f, 0f);
        iconRect.sizeDelta = new Vector2(56f, 56f);
        row.icon = iconObject.GetComponent<Image>();
        row.icon.raycastTarget = false;

        row.label = CreateText(row.visual, "Label", 84f, 440f, TextAnchor.MiddleLeft);
        row.price = CreateText(row.visual, "Price", 530f, 190f, TextAnchor.MiddleLeft);
        row.change = CreateText(row.visual, "Change", 725f, 110f, TextAnchor.MiddleLeft);
        row.stock = CreateText(row.visual, "Stock", 840f, 180f, TextAnchor.MiddleLeft);

        var hover = row.root.GetComponent<ShopRowHover_TEMP>();
        hover.HoverChanged += hovering =>
        {
            row.hovered = hovering;
            if (hovering && row.isBuyRow)
            {
                // 커진 행이 이웃 행 위에 그려지게 한다(위치는 offset으로 정하므로 순서와 무관).
                row.root.transform.SetAsLastSibling();
            }
        };
        // 구입 행: 좌클릭 한 번에 1개 구매. 우클릭·가운데 클릭은 무시한다.
        hover.Clicked += button =>
        {
            if (row.isBuyRow && button == PointerEventData.InputButton.Left)
            {
                BuyClicked?.Invoke(index);
            }
        };

        return row;
    }

    private Text CreateText(RectTransform parent, string objectName, float x, float width, TextAnchor anchor)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        var textRect = (RectTransform)textObject.transform;
        textRect.SetParent(parent, false);
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(0f, 1f);
        textRect.pivot = new Vector2(0f, 0.5f);
        textRect.anchoredPosition = new Vector2(x, 0f);
        textRect.sizeDelta = new Vector2(width, 0f);
        Text text = textObject.GetComponent<Text>();
        text.font = font;
        text.fontSize = 28;
        text.alignment = anchor;
        text.color = textColor;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private void Tint(Button button, bool active)
    {
        if (button != null && button.targetGraphic != null)
        {
            button.targetGraphic.color = active ? tabActiveColor : tabIdleColor;
        }
    }

    private static void Bind(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null)
        {
            button.onClick.AddListener(action);
        }
    }
}
