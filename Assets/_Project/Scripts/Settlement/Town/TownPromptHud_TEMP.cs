using UnityEngine;

// TEMP: 선택된 지점의 상호작용 키와 이름을 화면 하단에 보여준다.
// 가장 단순한 OnGUI 방식이며, 이 컴포넌트를 꺼도 이동·카메라·상호작용은 그대로 동작한다.
// 기본 폰트에서 한글이 깨질 수 있어 라벨은 영문 기본값을 쓴다. 나중에 교체하거나 지운다.
public class TownPromptHud_TEMP : MonoBehaviour
{
    [SerializeField] private TownInteractor interactor;
    [SerializeField, Min(8)] private int fontSize = 22;

    private GUIStyle style;

    private void OnGUI()
    {
        if (interactor == null || interactor.Current == null)
        {
            return;
        }

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize
            };
        }

        const float width = 280f;
        const float height = 46f;
        var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - height - 40f, width, height);
        GUI.Box(rect, $"[{KeyboardBindings.Current.Label(KeyboardAction.Interact)}] {interactor.Current.Label}", style);
    }
}
