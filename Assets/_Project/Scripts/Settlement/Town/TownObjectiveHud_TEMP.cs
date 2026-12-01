using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// TEMP: 마을(03_Settlement)의 목표 표시. 첫날 튜토리얼이 끝날 때 화면 위쪽 가운데에 목표 카드를 크게 띄웠다가
// 왼쪽 위로 작게 줄여 남긴다. 같은 실행 중 튜토리얼을 이미 끝냈으면(TownTutorialDay1.Completed) 씬이 열릴 때 바로 작은 표시로 보인다.
// 마을 씬에만 있다(상시 서비스·다른 씬에는 없다). 진행 저장은 아직 없다.
public class TownObjectiveHud_TEMP : MonoBehaviour
{
    [Tooltip("상점(10)·이정표(15) 등 마을 패널보다 아래에 둔다.")]
    [SerializeField] private int sortingOrder = 9;
    [Tooltip("왼쪽 위 작은 표시의 카드 크기(배율 적용 전).")]
    [SerializeField] private Vector2 cardSize = new Vector2(900f, 200f);
    [Tooltip("처음 크게 보일 때 화면 상단 가로 전체를 채우는 띠의 높이.")]
    [SerializeField] private float bannerHeight = 220f;
    [Tooltip("작은 표시 배율과 왼쪽 위 여백.")]
    [SerializeField, Range(0.2f, 1f)] private float cornerScale = 0.5f;
    [SerializeField] private Vector2 cornerMargin = new Vector2(28f, 28f);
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
            PlaceCorner();
            cardGroup.alpha = 1f;
        }
    }

    // 큰 카드를 holdSeconds 동안 보여 준 뒤 왼쪽 위로 줄인다. 줄어든 표시는 그대로 남는다.
    public IEnumerator PlayCard(string title, string body, float holdSeconds)
    {
        EnsureUi();
        SetTexts(title, body);
        Canvas.ForceUpdateCanvases();
        // 처음에는 화면 상단 가로 전체를 채우는 띠로 내려온다.
        Vector2 bannerSize = new Vector2(canvasRect.rect.width, bannerHeight);
        card.anchoredPosition = new Vector2(0f, bannerHeight * 0.3f);
        card.sizeDelta = bannerSize;
        card.localScale = Vector3.one;

        for (float elapsed = 0f; elapsed < 0.3f; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / 0.3f);
            cardGroup.alpha = t;
            card.anchoredPosition = new Vector2(0f, Mathf.Lerp(bannerHeight * 0.3f, 0f, t));
            yield return null;
        }

        cardGroup.alpha = 1f;
        card.anchoredPosition = Vector2.zero;
        yield return new WaitForSecondsRealtime(holdSeconds);

        // 왼쪽 위 작은 표시로 줄어든다(크기·위치·배율을 함께 옮긴다).
        Vector2 cornerPosition = CornerPosition();
        for (float elapsed = 0f; elapsed < shrinkSeconds; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / shrinkSeconds);
            card.anchoredPosition = Vector2.Lerp(Vector2.zero, cornerPosition, t);
            card.sizeDelta = Vector2.Lerp(bannerSize, cardSize, t);
            card.localScale = Vector3.one * Mathf.Lerp(1f, cornerScale, t);
            yield return null;
        }

        PlaceCorner();
    }

    private void SetTexts(string title, string body)
    {
        titleText.text = title;
        bodyText.text = body;
    }

    private void PlaceCorner()
    {
        card.anchoredPosition = CornerPosition();
        card.sizeDelta = cardSize;
        card.localScale = Vector3.one * cornerScale;
    }

    // 카드는 왼쪽 위 기준(anchor·pivot)으로 둔다.
    private Vector2 CornerPosition() => new Vector2(cornerMargin.x, -cornerMargin.y);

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
        Font heading = style != null && style.Heading != null ? style.Heading : body;

        var cardObject = new GameObject("ObjectiveCard", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        cardObject.transform.SetParent(canvasObject.transform, false);
        card = (RectTransform)cardObject.transform;
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0f, 1f);
        card.sizeDelta = cardSize;
        Image surface = cardObject.GetComponent<Image>();
        surface.raycastTarget = false;
        surface.color = GamePanelStyle.Cream;
        if (style != null)
        {
            style.Paint(surface, GamePanelStyle.Cream);
            surface.pixelsPerUnitMultiplier = 24f / 56f;
        }

        cardGroup = cardObject.GetComponent<CanvasGroup>();
        cardGroup.alpha = 0f;
        cardGroup.blocksRaycasts = false;
        cardGroup.interactable = false;

        titleText = CreateText("Title", card, heading, 44, GamePanelStyle.Leather);
        var titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 0.55f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.offsetMin = new Vector2(32f, 0f);
        titleRect.offsetMax = new Vector2(-32f, -14f);

        bodyText = CreateText("Body", card, body, 38, GamePanelStyle.Ink);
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
