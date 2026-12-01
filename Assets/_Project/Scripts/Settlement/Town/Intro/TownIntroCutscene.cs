using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 게임 시작 인트로 컷신: 검은 화면 → 그림 1장 페이드 인 → 다람쥐 혼잣말(타이핑) → 페이드 아웃 → 마을.
// - 타이틀에서 시작해 1일차 아침(MorningNest)에 마을이 처음 열릴 때 한 번만 재생한다(같은 실행 중에는 다시 뜨지 않는다).
// - 이 씬을 에디터에서 바로 Play할 때는 playWhenOpenedDirectly가 켜져 있으면 재생한다.
// - 재생 중에는 TownInputLock을 잡아 이동·상호작용·카메라를 막고, 끝나거나 꺼질 때 반드시 푼다.
// - 진행: 클릭 / Space / 상호작용 키. 타이핑 중에는 문장 전체를 바로 보여 주고, 다 나온 뒤에는 다음 줄로 넘어간다.
// - Skip 버튼 또는 Esc로 바로 페이드 아웃하고 끝낸다. 끝나면 Finished가 발생한다(다음 튜토리얼 단계가 여기에 붙는다).
// UI는 실행 시 직접 만들며 글꼴·색은 GamePanelStyle.Current를 쓴다(RentTalk_TEMP 말풍선과 같은 모양).
public class TownIntroCutscene : MonoBehaviour
{
    [SerializeField] private IntroDialogueSet dialogue;
    [Tooltip("그림. 검은 화면 가운데에 비율을 유지해 표시한다. 비어 있으면 검은 화면만 쓴다.")]
    [SerializeField] private Sprite picture;
    [Tooltip("그림 뒤에 까는 양피지 종이(테두리로 보인다). 비어 있으면 GamePanelStyle 바탕을 누런색으로 칠해 쓴다.")]
    [SerializeField] private Sprite parchment;
    [Tooltip("그림이 들어갈 최대 크기(1920x1080 기준). 비율을 유지해 이 안에 맞춘다.")]
    [SerializeField] private Vector2 pictureMaxSize = new Vector2(1010f, 560f);
    [Tooltip("그림 바깥으로 보이는 양피지 테두리 두께.")]
    [SerializeField, Min(0f)] private float framePadding = 50f;
    [Tooltip("액자 전체 기울기(도). 음수면 시계 방향.")]
    [SerializeField] private float frameTilt = -2.5f;
    [Tooltip("화면 가운데에서 액자를 옮기는 거리. 아래 대화창과 겹치지 않게 조금 위로 올린다.")]
    [SerializeField] private Vector2 frameOffset = new Vector2(0f, 95f);
    [Tooltip("처음 이 줄 수만큼은 그림 없이 검은 화면에서 대사만 보여 준다. 그다음 줄 전에 그림이 페이드 인한다.")]
    [SerializeField, Min(0)] private int blackScreenLines = 2;
    [Tooltip("검은 화면에서 첫 대사가 나오기 전 잠깐 쉬는 시간(초).")]
    [SerializeField, Min(0f)] private float openingPause = 0.5f;
    [Tooltip("이 씬을 에디터에서 바로 Play했을 때도 재생한다(확인용).")]
    [SerializeField] private bool playWhenOpenedDirectly = true;
    [SerializeField, Min(1f)] private float charactersPerSecond = 30f;
    [SerializeField, Min(0f)] private float fadeSeconds = 0.6f;
    [Tooltip("마을 UI(상점 10 ~ 디버그 500)보다 위, 설정(20000)·타이틀 페이드(32000)보다 아래.")]
    [SerializeField] private int sortingOrder = 1000;
    [Tooltip("끝난 뒤 점프를 막는 시간(초). 마지막 Space 입력으로 바로 점프하지 않게 한다.")]
    [SerializeField, Min(0f)] private float jumpBlockAfterFinish = 0.5f;
    [Tooltip("타이틀 페이드·로딩 화면이 사라지기를 기다리는 최대 시간(초).")]
    [SerializeField, Min(0f)] private float overlayWaitTimeout = 15f;

