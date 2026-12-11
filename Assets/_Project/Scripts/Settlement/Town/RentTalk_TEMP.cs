using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// TEMP: 청설모(InteractPoint_Talk)와 대화하면 대사 중 하나를 무작위로 골라 화면 아래 대화창에 띄운다.
// 대화 중에는 TownInputLock을 걸어 이동과 상호작용 안내를 막고, 상호작용 또는 점프 키로 닫는다.
// 월세 기능이 생기기 전까지 쓰는 임시 대사 표시이며, 대화창 UI는 실행 시 직접 만든다.
// 플레이어가 E/Space로 대사를 닫으면 Closed가 발생한다(예: 청설모 대화가 끝나면 RenovationController가 개조 화면을 연다).
// onlyAtNight를 켜면 밤(EveningSort)에만 대사를 띄운다(예: 밤에 이정표에 말을 걸면 피곤하다는 대사).
// onlyAtNight 대사(밤 이정표)는 새 독백 패널(DialoguePanel)로, 나머지는 기존 말풍선으로 보여 준다.
[RequireComponent(typeof(TownInteractable))]
public class RentTalk_TEMP : MonoBehaviour
{
    private const float CameraMoveSeconds = 0.65f;

    [Tooltip("대화할 때 이 중 하나를 무작위로 보여준다.")]
    [SerializeField] private string[] lines =
    {
        "왔어? 월세는 잊지 않았지?",
        "이 나무에 사는 건 내 덕이야. 알지?"
    };
    [SerializeField, Min(8)] private int fontSize = 66;
    [Tooltip("대화창 높이(1920x1080 기준).")]
    [SerializeField, Min(80f)] private float boxHeight = 230f;
    [SerializeField] private Font font;
    [Tooltip("대화가 끝난 뒤 점프를 막는 시간(초). Space로 닫자마자 점프하지 않게 한다.")]
    [SerializeField, Min(0f)] private float jumpBlockAfterClose = 0.5f;
    [Tooltip("켜면 밤(GameManager 단계 EveningSort)에만 대사를 띄운다. 낮에는 아무것도 하지 않는다.")]
    [SerializeField] private bool onlyAtNight;

    [SerializeField] private string speakerName;
    [SerializeField] private Transform dialogueCameraPoint;
    private TownInteractable interactable;
    private GameObject canvasObject;
    private Text bodyText;
    private Text nextMark;
    private DialoguePanel panel; // onlyAtNight일 때만 쓴다
    private readonly DialogueTypewriter writer = new DialogueTypewriter();
    private bool isOpen;
    private bool holdsLock;
    private TownThirdPersonCameraLink_TEMP dialogueCamera;
    private Pose cameraBeforeTalk;
    private Coroutine cameraRoutine;
    private int openedFrame = -1;
    private int closedFrame = -1;

    // 플레이어가 대사를 닫았을 때 한 번 발생한다. 비활성화로 닫힐 때는 발생하지 않는다.
    public event Action<RentTalk_TEMP> Closed;

    private void Awake()
    {
        interactable = GetComponent<TownInteractable>();
    }

    private void OnEnable()
    {
        interactable.OnInteracted += HandleInteracted;
    }

    private void OnDisable()
    {
        interactable.OnInteracted -= HandleInteracted;
        if (cameraRoutine != null)
        {
            StopCoroutine(cameraRoutine);
            cameraRoutine = null;
        }
        if (dialogueCamera != null)
        {
            dialogueCamera.CancelDialogueReturn();
            dialogueCamera.transform.SetPositionAndRotation(cameraBeforeTalk.position, cameraBeforeTalk.rotation);
            dialogueCamera = null;
        }
        if (isOpen)
        {
            HideLine();
            TownPlayerTemp.BlockJump(jumpBlockAfterClose);
        }
        ReleaseLock();
    }

    private void OnDestroy()
    {
        if (canvasObject != null)
        {
            Destroy(canvasObject);
        }
    }

