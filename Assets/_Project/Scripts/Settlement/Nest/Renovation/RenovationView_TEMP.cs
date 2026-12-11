using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// TEMP: 개조 화면의 간이 uGUI 구현. 개조 로직(RenovationController)은 IRenovationView로만 부르므로
// 이 컴포넌트와 RenovationCanvas_TEMP를 지우고 다른 IRenovationView 구현으로 바꿔도 로직은 그대로 동작한다.
// 고정 요소는 씬 오브젝트(에디터 셋업 메뉴로 생성)이고, 목록 행만 실행 중에 만든다.
public class RenovationView_TEMP : MonoBehaviour, IRenovationView
{
    private const float RowHeight = 116f;
    private const float TextInset = 24f;
    private const float IconTextInset = 104f;
    private const float TitleY = 24f;

    [Header("루트")]
    [SerializeField] private GameObject panelRoot;

    [Header("왼쪽 안내 (행에 올렸을 때만 보인다)")]
    [SerializeField] private GameObject guideRoot;
    [SerializeField] private Image guideIcon;
    [SerializeField] private Text guideDescription;
    [SerializeField] private GameObject dialogueBubble;
    [SerializeField] private Text dialogueText;

    [Header("오른쪽 위")]
    [SerializeField] private Text acornText;
    [SerializeField] private Button closeButton;

    [Header("목록")]
    [SerializeField] private RectTransform listContent;

    [Header("스타일")]
    [SerializeField] private Font font;
    [SerializeField] private Color rowColor = new Color(0.22f, 0.2f, 0.18f, 0.95f);
    [SerializeField] private Color rowMaxedColor = new Color(0.25f, 0.25f, 0.25f, 0.6f);
    [SerializeField] private Color textColor = new Color(0.96f, 0.93f, 0.86f);
    [SerializeField] private Color dimmedTextColor = new Color(0.55f, 0.55f, 0.55f);
    [SerializeField] private Color lackingColor = new Color(0.95f, 0.4f, 0.35f);

    private readonly List<RowWidgets> rows = new List<RowWidgets>();
    private readonly List<RenovationRowData> shownData = new List<RenovationRowData>();
    private readonly StringBuilder builder = new StringBuilder();
    private bool hasRowIcons;
    private int guideIndex = -1;
    private readonly DialogueTypewriter writer = new DialogueTypewriter();

    public event Action<int> PurchaseClicked;
    public event Action CloseClicked;

    private sealed class RowWidgets
    {
        public GameObject root;
        public RectTransform visual;
        public Image background;
        public Image icon;
        public Text name;
        public Text level;
        public Text acorns;
        public Text materials;
        public bool hovered;
    }

    private void Awake()
    {
        ApplyPanelStyle();

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
        }

