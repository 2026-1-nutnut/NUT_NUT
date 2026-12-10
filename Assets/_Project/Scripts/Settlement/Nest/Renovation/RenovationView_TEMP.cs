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
    private const float RowHeight = 110f;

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

    [Header("행 hover 확대")]
    [Tooltip("행에 마우스를 올렸을 때 행 내용(보이는 부분)의 확대 배율.")]
    [SerializeField, Min(1f)] private float hoverScale = 1.15f;
    [Tooltip("확대·복귀에 걸리는 시간(초, unscaled).")]
    [SerializeField, Min(0f)] private float hoverScaleDuration = 0.1f;

    private readonly List<RowWidgets> rows = new List<RowWidgets>();
    private readonly List<RenovationRowData> shownData = new List<RenovationRowData>();
    private readonly StringBuilder builder = new StringBuilder();
    private int guideIndex = -1;
    private readonly DialogueTypewriter writer = new DialogueTypewriter();

    public event Action<int> PurchaseClicked;
    public event Action CloseClicked;

    private sealed class RowWidgets
    {
        public GameObject root;
        public RectTransform visual;   // 확대 대상(보이는 부분). 클릭 영역(root)은 원래 크기 그대로.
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
        rowMaxedColor = GamePanelStyle.Tan;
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
        if (dialogueBubble != null && dialogueText != null)
        {
            DialoguePanel.Paint(dialogueBubble.GetComponent<Image>(), new Color32(57, 41, 35, 255));
            var speaker = DialoguePanel.Header(dialogueBubble.transform);
            speaker.text = "다람쥐의 혼잣말";
            speaker.color = GamePanelStyle.Tan;
            dialogueText.font = DialoguePanel.ReadingFont;
            dialogueText.fontSize = 28;
            dialogueText.color = GamePanelStyle.Cream;
            dialogueText.alignment = TextAnchor.MiddleLeft;
            dialogueText.lineSpacing = 1.25f;
            DialoguePanel.Inset(dialogueText.rectTransform, 28f, 52f, 28f, 16f);
        }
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
                rows[i].visual.localScale = Vector3.one;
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
        for (int i = 0; i < data.Count; i++)
        {
            shownData.Add(data[i]);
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
        // 짧게 부드럽게(unscaled) 목표 배율로 움직인다.
        float range = Mathf.Max(0.0001f, hoverScale - 1f);
        float step = hoverScaleDuration <= 0f ? float.MaxValue : range / hoverScaleDuration * Time.unscaledDeltaTime;
        for (int i = 0; i < rows.Count; i++)
        {
            RowWidgets row = rows[i];
            if (row.visual == null)
            {
                continue;
            }

            float target = row.hovered && row.root.activeInHierarchy ? hoverScale : 1f;
            float current = row.visual.localScale.x;
            if (Mathf.Approximately(current, target))
            {
                continue;
            }

            float next = Mathf.MoveTowards(current, target, step);
            row.visual.localScale = new Vector3(next, next, 1f);
        }
    }

    private void ApplyRow(RowWidgets row, RenovationRowData data)
    {
        Color main = data.maxed ? dimmedTextColor : textColor;
        row.background.color = data.maxed ? rowMaxedColor : rowColor;
        row.name.text = data.name;
        row.name.color = main;
        row.level.text = data.levelText;
        row.level.color = main;

        if (data.maxed)
        {
            row.acorns.text = "최대 레벨";
            row.acorns.color = dimmedTextColor;
            row.materials.text = string.Empty;
        }
        else
        {
            row.acorns.text = data.acornText;
            row.acorns.color = data.acornLacking ? lackingColor : main;
            row.materials.text = BuildMaterials(data.materials);
            row.materials.color = main;
        }

        ApplyIcon(row.icon, data.icon, data.name, data.maxed);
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
                builder.Append("   ");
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

    private static void ApplyIcon(Image image, Sprite sprite, string label, bool dimmed)
    {
        if (image == null)
        {
            return;
        }

        if (sprite != null)
        {
            image.sprite = sprite;
            image.color = dimmed ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
            return;
        }

        // 아이콘이 없으면 이름으로 정한 임시 색 사각형.
        image.sprite = null;
        Color fallback = Color.HSVToRGB(Mathf.Abs((label ?? string.Empty).GetHashCode() % 360) / 360f, 0.45f, 0.85f);
        image.color = dimmed ? new Color(0.45f, 0.45f, 0.45f) : fallback;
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
            ApplyIcon(guideIcon, data.icon, data.name, false);
            if (guideDescription != null)
            {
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
                if (row.hovered)
                {
                    row.root.transform.SetAsLastSibling();
                }
            }
        }

        RefreshGuideFromHover();
    }

    private RowWidgets CreateRow(int index)
    {
        var row = new RowWidgets();
        // root: 클릭·hover를 받는 영역(투명 이미지). 확대하지 않으므로 이웃 행과 hover 경계가 겹치지 않는다.
        row.root = new GameObject($"Row_{index}", typeof(RectTransform), typeof(Image), typeof(RenovationRowHover_TEMP));
        row.root.layer = gameObject.layer;
        var rect = (RectTransform)row.root.transform;
        rect.SetParent(listContent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(8f, -(index + 1) * RowHeight + 6f);
        rect.offsetMax = new Vector2(-8f, -index * RowHeight - 6f);
        Image hitArea = row.root.GetComponent<Image>();
        hitArea.color = new Color(0f, 0f, 0f, 0f);
        hitArea.raycastTarget = true;

        // visual: 보이는 부분(배경, 아이콘, 문구). 가운데 기준으로 확대하며 레이캐스트를 받지 않는다.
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
        iconRect.anchoredPosition = new Vector2(12f, 0f);
        iconRect.sizeDelta = new Vector2(72f, 72f);
        row.icon = iconObject.GetComponent<Image>();
        row.icon.raycastTarget = false;

        row.name = CreateText(row.visual, "Name", 100f, 250f, 32);
        row.level = CreateText(row.visual, "Level", 355f, 150f, 28);
        row.acorns = CreateText(row.visual, "Acorns", 510f, 220f, 28);
        row.materials = CreateText(row.visual, "Materials", 735f, 420f, 28);
        row.materials.supportRichText = true;

        var hover = row.root.GetComponent<RenovationRowHover_TEMP>();
        hover.HoverChanged += hovering =>
        {
            row.hovered = hovering;
            if (hovering)
            {
                // 커진 행이 이웃 행 위에 그려지게 한다(위치는 offset으로 정하므로 순서와 무관).
                row.root.transform.SetAsLastSibling();
            }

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

    private Text CreateText(RectTransform parent, string objectName, float x, float width, int fontSize)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        textObject.layer = gameObject.layer;
        var textRect = (RectTransform)textObject.transform;
        textRect.SetParent(parent, false);
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(0f, 1f);
        textRect.pivot = new Vector2(0f, 0.5f);
        textRect.anchoredPosition = new Vector2(x, 0f);
        textRect.sizeDelta = new Vector2(width, 0f);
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
