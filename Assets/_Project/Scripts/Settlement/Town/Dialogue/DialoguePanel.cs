using UnityEngine;
using UnityEngine.UI;

// Shared reading surface for conversations and the player's private thoughts.
internal sealed class DialoguePanel : MonoBehaviour
{
    internal RectTransform Frame { get; private set; }
    internal Text Body { get; private set; }
    internal static Font ReadingFont => Resources.Load<Font>("Paperlogy-5Medium") ??
        Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    private Image surface;
    private Image rule;
    private Text speaker;
    private Text advance;
    private Image portraitFrame;
    private RawImage portrait;
    private Canvas canvas;
    private InventoryToggle inventory;
    private string fullLine = string.Empty;
    private bool thought;

    internal static DialoguePanel Create(Transform parent)
    {
        var layer = new GameObject("Dialogue Layout", typeof(RectTransform)).GetComponent<RectTransform>();
        layer.SetParent(parent, false);
        Inset(layer, 0, 0, 0, 0);
        var panel = layer.gameObject.AddComponent<DialoguePanel>();
        panel.Build();
        return panel;
    }

    private void Build()
    {
        canvas = GetComponentInParent<Canvas>();
        Frame = ChildRect("Dialogue", transform);
        Frame.anchorMin = Frame.anchorMax = Frame.pivot = new Vector2(.5f, 0f);
        surface = ChildRect("Paper", Frame).gameObject.AddComponent<Image>();
        Inset(surface.rectTransform, 0, 0, 0, 0);
        Paint(surface, GamePanelStyle.Cream);
        surface.raycastTarget = false;

        portraitFrame = ChildRect("Portrait", surface.transform).gameObject.AddComponent<Image>();
        Paint(portraitFrame, GamePanelStyle.Tan);
        portraitFrame.raycastTarget = false;
        var tile = portraitFrame.rectTransform;
        tile.anchorMin = tile.anchorMax = tile.pivot = new Vector2(0f, .5f);
        tile.anchoredPosition = new Vector2(16f, 0f);
        tile.sizeDelta = new Vector2(104f, 104f);
        tile.gameObject.AddComponent<Mask>();
        portrait = ChildRect("Character", tile).gameObject.AddComponent<RawImage>();
        portrait.texture = Resources.Load<Texture2D>("TownDialoguePortraits");
        portrait.raycastTarget = false;
        Inset(portrait.rectTransform, 0f, 0f, 0f, 0f);

        speaker = Header(surface.transform);
        speaker.rectTransform.offsetMax = new Vector2(-216f, -16f);
        advance = Label("Advance", surface.transform, ReadingFont, 20);
        advance.alignment = TextAnchor.MiddleRight;
        advance.rectTransform.anchorMin = advance.rectTransform.anchorMax = advance.rectTransform.pivot = Vector2.one;
        advance.rectTransform.anchoredPosition = new Vector2(-28f, -16f);
        advance.rectTransform.sizeDelta = new Vector2(256f, 32f);

        rule = ChildRect("Rule", surface.transform).gameObject.AddComponent<Image>();
        rule.raycastTarget = false;
        var line = rule.rectTransform;
        line.anchorMin = Vector2.up;
        line.anchorMax = Vector2.one;
        line.pivot = Vector2.up;
        line.offsetMin = new Vector2(28f, -57f);
        line.offsetMax = new Vector2(-28f, -56f);

        Body = Label("Text", surface.transform, ReadingFont, 32);
        Body.lineSpacing = 1.25f;
        Body.alignment = TextAnchor.MiddleLeft;
        Inset(Body.rectTransform, 28f, 68f, 28f, 20f);
        surface.gameObject.SetActive(false);
        Resize();
    }

    internal void Present(string name, string line, bool isThought)
    {
        if (inventory == null) inventory = FindFirstObjectByType<InventoryToggle>();
        thought = isThought;
        fullLine = line ?? string.Empty;
        int tile = name switch { "청설모" => 0, "비버" => 1, "다람쥐" => 2, _ => -1 };
        bool hasPortrait = !thought && tile >= 0 && portrait.texture != null;
        portraitFrame.gameObject.SetActive(hasPortrait);
        if (hasPortrait)
        {
            float inset = .5f / portrait.texture.width;
            portrait.uvRect = new Rect(tile * .25f + inset, 0f, .25f - 2f * inset, 1f);
        }
        float left = hasPortrait ? 144f : 28f;
        speaker.rectTransform.offsetMin = new Vector2(left, -48f);
        rule.rectTransform.offsetMin = new Vector2(left, -57f);
        Body.rectTransform.offsetMin = new Vector2(left, 20f);
        speaker.text = thought ? (string.IsNullOrWhiteSpace(name) ? "혼잣말" : name + "의 혼잣말") : name;
        speaker.color = thought ? GamePanelStyle.Tan : GamePanelStyle.Leather;
        Body.color = thought ? GamePanelStyle.Cream : GamePanelStyle.Ink;
        advance.text = KeyboardBindings.Current.Label(KeyboardAction.Interact) + "  계속";
        advance.color = speaker.color;
        advance.enabled = false;
        surface.color = thought ? GamePanelStyle.Walnut : GamePanelStyle.Cream;
        rule.color = thought ? GamePanelStyle.Leather : GamePanelStyle.Tan;
        surface.gameObject.SetActive(true);
        Resize();
    }

    internal void SetReady(bool ready) => advance.enabled = ready;
    internal void Hide() => surface.gameObject.SetActive(false);

    private void OnRectTransformDimensionsChange()
    {
        if (Body != null) Resize();
    }

    private void Resize()
    {
        float hudHeight = inventory != null && canvas.scaleFactor > 0f
            ? inventory.QuickBarClearance / canvas.scaleFactor : 0f;
        Frame.anchoredPosition = new Vector2(0f, Mathf.Max(64f, hudHeight + 12f));
        float available = ((RectTransform)transform).rect.width;
        float width = Mathf.Clamp(available - 64f, 64f, thought ? 832f : 1056f);
        float textWidth = width - Body.rectTransform.offsetMin.x + Body.rectTransform.offsetMax.x;
        var settings = Body.GetGenerationSettings(new Vector2(Mathf.Max(1f, textWidth), 0f));
        float textHeight = Body.cachedTextGeneratorForLayout.GetPreferredHeight(fullLine, settings) / Body.pixelsPerUnit;
        // Reserve the complete line before typing starts, including on a window resize.
        Frame.sizeDelta = new Vector2(width, 88f + Mathf.Max(48f, Mathf.Ceil(textHeight / 4f) * 4f));
    }

    internal static void Paint(Image image, Color color)
    {
        if (GamePanelStyle.Current != null) GamePanelStyle.Current.Paint(image, color);
        else image.color = color;
        image.pixelsPerUnitMultiplier = 2f;
    }

    internal static Text Header(Transform parent)
    {
        var label = Label("Speaker", parent, GamePanelStyle.Current != null ? GamePanelStyle.Current.Body : ReadingFont, 24);
        var rect = label.rectTransform;
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(28f, -48f);
        rect.offsetMax = new Vector2(-28f, -16f);
        label.color = GamePanelStyle.Leather;
        return label;
    }

    private static RectTransform ChildRect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static Text Label(string name, Transform parent, Font font, int size)
    {
        var label = ChildRect(name, parent).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleLeft;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.raycastTarget = false;
        return label;
    }

    internal static void Inset(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }
}
