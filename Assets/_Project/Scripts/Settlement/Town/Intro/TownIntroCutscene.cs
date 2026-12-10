using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 게임 시작 인트로 컷신: 검은 화면 → 그림 1장 페이드 인 → 다람쥐 혼잣말(타이핑) → 페이드 아웃 → 마을.
// - 타이틀에서 싱글 플레이를 누르면 처음부터 재생한다. 일반 저장 복원은 1일차 아침에 미완료 대사부터 이어진다.
// - 이 씬을 에디터에서 바로 Play할 때는 playWhenOpenedDirectly가 켜져 있으면 재생한다.
// - 재생 중에는 TownInputLock을 잡아 이동·상호작용·카메라를 막고, 끝나거나 꺼질 때 반드시 푼다.
// - 대화창은 공용 TownDialogueBox를 쓴다(클릭 / Space / 상호작용 키로 진행, Skip 버튼·Esc).
// - Skip이면 바로 페이드 아웃하고 끝낸다. 끝나면 Finished가 발생한다(첫날 튜토리얼이 여기에 붙는다).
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
    [Tooltip("검은 화면 대사 뒤 그림이 나타나는 시간(초).")]
    [SerializeField, Min(0f)] private float pictureFadeSeconds = 1.6f;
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

    internal static bool Completed { get; private set; }
    internal static int NextLine { get; private set; }
    internal static void RestoreProgress(bool completed, int nextLine)
    {
        Completed = completed;
        NextLine = nextLine;
    }
    private static bool replayRequested;

    internal static void RequestReplay() => replayRequested = true;

    // Play를 시작한 첫 씬. 이 씬이 그 씬이면 '직접 재생'으로 본다(TownDayFlow와 같은 방식).
    private static int startSceneHandle = -1;

    private bool holdsLock;
    private bool finishing;

    private GameObject canvasObject;
    private CanvasGroup rootGroup;
    private CanvasGroup pictureGroup;
    private RectTransform pictureFrame;
    private TownDialogueBox box;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        RestoreProgress(false, 0);
        replayRequested = false;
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
        bool replay = replayRequested;
        replayRequested = false;
        if (replay)
        {
            RestoreProgress(false, 0);
            TownTutorialDay1.ResetSessionProgress();
        }

        if (!ShouldPlay(replay))
        {
            return;
        }

        IsPlaying = true;
        holdsLock = true;
        TownInputLock.Lock();

        // 첫 프레임부터 검은 화면으로 마을을 가린다.
        BuildUi();
        StartCoroutine(PlayRoutine());
    }

    private bool ShouldPlay(bool replay)
    {
        if (Completed || dialogue == null || dialogue.Lines.Count == 0)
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

        return replay || (manager.CurrentDay == 1 && manager.CurrentPhase == DayPhase.MorningNest);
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
        // 타이틀 페이드·로딩 화면(이 캔버스보다 위)이 사라진 뒤에 대사를 시작한다.
        float deadline = Time.realtimeSinceStartup + overlayWaitTimeout;
        while ((TitleScreenFade.IsActive || SceneLoadingScreen.IsVisible) && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        yield return new WaitForSecondsRealtime(openingPause);

        var lines = dialogue.Lines;
        bool pictureShown = false;
        for (int i = NextLine; i < lines.Count; i++)
        {
            // 검은 화면 대사가 끝나면 대화창을 잠시 내리고 그림을 페이드 인한다.
            if (!pictureShown && i >= blackScreenLines)
            {
                pictureShown = true;
                yield return ShowPicture();
            }

            IntroDialogueSet.Line line = lines[i];
            yield return line.Style == IntroDialogueSet.LineStyle.Notice
                ? box.Say(line.Speaker, line.Text, true)
                : box.Think(line.Speaker, line.Text);
            NextLine = i + 1;
        }

        yield return FinishRoutine();
    }

    private IEnumerator ShowPicture()
    {
        box.HideAll();
        if (pictureGroup == null)
        {
            yield break;
        }

        // 액자가 살짝 커지며 나타난다.
        yield return Fade(t =>
        {
            pictureGroup.alpha = t;
            pictureFrame.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, t);
        }, 0f, 1f, pictureFadeSeconds);
    }

    private IEnumerator FinishRoutine()
    {
        finishing = true;
        if (box != null)
        {
            box.InputEnabled = false;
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
        Completed = true;
        GameSaveSync.Current?.SaveTown();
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

        box = TownDialogueBox.Create(canvasObject.transform);
        box.CharactersPerSecond = charactersPerSecond;
        box.SkipRequested += Skip;
    }

    private void BuildPictureFrame(GamePanelStyle style)
    {
        // 검은 화면 가운데: 그림자 → 양피지 종이 → 그림. 양피지만 살짝 기울인다.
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

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }
}