    // 컷신이 끝났을 때(마지막 줄 이후 또는 Skip) 한 번 발생한다. 중간에 꺼지면 발생하지 않는다.
    public event Action Finished;

    public bool IsPlaying { get; private set; }

    private static readonly Color DialogueBadgeColor = new Color32(119, 81, 61, 255);

    // 같은 실행 중 한 번만 재생한다.
    private static bool playedThisRun;
    // Play를 시작한 첫 씬. 이 씬이 그 씬이면 '직접 재생'으로 본다(TownDayFlow와 같은 방식).
    private static int startSceneHandle = -1;

    private bool holdsLock;
    private bool finishing;
    private bool typing;
    private bool waitingForInput;
    private bool advanceRequested;
    private int lineStartFrame = -1;

    private GameObject canvasObject;
    private CanvasGroup rootGroup;
    private CanvasGroup pictureGroup;
    private RectTransform pictureFrame;
    private GameObject dialogueBox;
    private GameObject nameBadge;
    private Text nameText;
    private Text dialogueText;
    private Text dialogueMark;
    private GameObject noticeCard;
    private Text noticeText;
    private Text noticeMark;
    private RectTransform skipRect;
    private Font bodyFont;
    private Font headingFont;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        playedThisRun = false;
        startSceneHandle = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RecordStartScene()
    {
        startSceneHandle = SceneManager.GetActiveScene().handle;
    }

    private bool IsDirectPlay => gameObject.scene.handle == startSceneHandle;

    private void Start()
    {
        if (!ShouldPlay())
        {
            return;
        }

        playedThisRun = true;
        IsPlaying = true;
        holdsLock = true;
        TownInputLock.Lock();

        // 첫 프레임부터 검은 화면으로 마을을 가린다.
        BuildUi();
        StartCoroutine(PlayRoutine());
    }

    private bool ShouldPlay()
    {
        if (playedThisRun || dialogue == null || dialogue.Lines.Count == 0)
        {
            return false;
        }

        if (IsDirectPlay && !playWhenOpenedDirectly)
        {
            return false;
        }

        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            // 타이틀을 거친 시작이면 GameManager가 항상 있다. 없을 때는 직접 재생 확인용으로만 재생한다.
            return IsDirectPlay;
        }

        return manager.CurrentDay == 1 && manager.CurrentPhase == DayPhase.MorningNest;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ReleaseLock();
        if (canvasObject != null)
        {
            canvasObject.SetActive(false);
        }

