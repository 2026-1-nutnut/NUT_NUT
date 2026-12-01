using UnityEngine;
using UnityEngine.UI;

// Presentation of the target chosen by TownInteractor.
public class TownPromptHud_TEMP : MonoBehaviour
{
    [SerializeField] private TownInteractor interactor;
    [SerializeField, Min(8)] private int fontSize = 22;
    private InventoryToggle inventory;
    private GameObject hud;
    private RectTransform card;
    private Text key;
    private Text targetName;

    private void LateUpdate()
    {
        var target = interactor != null ? interactor.Current : null;
        if (target == null)
        {
            if (hud != null) hud.SetActive(false);
            return;
        }
        if (hud == null) Build();
        hud.SetActive(true);
        if (inventory == null) inventory = FindFirstObjectByType<InventoryToggle>();
        // QuickBarClearance is measured in screen pixels, as is this overlay.
        float clearance = inventory != null ? inventory.QuickBarClearance : 0f;
        card.anchoredPosition = new Vector2(0f, Mathf.Max(36f, clearance + 16f));
        key.text = KeyboardBindings.Current.Label(KeyboardAction.Interact);
        targetName.text = target.Label;
        float keyWidth = Mathf.Max(42f, key.preferredWidth + 18f);
        float width = Mathf.Min(Screen.width - 16f, keyWidth + targetName.preferredWidth + 48f);
        card.sizeDelta = new Vector2(width, 56f);
        ((RectTransform)key.transform.parent).sizeDelta = new Vector2(keyWidth, 38f);
        targetName.rectTransform.offsetMin = new Vector2(keyWidth + 24f, 0f);
    }

    private void Build()
    {
        hud = new GameObject("Town Interaction Prompt", typeof(RectTransform), typeof(Canvas));
        hud.transform.SetParent(transform, false);
        var canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 11;
        var surface = new GameObject("Prompt", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        surface.transform.SetParent(hud.transform, false);
        surface.raycastTarget = false;
        GamePanelStyle.Current.Paint(surface, GamePanelStyle.Walnut);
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

    private void OnDisable()
    {
        if (hud != null) hud.SetActive(false);
    }
}
