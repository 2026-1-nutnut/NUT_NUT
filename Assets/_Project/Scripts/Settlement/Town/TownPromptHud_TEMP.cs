using UnityEngine;
using UnityEngine.UI;

// Presentation of the target chosen by TownInteractor.
public class TownPromptHud_TEMP : MonoBehaviour
{
    [SerializeField] private TownInteractor interactor;
    [SerializeField, Min(8)] private int fontSize = 22;
    private InventoryToggle inventory;
    private InteractionPrompt prompt;

    private void LateUpdate()
    {
        var target = interactor != null ? interactor.Current : null;
        if (target == null)
        {
            prompt?.Hide();
            return;
        }
        if (inventory == null) inventory = FindFirstObjectByType<InventoryToggle>();
        prompt ??= new InteractionPrompt(transform, fontSize);
        prompt.Show(target.Label, KeyboardAction.Interact, inventory != null ? inventory.QuickBarClearance : 0f);
    }

    private void OnDisable() => prompt?.Hide();
}

internal sealed class InteractionPrompt
{
    private readonly int fontSize;
    private GameObject hud;
    private RectTransform card;
    private Text key;
    private Text targetName;

    internal InteractionPrompt(Transform owner, int fontSize, UnityEngine.Events.UnityAction clicked = null)
    {
        this.fontSize = fontSize;
        hud = new GameObject("Interaction Prompt", typeof(RectTransform), typeof(Canvas));
        hud.transform.SetParent(owner, false);
        var canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 11;
        var surface = new GameObject("Prompt", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        surface.transform.SetParent(hud.transform, false);
        surface.raycastTarget = false;
        GamePanelStyle.Current.Paint(surface, GamePanelStyle.Walnut);
        if (clicked != null)
        {
            hud.AddComponent<GraphicRaycaster>();
            surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.onClick.AddListener(clicked);
        }
        card = surface.rectTransform;
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, 0f);

        var badge = new GameObject("Key Badge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        badge.transform.SetParent(card, false);
        GamePanelStyle.Current.Paint(badge, GamePanelStyle.Cream);
        badge.raycastTarget = false;
        badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = badge.rectTransform.pivot = new Vector2(0f,.5f);
        badge.rectTransform.anchoredPosition = new Vector2(9f,0f);
        key = Label("Key", badge.transform, GamePanelStyle.Ink);
        targetName = Label("Target", card, GamePanelStyle.Cream);
        targetName.alignment = TextAnchor.MiddleLeft;
        targetName.rectTransform.offsetMax = new Vector2(-12f,0f);
    }

    private Text Label(string label, Transform parent, Color color)
    {
        var text = new GameObject(label, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        text.font = GamePanelStyle.Current.Body;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    internal void Hide() => hud.SetActive(false);

    internal void Show(string caption, KeyboardAction action, float clearance)
    {
        hud.SetActive(true);
        card.anchoredPosition = new Vector2(0f, Mathf.Max(36f, clearance + 16f));
        key.text = KeyboardBindings.Current.Label(action);
        targetName.text = caption;
        float keyWidth = Mathf.Max(42f, key.preferredWidth + 18f);
        float width = Mathf.Min(Screen.width - 16f, keyWidth + targetName.preferredWidth + 48f);
        card.sizeDelta = new Vector2(width, 56f);
        ((RectTransform)key.transform.parent).sizeDelta = new Vector2(keyWidth, 38f);
        targetName.rectTransform.offsetMin = new Vector2(keyWidth + 24f, 0f);
    }

}