        IsPlaying = false;
    }

    private void OnDestroy()
    {
        ReleaseLock();
        if (canvasObject != null)
        {
            Destroy(canvasObject);
        }
    }

    private void Update()
    {
        if (!IsPlaying || finishing)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Skip();
            return;
        }

        if (dialogueMark != null)
        {
            bool blink = waitingForInput && Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
            dialogueMark.enabled = blink && dialogueBox.activeSelf;
            noticeMark.enabled = blink && noticeCard.activeSelf;
        }

        // 줄이 바뀐 프레임의 입력은 다음 줄로 넘기지 않는다.
        if ((typing || waitingForInput) && Time.frameCount != lineStartFrame && AdvancePressed())
        {
            advanceRequested = true;
        }
    }

    private bool AdvancePressed()
    {
        Keyboard keyboard = Keyboard.current;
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
            return skipRect == null || !RectTransformUtility.RectangleContainsScreenPoint(skipRect, point, null);
        }

        return false;
    }

    public void Skip()
    {
        if (!IsPlaying || finishing)
        {
            return;
        }

        StopAllCoroutines();
        StartCoroutine(FinishRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        // 타이틀 페이드·로딩 화면(이 캔버스보다 위)이 사라진 뒤에 그림을 보여 준다.
        float deadline = Time.realtimeSinceStartup + overlayWaitTimeout;
        while ((TitleScreenFade.IsActive || SceneLoadingScreen.IsVisible) && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        yield return new WaitForSecondsRealtime(openingPause);

        var lines = dialogue.Lines;
        bool pictureShown = false;
        for (int i = 0; i < lines.Count; i++)
        {
            // 검은 화면 대사가 끝나면 대화창을 잠시 내리고 그림을 페이드 인한다.
            if (!pictureShown && i >= blackScreenLines)
            {
                pictureShown = true;
                yield return ShowPicture();
            }

            yield return ShowLine(lines[i]);
        }

        yield return FinishRoutine();
    }

    private IEnumerator ShowPicture()
    {
        dialogueBox.SetActive(false);
        noticeCard.SetActive(false);
        if (pictureGroup == null)
        {
            yield break;
        }

        // 액자가 살짝 커지며 나타난다.
        yield return Fade(t =>
        {
            pictureGroup.alpha = t;
            pictureFrame.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, t);
        }, 0f, 1f, fadeSeconds);
    }

    private IEnumerator ShowLine(IntroDialogueSet.Line line)
    {
        bool notice = line.Style == IntroDialogueSet.LineStyle.Notice;
        dialogueBox.SetActive(!notice);
        noticeCard.SetActive(notice);
        Text target = notice ? noticeText : dialogueText;

        if (!notice)
        {
            bool hasSpeaker = !string.IsNullOrEmpty(line.Speaker);
            nameBadge.SetActive(hasSpeaker);
            nameText.text = hasSpeaker ? line.Speaker : string.Empty;
        }

        string full = line.Text;
        lineStartFrame = Time.frameCount;
        advanceRequested = false;
        waitingForInput = false;
        typing = true;

        // 남은 글자는 투명하게 두어 줄바꿈 위치가 타이핑 중에 흔들리지 않게 한다.
        float shown = 0f;
        while (shown < full.Length && !advanceRequested)
        {
            shown += charactersPerSecond * Time.unscaledDeltaTime;
            int count = Mathf.Clamp(Mathf.FloorToInt(shown), 0, full.Length);
            target.text = count >= full.Length
                ? full
                : full.Substring(0, count) + "<color=#00000000>" + full.Substring(count) + "</color>";
            yield return null;
        }

        target.text = full;
        typing = false;
        advanceRequested = false;
        lineStartFrame = Time.frameCount;
        waitingForInput = true;
        while (!advanceRequested)
        {
            yield return null;
        }

        waitingForInput = false;
        advanceRequested = false;
    }

    private IEnumerator FinishRoutine()
    {
        finishing = true;
        typing = false;
        waitingForInput = false;
        if (dialogueMark != null)
        {
            dialogueMark.enabled = false;
            noticeMark.enabled = false;
        }

        // 화면 전체(검은 배경 포함)를 걷어 내어 마을이 드러나게 한다.
        if (rootGroup != null)
        {
            rootGroup.interactable = false;
            yield return Fade(t => rootGroup.alpha = t, rootGroup.alpha, 0f, fadeSeconds);
        }

        if (canvasObject != null)
        {
            Destroy(canvasObject);
            canvasObject = null;
        }

        IsPlaying = false;
        ReleaseLock();
        TownPlayerTemp.BlockJump(jumpBlockAfterFinish);
        Finished?.Invoke();
    }

    private void ReleaseLock()
    {
        if (!holdsLock)
        {
            return;
        }

        holdsLock = false;
        TownInputLock.Unlock();
    }

    private static IEnumerator Fade(Action<float> apply, float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            apply(to);
            yield break;
        }

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            apply(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration)));
            yield return null;
        }

        apply(to);
    }

    // ---------- UI ----------

    private void BuildUi()
    {
        GamePanelStyle style = GamePanelStyle.Current;
        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        bodyFont = style != null && style.Body != null ? style.Body : fallback;
        headingFont = style != null && style.Heading != null ? style.Heading : bodyFont;

        canvasObject = new GameObject("TownIntroCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        rootGroup = canvasObject.GetComponent<CanvasGroup>();

        // 검은 배경. 클릭을 막아 마을 UI로 새지 않게 한다.
        RectTransform black = CreateImage("Black", canvasObject.transform, Color.black);
        black.GetComponent<Image>().raycastTarget = true;
        Stretch(black, 0f);

        if (picture != null)
        {
            BuildPictureFrame(style);
        }

        BuildDialogueBox(style);
        BuildNoticeCard(style);
        BuildSkipButton(style);

        dialogueBox.SetActive(false);
        noticeCard.SetActive(false);
    }

    private void BuildPictureFrame(GamePanelStyle style)
    {
        // 검은 화면 가운데: 그림자 → 양피지 종이 → 그림. 전체를 살짝 기울인다.
        float aspect = picture.rect.width / Mathf.Max(1f, picture.rect.height);
        Vector2 size = new Vector2(pictureMaxSize.x, pictureMaxSize.x / aspect);
        if (size.y > pictureMaxSize.y)
        {
            size = new Vector2(pictureMaxSize.y * aspect, pictureMaxSize.y);
        }

        Vector2 paperSize = size + Vector2.one * (framePadding * 2f);

        pictureFrame = CreateRect("PictureFrame", canvasObject.transform);
        pictureFrame.anchorMin = pictureFrame.anchorMax = pictureFrame.pivot = new Vector2(0.5f, 0.5f);
        pictureFrame.anchoredPosition = frameOffset;
        pictureFrame.sizeDelta = paperSize;
        pictureFrame.localRotation = Quaternion.Euler(0f, 0f, frameTilt);
        pictureGroup = pictureFrame.gameObject.AddComponent<CanvasGroup>();
        pictureGroup.alpha = 0f;
        pictureGroup.blocksRaycasts = false;

        Color paperColor = parchment != null ? Color.white : new Color32(222, 196, 146, 255);

        RectTransform shadow = CreateImage("Shadow", pictureFrame, new Color(0f, 0f, 0f, 0.55f));
        Stretch(shadow, 0f);
        shadow.anchoredPosition = new Vector2(14f, -16f);
        PaintPaper(shadow.GetComponent<Image>(), style, new Color(0f, 0f, 0f, 0.55f));

        RectTransform paper = CreateImage("Parchment", pictureFrame, paperColor);
        Stretch(paper, 0f);
        PaintPaper(paper.GetComponent<Image>(), style, paperColor);

        RectTransform photo = CreateImage("Picture", pictureFrame, Color.white);
        photo.anchorMin = photo.anchorMax = photo.pivot = new Vector2(0.5f, 0.5f);
        photo.sizeDelta = size;
        // 양피지만 기울이고 그림은 화면에 똑바로 둔다.
        photo.localRotation = Quaternion.Euler(0f, 0f, -frameTilt);
        Image photoImage = photo.GetComponent<Image>();
        photoImage.sprite = picture;
        photoImage.preserveAspect = true;

        // 그림 가장자리에 얇은 갈색 선을 둘러 종이에 붙인 사진처럼 보이게 한다.
        var outline = photo.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.36f, 0.22f, 0.1f, 0.6f);
        outline.effectDistance = new Vector2(2f, -2f);
    }

    private void PaintPaper(Image image, GamePanelStyle style, Color color)
    {
        if (parchment != null)
        {
            image.sprite = parchment;
            image.type = Image.Type.Simple;
            image.color = color;
        }
        else if (style != null)
        {
            style.Paint(image, color);
        }
    }

    private void BuildDialogueBox(GamePanelStyle style)
    {
        // 화면 아래 크림색 말풍선 + 기울어진 이름표(RentTalk_TEMP 말풍선과 같은 모양, 컷신용으로 조금 크게).
        RectTransform bubble = CreateImage("Dialogue", canvasObject.transform, GamePanelStyle.Cream);
        bubble.anchorMin = new Vector2(0.15f, 0f);
        bubble.anchorMax = new Vector2(0.85f, 0f);
        bubble.pivot = new Vector2(0.5f, 0f);
        bubble.anchoredPosition = new Vector2(0f, 56f);
        bubble.sizeDelta = new Vector2(0f, 210f);
        Image surface = bubble.GetComponent<Image>();
        if (style != null)
        {
            style.Paint(surface, GamePanelStyle.Cream);
            surface.pixelsPerUnitMultiplier = 24f / 56f;
        }

        dialogueBox = bubble.gameObject;

        dialogueText = CreateText("Text", bubble, bodyFont, 34, TextAnchor.MiddleLeft, GamePanelStyle.Ink);
        Stretch(dialogueText.rectTransform, 0f);
        dialogueText.rectTransform.offsetMin = new Vector2(56f, 30f);
        dialogueText.rectTransform.offsetMax = new Vector2(-72f, -36f);
        dialogueText.horizontalOverflow = HorizontalWrapMode.Wrap;
        dialogueText.lineSpacing = 1.15f;

        RectTransform badge = CreateImage("Speaker", bubble, DialogueBadgeColor);
        Image badgeImage = badge.GetComponent<Image>();
        if (style != null)
        {
            style.Paint(badgeImage, DialogueBadgeColor);
            badgeImage.pixelsPerUnitMultiplier = 24f / 28f;
        }

        badge.anchorMin = badge.anchorMax = Vector2.up;
        badge.sizeDelta = new Vector2(160f, 54f);
        badge.anchoredPosition = new Vector2(70f, -14f);
        badge.localRotation = Quaternion.Euler(0f, 0f, 6f);
        nameBadge = badge.gameObject;
        nameText = CreateText("Name", badge, headingFont, 30, TextAnchor.MiddleCenter, GamePanelStyle.Cream);
        Stretch(nameText.rectTransform, 0f);

        dialogueMark = CreateText("Next", bubble, bodyFont, 22, TextAnchor.MiddleCenter, DialogueBadgeColor);
        dialogueMark.text = "▼";
        RectTransform mark = dialogueMark.rectTransform;
        mark.anchorMin = mark.anchorMax = new Vector2(1f, 0f);
        mark.sizeDelta = new Vector2(32f, 30f);
        mark.anchoredPosition = new Vector2(-44f, 30f);
        dialogueMark.enabled = false;
    }

    private void BuildNoticeCard(GamePanelStyle style)
    {
        // 화면 가운데 종이 카드(전단지). 기울이지 않는다.
        RectTransform shadow = CreateImage("NoticeShadow", canvasObject.transform, new Color(0f, 0f, 0f, 0.35f));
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
        card.localRotation = Quaternion.identity;
        if (style != null)
        {
            Image cardImage = card.GetComponent<Image>();
            style.Paint(cardImage, GamePanelStyle.Cream);
            cardImage.pixelsPerUnitMultiplier = 24f / 56f;
        }

        noticeCard = shadow.gameObject;

        noticeText = CreateText("Text", card, headingFont, 50, TextAnchor.MiddleCenter, GamePanelStyle.Ink);
        Stretch(noticeText.rectTransform, 56f);
        noticeText.horizontalOverflow = HorizontalWrapMode.Wrap;
        noticeText.verticalOverflow = VerticalWrapMode.Overflow;
        noticeText.lineSpacing = 1.2f;

        noticeMark = CreateText("Next", card, bodyFont, 26, TextAnchor.MiddleCenter, DialogueBadgeColor);
        noticeMark.text = "▼";
        RectTransform mark = noticeMark.rectTransform;
        mark.anchorMin = mark.anchorMax = new Vector2(1f, 0f);
        mark.sizeDelta = new Vector2(36f, 34f);
        mark.anchoredPosition = new Vector2(-44f, 36f);
        noticeMark.enabled = false;
    }

    private void BuildSkipButton(GamePanelStyle style)
    {
        RectTransform rect = CreateImage("Skip", canvasObject.transform, GamePanelStyle.Leather);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(150f, 60f);
        rect.anchoredPosition = new Vector2(-40f, -36f);
        Image image = rect.GetComponent<Image>();
        image.raycastTarget = true;
        if (style != null)
        {
            style.Paint(image, GamePanelStyle.Leather);
            image.pixelsPerUnitMultiplier = 24f / 28f;
        }

        Text label = CreateText("Label", rect, headingFont, 30, TextAnchor.MiddleCenter, GamePanelStyle.Cream);
        label.text = "Skip ▶";
        Stretch(label.rectTransform, 0f);

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        button.colors = colors;
        button.onClick.AddListener(Skip);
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
