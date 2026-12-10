using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Dialogue and monologue share input and typewriter timing. Notices use their own reading card.
public class TownDialogueBox : MonoBehaviour
{
    private static readonly Color BadgeColor = new Color32(119, 81, 61, 255);
    private const string DirectionColor = "#6E5448";
    private const string ThoughtDirectionColor = "#DABDA1";

    public event Action SkipRequested;

    public float CharactersPerSecond { get; set; } = 30f;

    // false면 진행·선택·Skip 입력을 받지 않는다(페이드 아웃 중 등).
    public bool InputEnabled { get; set; } = true;

    public bool SkipVisible
    {
        get => skipButton != null && skipButton.activeSelf;
        set
        {
            if (skipButton != null)
            {
                skipButton.SetActive(value);
            }
        }
    }

    private Font bodyFont;
    private Font headingFont;
    private DialoguePanel panel;
    private GameObject noticeCard;
    private Text noticeText;
    private Text noticeMark;
    private GameObject skipButton;
    private RectTransform skipRect;
    private RectTransform choiceRoot;
    private readonly List<Button> choiceButtons = new List<Button>();
    private readonly List<Image> choiceImages = new List<Image>();
    private readonly List<Text> choiceLabels = new List<Text>();

    private bool typing;
    private readonly DialogueTypewriter writer = new DialogueTypewriter();
    private bool waitingForInput;
    private bool advanceRequested;
    private bool choosing;
    private int choiceIndex;
    private int choiceCount;
    private int chosen = -1;
    private int inputStartFrame = -1;
    private Vector2 lastChoicePointer;

    // 캔버스(1920x1080 기준) 아래에 대화창 레이어를 만든다. Skip 버튼은 기본으로 보인다.
    public static TownDialogueBox Create(Transform canvas)
    {
        var layer = new GameObject("DialogueLayer", typeof(RectTransform));
        layer.transform.SetParent(canvas, false);
        Stretch((RectTransform)layer.transform, 0f);
        var box = layer.AddComponent<TownDialogueBox>();
        box.Build();
        return box;
    }

    // 이름표와 함께 한 줄을 보여 주고, 플레이어가 넘길 때까지 기다린다.
    public IEnumerator Say(string speaker, string text, bool notice = false) => ShowLine(speaker, text, notice, false);

    public IEnumerator Think(string speaker, string text) => ShowLine(speaker, text, false, true);

    private IEnumerator ShowLine(string speaker, string text, bool notice, bool thought)
    {
        HideChoices();
        noticeCard.SetActive(notice);
        noticeMark.enabled = false;
        if (notice) panel.Hide();
        else panel.Present(speaker, text, thought);
        Text target = notice ? noticeText : panel.Body;
        string directionColor = thought ? ThoughtDirectionColor : DirectionColor;

        List<Segment> segments = Parse(text ?? string.Empty);
        int total = 0;
        foreach (Segment segment in segments)
        {
            total += segment.Text.Length;
        }

        inputStartFrame = Time.frameCount;
        advanceRequested = false;
        waitingForInput = false;
        typing = true;

        // DialogueTypewriter가 글자 진행과 글자별 효과음을 맡고, 화면 표시는 지문 서식(Compose)으로 그린다.
        const string HiddenMarker = "<color=#00000000>";
        writer.Begin(text ?? string.Empty, rendered =>
        {
            int marker = rendered.IndexOf(HiddenMarker, StringComparison.Ordinal);
            target.text = Compose(segments, marker < 0 ? total : marker, directionColor);
        });
        while (writer.IsTyping && !advanceRequested)
        {
            writer.Tick(Time.unscaledDeltaTime, CharactersPerSecond);
            yield return null;
        }

        writer.Complete();
        target.text = Compose(segments, total, directionColor);
        typing = false;
        advanceRequested = false;
        inputStartFrame = Time.frameCount;
        waitingForInput = true;
        if (notice) noticeMark.enabled = true;
        else panel.SetReady(true);
        while (!advanceRequested)
        {
            yield return null;
        }

        waitingForInput = false;
        advanceRequested = false;
        if (notice) noticeMark.enabled = false;
        else panel.SetReady(false);
    }

    // 선택지를 띄우고 고를 때까지 기다린다. 대화창(마지막 대사)은 그대로 둔다.
    public IEnumerator Choose(IReadOnlyList<string> options, Action<int> onChosen)
    {
        noticeCard.SetActive(false);
        EnsureChoiceButtons(options.Count);
        choiceCount = options.Count;
        for (int i = 0; i < choiceButtons.Count; i++)
        {
            bool used = i < choiceCount;
            choiceButtons[i].gameObject.SetActive(used);
            if (used)
            {
                choiceLabels[i].text = options[i];
            }
        }

        choiceRoot.gameObject.SetActive(true);
        choiceIndex = 0;
        lastChoicePointer = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        chosen = -1;
        inputStartFrame = Time.frameCount;
        choosing = true;
        RefreshChoiceHighlight();

        while (chosen < 0)
        {
            yield return null;
        }

        choosing = false;
        int result = chosen;
        HideChoices();
        onChosen?.Invoke(result);
    }