    private void Update()
    {
        if (!isOpen)
        {
            return;
        }

        if (nextMark != null)
        {
            // 다음 입력을 기다리는 ▼ 깜빡임.
            nextMark.enabled = !writer.IsTyping && Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
        }

        // 대화를 연 E 입력과 같은 프레임에는 닫지 않는다.
        if (Time.frameCount == openedFrame)
        {
            return;
        }

        if (KeyboardBindings.Pressed(KeyboardAction.Interact) || KeyboardBindings.Pressed(KeyboardAction.Jump))
        {
            if (writer.IsTyping)
            {
                writer.Complete();
                if (panel != null) panel.SetReady(true);
                return;
            }
            HideLine();
            if (dialogueCamera != null && dialogueCamera.isActiveAndEnabled)
            {
                dialogueCamera.BeginDialogueReturn();
                cameraRoutine = StartCoroutine(FinishAfterCameraReturn());
            }
            else
            {
                FinishClose();
            }
            return;
        }
        writer.Tick(Time.unscaledDeltaTime);
        if (panel != null) panel.SetReady(!writer.IsTyping);
    }

    private void HandleInteracted(TownInteractable _)
    {
        // 닫은 E 입력으로 같은 프레임에 다시 열리지 않게 한다(TownInteractor와의 Update 순서와 무관하게).
        if (isOpen || cameraRoutine != null || Time.frameCount == closedFrame)
        {
            return;
        }

        if (onlyAtNight && !IsNight)
        {
            return;
        }

        string line = PickLine();
        if (string.IsNullOrEmpty(line))
        {
            return;
        }

        EnsureUi();
        holdsLock = true;
        TownInputLock.Lock();
        Camera main = Camera.main;
        if (dialogueCameraPoint != null && main != null &&
            main.TryGetComponent(out dialogueCamera) && dialogueCamera.isActiveAndEnabled)
        {
            cameraBeforeTalk = new Pose(main.transform.position, main.transform.rotation);
            cameraRoutine = StartCoroutine(MoveIntoDialogue(line));
            return;
        }

        dialogueCamera = null;
        ShowLine(line);
    }

