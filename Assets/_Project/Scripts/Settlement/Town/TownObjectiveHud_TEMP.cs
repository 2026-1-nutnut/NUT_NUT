using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// TEMP: 마을(03_Settlement)의 목표 표시. 첫날 튜토리얼이 끝날 때 화면 위쪽 가운데에 목표 카드를 크게 띄웠다가
// 화면 상단의 작은 목표 카드로 줄여 남긴다. 같은 실행 중 튜토리얼을 이미 끝냈으면(TownTutorialDay1.Completed)
// 씬이 열릴 때 바로 그 띠로 보인다. 마을 씬에만 있다(상시 서비스·다른 씬에는 없다). 진행 저장은 아직 없다.
public class TownObjectiveHud_TEMP : MonoBehaviour
{
    [Tooltip("상점(10)·이정표(15) 등 마을 패널보다 아래에 둔다.")]
    [SerializeField] private int sortingOrder = 9;
    [Tooltip("처음 크게 보이는 카드 크기.")]
    [SerializeField] private Vector2 cardSize = new Vector2(900f, 200f);
    [Tooltip("큰 카드 위치: 화면 위쪽 가운데에서 아래로 내린 거리.")]
    [SerializeField] private float cardTopOffset = 150f;
    [Tooltip("줄어든 띠의 배율(글자 크기도 함께 줄어든다). 상단 가운데에 유지한다.")]
    [SerializeField, Range(0.2f, 1f)] private float barScale = 0.5f;
    [SerializeField, Min(0f)] private float shrinkSeconds = 0.6f;

    private RectTransform canvasRect;
    private RectTransform card;
    private CanvasGroup cardGroup;
    private Text titleText;
    private Text bodyText;

    private void Start()
    {
        if (TownTutorialDay1.Completed && !string.IsNullOrEmpty(TownTutorialDay1.ObjectiveText))
        {
            EnsureUi();
            SetTexts(TownTutorialDay1.ObjectiveTitle, TownTutorialDay1.ObjectiveText);
            Canvas.ForceUpdateCanvases();
            PlaceBar();
            cardGroup.alpha = 1f;
        }
    }

    // 큰 카드를 holdSeconds 동안 보여 준 뒤 상단의 작은 카드로 줄인다. 줄어든 띠는 그대로 남는다.
    public IEnumerator PlayCard(string title, string body, float holdSeconds)
    {
        EnsureUi();
        SetTexts(title, body);
        Canvas.ForceUpdateCanvases();
        Vector2 bigPosition = BigPosition();
        card.anchoredPosition = bigPosition;
        card.sizeDelta = cardSize;
        card.localScale = Vector3.one * 0.9f;

        for (float elapsed = 0f; elapsed < 0.25f; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / 0.25f);
            cardGroup.alpha = t;
            card.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, t);
            yield return null;
        }

        cardGroup.alpha = 1f;
        card.localScale = Vector3.one;
        yield return new WaitForSecondsRealtime(holdSeconds);

        // 같은 카드를 상단 요약으로 접는다.
        Vector2 barSize = BarSize();
        for (float elapsed = 0f; elapsed < shrinkSeconds; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / shrinkSeconds);
            card.anchoredPosition = Vector2.Lerp(bigPosition, new Vector2(0f,-16f), t);
            card.sizeDelta = Vector2.Lerp(cardSize, barSize, t);
            card.localScale = Vector3.one * Mathf.Lerp(1f, barScale, t);
            yield return null;
        }

        PlaceBar();
    }

    private void SetTexts(string title, string body)
    {
        titleText.text = title;
        bodyText.text = body;
    }

    private void PlaceBar()
    {
        card.anchoredPosition = new Vector2(0f,-16f);
        card.sizeDelta = BarSize();
        card.localScale = Vector3.one * barScale;
    }

    private Vector2 BarSize() => new Vector2(Mathf.Min(canvasRect.rect.width / barScale - 48f,
        Mathf.Max(titleText.preferredWidth, bodyText.preferredWidth) + 80f), cardSize.y);

    private Vector2 BigPosition() => new Vector2(0f,-cardTopOffset);

    private void EnsureUi()
    {
        if (card != null)
        {
            return;
        }

        var canvasObject = new GameObject("TownObjectiveCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = (RectTransform)canvasObject.transform;

        GamePanelStyle style = GamePanelStyle.Current;
        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Font body = style != null && style.Body != null ? style.Body : fallback;

        var cardObject = new GameObject("ObjectiveCard", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        cardObject.transform.SetParent(canvasObject.transform, false);
        card = (RectTransform)cardObject.transform;
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, 1f);
        card.sizeDelta = cardSize;
        Image surface = cardObject.GetComponent<Image>();
        surface.raycastTarget = false;
        surface.color = GamePanelStyle.Cream;
        if (style != null)
        {
            style.Paint(surface, GamePanelStyle.Cream);
            surface.pixelsPerUnitMultiplier = 2f;
        }

        cardGroup = cardObject.GetComponent<CanvasGroup>();
        cardGroup.alpha = 0f;
        cardGroup.blocksRaycasts = false;
        cardGroup.interactable = false;

        titleText = CreateText("Title", card, body, 32, GamePanelStyle.Leather);
        var titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 0.55f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.offsetMin = new Vector2(32f, 0f);
        titleRect.offsetMax = new Vector2(-32f, -14f);

        bodyText = CreateText("Body", card, DialoguePanel.ReadingFont, 38, GamePanelStyle.Ink);
        var bodyRect = bodyText.rectTransform;
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 0.58f);
        bodyRect.offsetMin = new Vector2(32f, 20f);
        bodyRect.offsetMax = new Vector2(-32f, 0f);
    }

    private static Text CreateText(string name, Transform parent, Font font, int size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }
}