    // 진행 중인 Say/Choose 대기를 그대로 두고 모든 창을 숨긴다(쓰는 쪽이 코루틴을 멈춘 뒤 호출한다).
    public void HideAll()
    {
        typing = false;
        waitingForInput = false;
        choosing = false;
        if (panel != null)
        {
            panel.Hide();
            noticeCard.SetActive(false);
        }

        HideChoices();
    }

    private void Update()
    {
        if (!InputEnabled)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (SkipVisible && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            SkipRequested?.Invoke();
            return;
        }

        // 창이 바뀐 프레임의 입력은 쓰지 않는다(같은 키 입력이 두 번 먹히지 않게).
        if (Time.frameCount == inputStartFrame)
        {
            return;
        }

        if (choosing)
        {
            UpdateChoiceInput(keyboard);
            return;
        }

        if ((typing || waitingForInput) && AdvancePressed(keyboard))
        {
            advanceRequested = true;
        }
    }

    private void UpdateChoiceInput(Keyboard keyboard)
    {
        if (keyboard != null)
        {
            if (keyboard.upArrowKey.wasPressedThisFrame || KeyboardBindings.Pressed(KeyboardAction.MoveForward))
            {
                choiceIndex = (choiceIndex + choiceCount - 1) % choiceCount;
                RefreshChoiceHighlight();
            }
            else if (keyboard.downArrowKey.wasPressedThisFrame || KeyboardBindings.Pressed(KeyboardAction.MoveBackward))
            {
                choiceIndex = (choiceIndex + 1) % choiceCount;
                RefreshChoiceHighlight();
            }

            if (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                KeyboardBindings.Pressed(KeyboardAction.Interact))
            {
                chosen = choiceIndex;
            }
        }

        // A stationary pointer must not undo an arrow-key selection.
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 point = mouse.position.ReadValue();
            if (point == lastChoicePointer) return;
            lastChoicePointer = point;
            for (int i = 0; i < choiceCount; i++)
            {
                if (i != choiceIndex && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)choiceButtons[i].transform, point, null))
                {
                    choiceIndex = i;
                    RefreshChoiceHighlight();
                }
            }
        }
    }

    private bool AdvancePressed(Keyboard keyboard)
    {
        if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
        {
            return true;
        }

        if (KeyboardBindings.Pressed(KeyboardAction.Interact))
        {
            return true;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            // Skip 버튼 위의 클릭은 진행으로 보지 않는다(버튼이 처리한다).
            Vector2 point = mouse.position.ReadValue();
            return !SkipVisible || !RectTransformUtility.RectangleContainsScreenPoint(skipRect, point, null);
        }

        return false;
    }

    // ---------- 지문 표시 ----------

    private struct Segment
    {
        public string Text;
        public bool Direction;
    }

    // "(먼 곳을 보며) 음?" → [지문 "(먼 곳을 보며)"] [대사 " 음?"]
    private static List<Segment> Parse(string text)
    {
        var segments = new List<Segment>();
        int index = 0;
        while (index < text.Length)
        {
            int open = text.IndexOf('(', index);
            int close = open >= 0 ? text.IndexOf(')', open + 1) : -1;
            if (open < 0 || close < 0)
            {
                segments.Add(new Segment { Text = text.Substring(index), Direction = false });
                break;
            }

            if (open > index)
            {
                segments.Add(new Segment { Text = text.Substring(index, open - index), Direction = false });
            }

            segments.Add(new Segment { Text = text.Substring(open, close - open + 1), Direction = true });
            index = close + 1;
        }

        return segments;
    }

    // 보이는 글자는 지문 서식을 입히고, 남은 글자는 투명하게 깔아 줄바꿈 위치가 타이핑 중에 흔들리지 않게 한다.
    private static string Compose(List<Segment> segments, int visible, string directionColor)
    {
        var shown = new StringBuilder();
        var hidden = new StringBuilder();
        int left = visible;
        foreach (Segment segment in segments)
        {
            int take = Mathf.Clamp(left, 0, segment.Text.Length);
            left -= take;
            if (take > 0)
            {
                string part = segment.Text.Substring(0, take);
                shown.Append(segment.Direction ? "<color=" + directionColor + ">" + part + "</color>" : part);
            }

            if (take < segment.Text.Length)
            {
                hidden.Append(segment.Text, take, segment.Text.Length - take);
            }
        }

        if (hidden.Length > 0)
        {
            shown.Append("<color=#00000000>").Append(hidden).Append("</color>");
        }

        return shown.ToString();
    }

    // ---------- UI ----------

    private void Build()
    {
        GamePanelStyle style = GamePanelStyle.Current;
        bodyFont = DialoguePanel.ReadingFont;
        headingFont = style != null && style.Body != null ? style.Body : bodyFont;

        panel = DialoguePanel.Create(transform);
        BuildNoticeCard(style);
        BuildChoices();
        BuildSkipButton(style);

        noticeCard.SetActive(false);
        choiceRoot.gameObject.SetActive(false);
    }

    private void BuildNoticeCard(GamePanelStyle style)
    {
        // 화면 가운데 종이 카드(전단지). 기울이지 않는다.
        RectTransform shadow = CreateImage("NoticeShadow", transform, new Color(0f, 0f, 0f, 0.35f));
        shadow.anchorMin = shadow.anchorMax = shadow.pivot = new Vector2(0.5f, 0.5f);
        shadow.sizeDelta = new Vector2(820f, 620f);
        shadow.anchoredPosition = new Vector2(10f, -12f);
        if (style != null)
        {
            style.Paint(shadow.GetComponent<Image>(), new Color(0f, 0f, 0f, 0.35f));
        }

        RectTransform card = CreateImage("NoticeCard", shadow, GamePanelStyle.Cream);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(820f, 620f);
        card.anchoredPosition = new Vector2(-10f, 12f);
        if (style != null)
        {
            Image cardImage = card.GetComponent<Image>();
            style.Paint(cardImage, GamePanelStyle.Cream);
            cardImage.pixelsPerUnitMultiplier = 1.5f;
        }

        noticeCard = shadow.gameObject;

        noticeText = CreateText("Text", card, headingFont, 50, TextAnchor.MiddleCenter, GamePanelStyle.Ink);
        Stretch(noticeText.rectTransform, 56f);
        noticeText.horizontalOverflow = HorizontalWrapMode.Wrap;
        noticeText.verticalOverflow = VerticalWrapMode.Overflow;
        noticeText.lineSpacing = 1.2f;

        noticeMark = CreateText("Next", card, bodyFont, 26, TextAnchor.MiddleCenter, BadgeColor);
        noticeMark.text = "▼";
        RectTransform mark = noticeMark.rectTransform;
        mark.anchorMin = mark.anchorMax = new Vector2(1f, 0f);
        mark.sizeDelta = new Vector2(36f, 34f);
        mark.anchoredPosition = new Vector2(-44f, 36f);
        noticeMark.enabled = false;
    }

    private void BuildChoices()
    {
        // 대화창 바로 위, 오른쪽에 세로로 쌓는다.
        choiceRoot = CreateRect("Choices", panel.Frame);
        choiceRoot.anchorMin = choiceRoot.anchorMax = Vector2.one;
        choiceRoot.pivot = Vector2.right;
        choiceRoot.anchoredPosition = new Vector2(0f, 12f);
        choiceRoot.sizeDelta = new Vector2(448f, 0f);
        var layout = choiceRoot.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.LowerRight;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = choiceRoot.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private void EnsureChoiceButtons(int count)
    {
        GamePanelStyle style = GamePanelStyle.Current;
        while (choiceButtons.Count < count)
        {
            int index = choiceButtons.Count;
            RectTransform rect = CreateImage("Choice" + (index + 1), choiceRoot, GamePanelStyle.Cream);
            rect.sizeDelta = new Vector2(448f, 56f);
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 56f;
            Image image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            if (style != null)
            {
                style.Paint(image, GamePanelStyle.Cream);
                image.pixelsPerUnitMultiplier = 2f;
            }

            Text label = CreateText("Label", rect, bodyFont, 26, TextAnchor.MiddleLeft, GamePanelStyle.Ink);
            DialoguePanel.Inset(label.rectTransform, 24f, 4f, 24f, 4f);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                if (choosing && InputEnabled && Time.frameCount != inputStartFrame)
                {
                    chosen = index;
                }
            });

            choiceButtons.Add(button);
            choiceImages.Add(image);
            choiceLabels.Add(label);
        }
    }

    private void RefreshChoiceHighlight()
    {
        for (int i = 0; i < choiceButtons.Count; i++)
        {
            bool selected = i == choiceIndex;
            choiceImages[i].color = selected ? GamePanelStyle.Leather : GamePanelStyle.Cream;
            choiceLabels[i].color = selected ? GamePanelStyle.Cream : GamePanelStyle.Ink;
        }
    }

    private void HideChoices()
    {
        choosing = false;
        if (choiceRoot != null)
        {
            choiceRoot.gameObject.SetActive(false);
        }
    }

    private void BuildSkipButton(GamePanelStyle style)
    {
        RectTransform rect = CreateImage("Skip", transform, GamePanelStyle.Leather);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(156f, 48f);
        rect.anchoredPosition = new Vector2(-32f, -28f);
        Image image = rect.GetComponent<Image>();
        image.raycastTarget = true;
        if (style != null)
        {
            style.Paint(image, GamePanelStyle.Leather);
            image.pixelsPerUnitMultiplier = 2f;
        }

        Text label = CreateText("Label", rect, bodyFont, 24, TextAnchor.MiddleCenter, GamePanelStyle.Cream);
        label.text = "건너뛰기";
        Stretch(label.rectTransform, 0f);

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        button.colors = colors;
        button.onClick.AddListener(() =>
        {
            if (InputEnabled)
            {
                SkipRequested?.Invoke();
            }
        });
        skipButton = rect.gameObject;
        skipRect = rect;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static RectTransform CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return (RectTransform)go.transform;
    }

    private static Text CreateText(string name, Transform parent, Font font, int size, TextAnchor anchor, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.supportRichText = true;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }
}