        SetGuide(-1);
    }

    private void ApplyPanelStyle()
    {
        var style = GamePanelStyle.Current;
        font = style.Body;
        rowColor = GamePanelStyle.Cream;
        rowMaxedColor = Color.Lerp(GamePanelStyle.Cream, GamePanelStyle.Tan, 0.45f);
        textColor = GamePanelStyle.Ink;
        dimmedTextColor = new Color32(108, 78, 62, 255);
        lackingColor = new Color32(157, 57, 43, 255);
        if (panelRoot == null) return;

        panelRoot.GetComponent<Image>().color = new Color(.12f, .08f, .06f, .58f);
        foreach (var label in panelRoot.GetComponentsInChildren<Text>(true)) label.font = font;
        if (listContent != null)
        {
            var list = listContent.parent;
            style.Paint(list.GetComponent<Image>(), GamePanelStyle.Walnut);
            style.Paint(list.parent.GetComponent<Image>(), GamePanelStyle.Leather);
            var title = list.parent.Find("Title")?.GetComponent<Text>();
            if (title != null) { title.font = style.Heading; title.color = GamePanelStyle.Cream; }
        }
        if (guideRoot != null)
        {
            var image = guideRoot.GetComponent<Image>() ?? guideRoot.AddComponent<Image>();
            style.Paint(image, GamePanelStyle.Walnut);
            image.raycastTarget = false;
        }
        if (guideDescription != null) guideDescription.color = GamePanelStyle.Cream;
        if (dialogueBubble != null) style.Paint(dialogueBubble.GetComponent<Image>(), GamePanelStyle.Cream);
        if (dialogueText != null) dialogueText.color = GamePanelStyle.Ink;
        if (acornText != null) acornText.color = GamePanelStyle.Cream;
        if (closeButton != null)
        {
            ((RectTransform)closeButton.transform).sizeDelta = new Vector2(80f, 80f);
            style.SetCloseIcon(closeButton);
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
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].hovered = false;
                if (i < shownData.Count) rows[i].background.color = RowColor(shownData[i].maxed, false);
            }

            SetGuide(-1);
        }
    }

    public void ShowAcorns(int acorns)
    {
        if (acornText != null)
        {
            acornText.text = $"도토리 {acorns}";
        }
    }

    public void ShowRows(IReadOnlyList<RenovationRowData> data)
    {
        if (listContent == null)
        {
            return;
        }

        shownData.Clear();
        hasRowIcons = false;
        for (int i = 0; i < data.Count; i++)
        {
            shownData.Add(data[i]);
            hasRowIcons |= data[i].icon != null;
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
        // 목록이 다시 그려진 뒤(구매 직후 등) 마우스가 아직 행 위에 있으면 확대와 안내를 유지한다.
        RefreshHoverFromPointer();
    }

    public void ShowDialogue(string line)
    {
        bool visible = !string.IsNullOrEmpty(line) && guideIndex >= 0;
        if (dialogueText != null)
        {
            writer.Begin(visible ? line : string.Empty, text => dialogueText.text = text);
        }

        if (dialogueBubble != null)
        {
            dialogueBubble.SetActive(visible);
        }
    }

    private void Update()
    {
        writer.Tick(Time.unscaledDeltaTime);
    }

    private void ApplyRow(RowWidgets row, RenovationRowData data)
    {
        Color main = data.maxed ? dimmedTextColor : textColor;
        row.background.color = RowColor(data.maxed, row.hovered);
        RectTransform nameRect = row.name.rectTransform;
        RectTransform acornsRect = row.acorns.rectTransform;
        float textInset = hasRowIcons ? IconTextInset : TextInset;
        nameRect.offsetMin = new Vector2(textInset, nameRect.offsetMin.y);
        acornsRect.offsetMin = new Vector2(textInset, acornsRect.offsetMin.y);
        SetLabelY(row.name, data.maxed ? 0f : TitleY);
        SetLabelY(row.level, data.maxed ? 0f : TitleY);
        row.name.text = data.name;
        row.name.color = main;
        row.level.text = data.maxed ? "최대 레벨" : data.levelText;
        row.level.color = dimmedTextColor;
        row.acorns.text = data.maxed ? string.Empty : data.acornText;
        row.acorns.color = data.acornLacking ? lackingColor : textColor;
        row.materials.text = data.maxed ? string.Empty : BuildMaterials(data.materials);
        row.materials.color = textColor;
        ApplyIcon(row.icon, data.icon, data.maxed);
    }

    private static void SetLabelY(Text label, float y)
    {
        RectTransform rect = label.rectTransform;
        rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
    }

    private Color RowColor(bool maxed, bool hovered)
    {
        if (maxed) return rowMaxedColor;
        return hovered ? Color.Lerp(rowColor, Color.white, 0.25f) : rowColor;
    }

    // 모자라는 재료만 붉은색(rich text).
    private string BuildMaterials(RenovationMaterialText[] materials)
    {
        builder.Clear();
        if (materials == null)
        {
            return string.Empty;
        }

        string lackingHex = ColorUtility.ToHtmlStringRGB(lackingColor);
        for (int i = 0; i < materials.Length; i++)
        {
            if (i > 0)
            {
                builder.Append("  ·  ");
            }

            if (materials[i].lacking)
            {
                builder.Append("<color=#").Append(lackingHex).Append('>').Append(materials[i].text).Append("</color>");
            }
            else
            {
                builder.Append(materials[i].text);
            }
        }

        return builder.ToString();
    }

    private static void ApplyIcon(Image image, Sprite sprite, bool dimmed)
    {
        if (image == null)
        {
            return;
        }

        image.enabled = sprite != null;
        image.sprite = sprite;
        image.preserveAspect = true;
        image.color = dimmed ? new Color(1f, 1f, 1f, .5f) : Color.white;
    }

    // 왼쪽 안내: index가 -1이면 모두 숨긴다. 다른 행으로 바뀌면 대사를 지운다.
    private void SetGuide(int index)
    {
        bool changed = index != guideIndex;
        guideIndex = index;
        bool visible = index >= 0 && index < shownData.Count;
        if (guideRoot != null)
        {
            guideRoot.SetActive(visible);
        }

        if (visible)
        {
            RenovationRowData data = shownData[index];
            ApplyIcon(guideIcon, data.icon, false);
            if (guideDescription != null)
            {
                guideDescription.alignment = TextAnchor.MiddleCenter;
                guideDescription.rectTransform.anchoredPosition = new Vector2(0f, data.icon != null ? -10f : 168f);
                guideDescription.text = data.description;
            }
        }

        if (changed || !visible)
        {
            ShowDialogue(string.Empty);
        }
    }

    private void RefreshGuideFromHover()
    {
        int index = -1;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].hovered && rows[i].root.activeInHierarchy)
            {
                index = i;
                break;
            }
        }

        SetGuide(index);
    }

    // EventSystem 레이캐스트로 지금 마우스 아래에 있는 행을 다시 판단한다(다른 캔버스가 위에 있으면 제외된다).
    private void RefreshHoverFromPointer()
    {
        EventSystem eventSystem = EventSystem.current;
        Mouse mouse = Mouse.current;
        if (eventSystem != null && mouse != null)
        {
            var pointer = new PointerEventData(eventSystem) { position = mouse.position.ReadValue() };
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(pointer, hits);
            GameObject top = hits.Count > 0 ? hits[0].gameObject : null;
            for (int i = 0; i < rows.Count; i++)
            {
                RowWidgets row = rows[i];
                row.hovered = top != null && row.root.activeInHierarchy && top.transform.IsChildOf(row.root.transform);
                if (i < shownData.Count) row.background.color = RowColor(shownData[i].maxed, row.hovered);
            }
        }

        RefreshGuideFromHover();
    }

    private RowWidgets CreateRow(int index)
    {
        var row = new RowWidgets();
        // 투명한 배경으로 행 전체에서 클릭과 호버를 받는다.
        row.root = new GameObject($"Row_{index}", typeof(RectTransform), typeof(Image), typeof(RenovationRowHover_TEMP));
        row.root.layer = gameObject.layer;
        var rect = (RectTransform)row.root.transform;
        rect.SetParent(listContent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(12f, -(index + 1) * RowHeight + 8f);
        rect.offsetMax = new Vector2(-12f, -index * RowHeight - 4f);
        Image hitArea = row.root.GetComponent<Image>();
        hitArea.color = new Color(0f, 0f, 0f, 0f);
        hitArea.raycastTarget = true;

        // 배경, 아이콘, 문구는 레이캐스트를 받지 않는다.
        var visualObject = new GameObject("Visual", typeof(RectTransform), typeof(Image));
        visualObject.layer = gameObject.layer;
        row.visual = (RectTransform)visualObject.transform;
        row.visual.SetParent(rect, false);
        row.visual.anchorMin = Vector2.zero;
        row.visual.anchorMax = Vector2.one;
        row.visual.pivot = new Vector2(0.5f, 0.5f);
        row.visual.offsetMin = Vector2.zero;
        row.visual.offsetMax = Vector2.zero;
        row.background = visualObject.GetComponent<Image>();
        GamePanelStyle.Current.Paint(row.background, rowColor);
        row.background.raycastTarget = false;

        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObject.layer = gameObject.layer;
        var iconRect = (RectTransform)iconObject.transform;
        iconRect.SetParent(row.visual, false);
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(TextInset, 0f);
        iconRect.sizeDelta = new Vector2(64f, 64f);
        row.icon = iconObject.GetComponent<Image>();
        row.icon.raycastTarget = false;

        row.name = CreateText(row.visual, "Name", 0f, 0.72f, TitleY, 32);
        row.name.font = GamePanelStyle.Current.Heading;
        row.level = CreateText(row.visual, "Level", 0.72f, 1f, TitleY, 24);
        row.level.alignment = TextAnchor.MiddleRight;
        row.acorns = CreateText(row.visual, "Acorns", 0f, 0.26f, -24f, 24);
        row.materials = CreateText(row.visual, "Materials", 0.26f, 1f, -24f, 24);
        row.materials.supportRichText = true;

        var hover = row.root.GetComponent<RenovationRowHover_TEMP>();
        hover.HoverChanged += hovering =>
        {
            row.hovered = hovering;
            if (index < shownData.Count) row.background.color = RowColor(shownData[index].maxed, hovering);
            RefreshGuideFromHover();
        };
        // 좌클릭 한 번에 1회 구매 시도. 우클릭·가운데 클릭은 무시한다.
        hover.Clicked += button =>
        {
            if (button == PointerEventData.InputButton.Left)
            {
                PurchaseClicked?.Invoke(index);
            }
        };

        return row;
    }

    private Text CreateText(RectTransform parent, string objectName, float left, float right, float y, int fontSize)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        textObject.layer = gameObject.layer;
        var textRect = (RectTransform)textObject.transform;
        textRect.SetParent(parent, false);
        textRect.anchorMin = new Vector2(left, 0.5f);
        textRect.anchorMax = new Vector2(right, 0.5f);
        textRect.offsetMin = new Vector2(TextInset, y - 20f);
        textRect.offsetMax = new Vector2(-TextInset, y + 20f);
        Text text = textObject.GetComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = textColor;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }
}
