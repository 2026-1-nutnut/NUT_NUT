using System;
using UnityEngine;
using UnityEngine.UI;

// TEMP: 청설모(InteractPoint_Talk)와 대화하면 대사 중 하나를 무작위로 골라 화면 아래 대화창에 띄운다.
// 대화 중에는 TownInputLock을 걸어 이동과 상호작용 안내를 막고, 상호작용 또는 점프 키로 닫는다.
// 월세 기능이 생기기 전까지 쓰는 임시 대사 표시이며, 대화창 UI는 실행 시 직접 만든다.
// 플레이어가 E/Space로 대사를 닫으면 Closed가 발생한다(예: 청설모 대화가 끝나면 RenovationController가 개조 화면을 연다).
// onlyAtNight를 켜면 밤(EveningSort)에만 대사를 띄운다(예: 밤에 이정표에 말을 걸면 피곤하다는 대사).
[RequireComponent(typeof(TownInteractable))]
public class RentTalk_TEMP : MonoBehaviour
{
    [Tooltip("대화할 때 이 중 하나를 무작위로 보여준다.")]
    [SerializeField] private string[] lines =
    {
        "왔어? 월세는 잊지 않았지?",
        "이 나무에 사는 건 내 덕이야. 알지?"
    };
    [Tooltip("대화가 끝난 뒤 점프를 막는 시간(초). Space로 닫자마자 점프하지 않게 한다.")]
    [SerializeField, Min(0f)] private float jumpBlockAfterClose = 0.5f;
    [Tooltip("켜면 밤(GameManager 단계 EveningSort)에만 대사를 띄운다. 낮에는 아무것도 하지 않는다.")]
    [SerializeField] private bool onlyAtNight;

    [SerializeField] private string speakerName;
    private TownInteractable interactable;
    private GameObject canvasObject;
    private DialoguePanel panel;
    private readonly DialogueTypewriter writer = new DialogueTypewriter();
    private bool isOpen;
    private bool holdsLock;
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
        Close();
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
                panel.SetReady(true);
                return;
            }
            Close();
            Closed?.Invoke(this);
            return;
        }
        writer.Tick(Time.unscaledDeltaTime);
        panel.SetReady(!writer.IsTyping);
    }

    private void HandleInteracted(TownInteractable _)
    {
        // 닫은 E 입력으로 같은 프레임에 다시 열리지 않게 한다(TownInteractor와의 Update 순서와 무관하게).
        if (isOpen || Time.frameCount == closedFrame)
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
        canvasObject.SetActive(true);
        panel.Present(speakerName, line, string.IsNullOrWhiteSpace(speakerName));
        writer.Begin(line, text => panel.Body.text = text);
        isOpen = true;
        openedFrame = Time.frameCount;

        if (!holdsLock)
        {
            holdsLock = true;
            TownInputLock.Lock();
        }
    }

    private void Close()
    {
        if (!isOpen)
        {
            return;
        }

        isOpen = false;
        closedFrame = Time.frameCount;
        if (canvasObject != null)
        {
            canvasObject.SetActive(false);
        }

        if (holdsLock)
        {
            holdsLock = false;
            TownInputLock.Unlock();
        }

        TownPlayerTemp.BlockJump(jumpBlockAfterClose);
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

        canvasObject = new GameObject("RentTalkCanvas_TEMP", typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        panel = DialoguePanel.Create(canvasObject.transform);
        canvasObject.SetActive(false);
    }
}
