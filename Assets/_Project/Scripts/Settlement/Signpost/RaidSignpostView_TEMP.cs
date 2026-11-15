using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// TEMP: 이정표 화면의 간이 uGUI 구현. 로직(RaidSignpostController)은 IRaidSignpostView로만 부르므로
// 이 컴포넌트와 SignpostCanvas_TEMP를 지우고 다른 구현으로 바꿔도 로직은 그대로 동작한다.
// 고정 요소(제목, [출발], [닫기])는 씬 오브젝트이고, 구역 줄만 실행 중에 만든다.
public class RaidSignpostView_TEMP : MonoBehaviour, IRaidSignpostView
{
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private RectTransform listContent;
    [SerializeField] private Button departButton;
    [SerializeField] private Button closeButton;
    [SerializeField, Min(20f)] private float rowHeight = 96f;

    [Header("스타일")]
    [SerializeField] private Font font;
    [SerializeField] private Color rowColor = new Color(0.25f, 0.22f, 0.18f, 0.95f);
    [SerializeField] private Color rowSelectedColor = new Color(0.6f, 0.45f, 0.18f, 0.95f);
    [SerializeField] private Color lockedRowColor = new Color(0.2f, 0.2f, 0.2f, 0.8f);
    [SerializeField] private Color textColor = new Color(0.96f, 0.93f, 0.86f);
    [SerializeField] private Color lockedTextColor = new Color(0.55f, 0.55f, 0.55f);

    private readonly List<Image> rowBackgrounds = new List<Image>();
    private readonly List<bool> rowLocked = new List<bool>();
    private readonly List<GameObject> rowObjects = new List<GameObject>();

    public event Action<int> ZoneClicked;
    public event Action DepartClicked;
    public event Action CloseClicked;

    private void Awake()
    {
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        if (departButton != null)
        {
            departButton.onClick.AddListener(() => DepartClicked?.Invoke());
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(() => CloseClicked?.Invoke());
        }
    }

    public void SetOpen(bool open)
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(open);
        }
    }

    public void ShowZones(IReadOnlyList<RaidZoneRowData> rows)
    {
        if (listContent == null)
        {
            return;
        }

        foreach (GameObject row in rowObjects)
        {
            Destroy(row);
        }

        rowObjects.Clear();
        rowBackgrounds.Clear();
        rowLocked.Clear();
        for (int i = 0; i < rows.Count; i++)
        {
            CreateRow(i, rows[i]);
        }

        listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, rows.Count * rowHeight);
    }

    public void ShowSelection(int index)
    {
        for (int i = 0; i < rowBackgrounds.Count; i++)
        {
            rowBackgrounds[i].color = rowLocked[i] ? lockedRowColor : i == index ? rowSelectedColor : rowColor;
        }
    }

    public void SetDepartInteractable(bool interactable)
    {
        if (departButton != null)
        {
            departButton.interactable = interactable;
        }
    }

    private void CreateRow(int index, RaidZoneRowData data)
    {
        var rowObject = new GameObject(data.locked ? $"Zone_{index}_Locked" : $"Zone_{index}", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)rowObject.transform;
        rect.SetParent(listContent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(10f, -(index + 1) * rowHeight + 5f);
        rect.offsetMax = new Vector2(-10f, -index * rowHeight - 5f);
        var background = rowObject.GetComponent<Image>();
        background.color = data.locked ? lockedRowColor : rowColor;

        if (data.locked)
        {
            // 잠긴 줄: "잠금"만 회색으로. 버튼이 없고 레이캐스트도 받지 않아 눌러도 반응이 없다.
            background.raycastTarget = false;
            CreateText(rect, data.lockedText, 30f, 600f, lockedTextColor);
        }
        else
        {
            var button = rowObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => ZoneClicked?.Invoke(index));
            CreateText(rect, data.name, 30f, 300f, textColor);
            CreateText(rect, data.difficultyText, 340f, 220f, textColor);
            CreateText(rect, data.profitText, 570f, 220f, textColor);
        }

        rowObjects.Add(rowObject);
        rowBackgrounds.Add(background);
        rowLocked.Add(data.locked);
    }

    private void CreateText(RectTransform parent, string value, float x, float width, Color color)
    {
        var textObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
        var textRect = (RectTransform)textObject.transform;
        textRect.SetParent(parent, false);
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(0f, 1f);
        textRect.pivot = new Vector2(0f, 0.5f);
        textRect.anchoredPosition = new Vector2(x, 0f);
        textRect.sizeDelta = new Vector2(width, 0f);
        Text text = textObject.GetComponent<Text>();
        text.font = font;
        text.fontSize = 34;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.text = value ?? string.Empty;
    }
}
