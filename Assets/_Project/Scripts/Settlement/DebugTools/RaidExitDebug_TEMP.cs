using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// TEMP(개발용 임시 코드): 약탈 씬에서 탈출 지점 없이 "약탈 완료"를 확인하는 디버그 입력.
// 작은 버튼(왼쪽 아래)과 F2 키로 GameManager.Instance.EndRaid(RaidEndReason.Extracted)를 부른다.
// 진짜 탈출 지점은 재웅 W3-10에서 만든다. 그때 이 오브젝트(RaidExitDebug_TEMP)를 지운다.
// GameManager가 없거나 약탈 단계가 아니면(EndRaid가 false) 경고 로그만 남기고 아무 일도 없다.
// 버튼은 자기 캔버스를 코드로 만든다(씬의 다른 캔버스·EventSystem은 건드리지 않는다).
public class RaidExitDebug_TEMP : MonoBehaviour
{
    [SerializeField] private Key exitKey = Key.F2;
    [SerializeField] private string buttonText = "약탈 완료 (F2)";
    [SerializeField] private Vector2 buttonSize = new Vector2(190f, 44f);

    private void Awake()
    {
        // 릴리스 빌드에서는 쓰지 않는다.
        if (!Debug.isDebugBuild && !Application.isEditor)
        {
            enabled = false;
            return;
        }

        BuildButton();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard[exitKey].wasPressedThisFrame && KeyboardBindings.AllowsDebugShortcut(exitKey))
        {
            ExitRaid();
        }
    }

    public void ExitRaid()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("[RaidExitDebug_TEMP] GameManager.Instance가 없어 약탈을 끝낼 수 없습니다.", this);
            return;
        }

        if (!manager.EndRaid(RaidEndReason.Extracted))
        {
            Debug.LogWarning($"[RaidExitDebug_TEMP] 약탈 단계가 아니라 끝낼 수 없습니다(현재 {manager.CurrentPhase}).", this);
        }
    }

    private void BuildButton()
    {
        var canvasObject = new GameObject("RaidExitDebugCanvas_TEMP", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvasObject.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        var buttonObject = new GameObject("ExitButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.layer = canvasObject.layer;
        var rect = (RectTransform)buttonObject.transform;
        rect.SetParent(canvasObject.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(16f, 16f);
        rect.sizeDelta = buttonSize;
        var image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.35f, 0.3f, 0.25f, 0.9f);
        buttonObject.GetComponent<Button>().onClick.AddListener(ExitRaid);

        var labelObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
        labelObject.layer = canvasObject.layer;
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        var label = labelObject.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = buttonText;
        label.fontSize = 20;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        label.raycastTarget = false;
    }
}