    private IEnumerator MoveIntoDialogue(string line)
    {
        Transform cameraTransform = dialogueCamera.transform;
        yield return null;
        for (float elapsed = 0f; elapsed < CameraMoveSeconds; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / CameraMoveSeconds);
            cameraTransform.SetPositionAndRotation(
                Vector3.Lerp(cameraBeforeTalk.position, dialogueCameraPoint.position, t),
                Quaternion.Slerp(cameraBeforeTalk.rotation, dialogueCameraPoint.rotation, t));
            yield return null;
        }
        cameraTransform.SetPositionAndRotation(dialogueCameraPoint.position, dialogueCameraPoint.rotation);
        cameraRoutine = null;
        ShowLine(line);
    }

    private void ShowLine(string line)
    {
        if (panel != null)
        {
            canvasObject.SetActive(true);
            panel.Present(speakerName, line, string.IsNullOrWhiteSpace(speakerName));
            writer.Begin(line, text => panel.Body.text = text);
        }
        else
        {
            writer.Begin(line, text => bodyText.text = text);
            nextMark.enabled = false;
            canvasObject.SetActive(true);
        }
        isOpen = true;
        openedFrame = Time.frameCount;
    }

    private void HideLine()
    {
        isOpen = false;
        closedFrame = Time.frameCount;
        if (canvasObject != null)
        {
            canvasObject.SetActive(false);
        }
    }

    private IEnumerator FinishAfterCameraReturn()
    {
        while (dialogueCamera != null && dialogueCamera.IsReturningFromDialogue)
        {
            yield return null;
        }
        cameraRoutine = null;
        FinishClose();
    }

    private void FinishClose()
    {
        dialogueCamera = null;
        ReleaseLock();
        TownPlayerTemp.BlockJump(jumpBlockAfterClose);
        Closed?.Invoke(this);
    }

    private void ReleaseLock()
    {
        if (holdsLock)
        {
            holdsLock = false;
            TownInputLock.Unlock();
        }
    }

    private static bool IsNight => GameManager.Instance != null && GameManager.Instance.CurrentPhase == DayPhase.EveningSort;

    private string PickLine()
    {
        if (lines == null || lines.Length == 0)
        {
            return string.Empty;
        }

        // 대사 연출용 무작위.
        return lines[UnityEngine.Random.Range(0, lines.Length)] ?? string.Empty;
    }

    private void EnsureUi()
    {
        if (canvasObject != null)
        {
            return;
        }

        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        canvasObject = new GameObject("RentTalkCanvas_TEMP", typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        if (onlyAtNight)
        {
            panel = DialoguePanel.Create(canvasObject.transform);
            canvasObject.SetActive(false);
            return;
        }

        if (!string.IsNullOrEmpty(speakerName))
        {
            BuildSpeakerBubble();
            canvasObject.SetActive(false);
            return;
        }

        // 바깥 흰 테두리 → 안쪽 검정 박스.
        RectTransform frame = CreateImage("Frame", canvasObject.transform, Color.white);
        frame.anchorMin = new Vector2(0f, 0f);
        frame.anchorMax = new Vector2(1f, 0f);
        frame.pivot = new Vector2(0.5f, 0f);
        frame.offsetMin = new Vector2(40f, 30f);
        frame.offsetMax = new Vector2(-40f, 30f + boxHeight);

        RectTransform box = CreateImage("Box", frame, new Color(0.05f, 0.05f, 0.05f, 0.95f));
        Stretch(box, 6f);

        bodyText = CreateText("Text", box, fontSize, TextAnchor.UpperLeft);
        Stretch((RectTransform)bodyText.transform, 0f);
        RectTransform bodyRect = (RectTransform)bodyText.transform;
        bodyRect.offsetMin = new Vector2(48f, 36f);
        bodyRect.offsetMax = new Vector2(-48f, -32f);
        bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        bodyText.lineSpacing = 1.2f;

        nextMark = CreateText("Next", box, Mathf.RoundToInt(fontSize * 0.6f), TextAnchor.LowerRight);
        nextMark.text = "▼";
        RectTransform markRect = (RectTransform)nextMark.transform;
        markRect.anchorMin = markRect.anchorMax = markRect.pivot = new Vector2(1f, 0f);
        markRect.sizeDelta = new Vector2(60f, 60f);
        markRect.anchoredPosition = new Vector2(-28f, 18f);

        canvasObject.SetActive(false);
    }

    private void BuildSpeakerBubble()
    {
        // Match ShopStyles.uss (#speech, #line and .speaker) at the town dialogue anchor.
        var style = GamePanelStyle.Current;
        font = style.Body;
        var bubble = CreateImage("Speech", canvasObject.transform, GamePanelStyle.Cream);
        bubble.anchorMin = new Vector2(0.2f, 0f);
        bubble.anchorMax = new Vector2(0.8f, 0f);
        bubble.pivot = new Vector2(0.5f, 0f);
        bubble.anchoredPosition = new Vector2(0f, 50f);
        bubble.sizeDelta = new Vector2(0f, 172f);
        var surface = bubble.GetComponent<Image>();
        style.Paint(surface, GamePanelStyle.Cream);
        surface.pixelsPerUnitMultiplier = 24f / 56f;

        bodyText = CreateText("Text", bubble, 24, TextAnchor.MiddleCenter);
        bodyText.color = GamePanelStyle.Ink;
        bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        Stretch(bodyText.rectTransform, 22f);

        Color badgeColor = new Color32(119, 81, 61, 255);
        var badge = CreateImage("Speaker", bubble, badgeColor);
        var badgeImage = badge.GetComponent<Image>();
        style.Paint(badgeImage, badgeColor);
        badgeImage.pixelsPerUnitMultiplier = 24f / 28f;
        badge.anchorMin = badge.anchorMax = Vector2.up;
        badge.sizeDelta = new Vector2(134f, 46f);
        badge.anchoredPosition = new Vector2(49f, -19f);
        badge.localRotation = Quaternion.Euler(0f, 0f, 9.74f);
        var name = CreateText("Name", badge, 28, TextAnchor.MiddleCenter);
        name.text = speakerName;
        Stretch(name.rectTransform, 0f);

        nextMark = CreateText("Next", bubble, 16, TextAnchor.MiddleCenter);
        nextMark.text = "▼";
        nextMark.color = badgeColor;
        var mark = nextMark.rectTransform;
        mark.anchorMin = mark.anchorMax = new Vector2(1f, 0f);
        mark.sizeDelta = new Vector2(26f, 24f);
        mark.anchoredPosition = new Vector2(-39f, 26f);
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

    private Text CreateText(string name, Transform parent, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = Color.white;
        text.alignment = anchor;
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
