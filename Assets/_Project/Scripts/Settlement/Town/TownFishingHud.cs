using UnityEngine;
using UnityEngine.UI;

// Interface refinement follows unslop by Damir Sokolovsky (heydamir), CC BY 4.0.
public sealed class TownFishingHud : MonoBehaviour
{
    private static readonly Color Moss = new Color32(132, 160, 106, 255);
    private static readonly Color Danger = new Color32(208, 121, 91, 255);
    private static readonly Color Track = new Color32(44, 33, 29, 255);
    private GameObject canvas;
    private Image panel, distance, tensionNeedle;
    private Text title, hint, cancel;
    private RectTransform meters;

    internal void Show(string message, string instruction, bool reeling)
    {
        if (canvas == null) Build();
        canvas.SetActive(true);
        title.text = message;
        bool result = instruction.Length == 0;
        title.rectTransform.sizeDelta = new Vector2(result ? 392 : 288, 28);
        title.rectTransform.anchoredPosition = new Vector2(result ? 0 : -52,-24);
        hint.text = result ? "잠시 후 강가로 돌아갑니다" : instruction;
        cancel.text = result ? "" : TownFishing.CancelKey + "  취소";
        meters.gameObject.SetActive(reeling);
        panel.rectTransform.sizeDelta = new Vector2(424, reeling ? 136 : 76);
    }

    internal void Hide()
    {
        if (canvas != null) canvas.SetActive(false);
    }

    internal void Meters(float progress, float tension)
    {
        distance.rectTransform.sizeDelta = new Vector2(280f * progress, 8);
        tensionNeedle.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-138, 138, tension), 0);
        tensionNeedle.color = tension > TownFishing.GoodTensionMax ? Danger : GamePanelStyle.Cream;
    }

    private void Build()
    {
        canvas = new GameObject("낚시", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvas.transform.SetParent(transform, false);
        var overlay = canvas.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 17;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .5f;

        panel = Box(canvas.transform, "Fishing panel", new Vector2(0,-24), new Vector2(424,136), GamePanelStyle.Walnut);
        var rect = panel.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
        rect.pivot = new Vector2(.5f, 1);
        rect.anchoredPosition = new Vector2(0,-24);
        GamePanelStyle.Current.Paint(panel, GamePanelStyle.Walnut);

        title = Label(rect, "Status", new Vector2(-52,-24), new Vector2(288,28), 22, GamePanelStyle.Cream);
        title.font = GamePanelStyle.Current.Heading;
        cancel = Label(rect, "Cancel", new Vector2(140,-24), new Vector2(112,24), 14, GamePanelStyle.Tan);
        cancel.alignment = TextAnchor.MiddleRight;
        hint = Label(rect, "Controls", new Vector2(0,-52), new Vector2(392,24), 16, GamePanelStyle.Tan);
        meters = new GameObject("Reel meters", typeof(RectTransform)).GetComponent<RectTransform>();
        meters.SetParent(rect,false);
        meters.anchorMin = meters.anchorMax = new Vector2(.5f,1);
        meters.sizeDelta = new Vector2(392,52);
        meters.anchoredPosition = new Vector2(0,-100);
        Box(meters, "Divider", new Vector2(0,24), new Vector2(392,1), GamePanelStyle.Leather);

        Label(meters, "감은 줄", new Vector2(-156,10), new Vector2(80,20), 16, GamePanelStyle.Cream);
        var line = Box(meters, "Line track", new Vector2(48,10), new Vector2(280,8), Track);
        distance = Box(line.transform, "Line progress", Vector2.zero, new Vector2(280,8), GamePanelStyle.Tan);
        distance.rectTransform.anchorMin = distance.rectTransform.anchorMax = new Vector2(0,.5f);
        distance.rectTransform.pivot = new Vector2(0,.5f);
        distance.rectTransform.anchoredPosition = Vector2.zero;

        Label(meters, "장력", new Vector2(-156,-12), new Vector2(80,20), 16, GamePanelStyle.Cream);
        var track = Box(meters, "Tension track", new Vector2(48,-12), new Vector2(280,12), Track);
        float low = TownFishing.GoodTensionMin, high = TownFishing.GoodTensionMax;
        Box(track.transform,"적정 장력", new Vector2(((low+high)*.5f-.5f)*280f,0),
            new Vector2((high-low)*280f,12), Moss);
        tensionNeedle = Box(track.transform, "Tension needle", Vector2.zero, new Vector2(4,20), GamePanelStyle.Cream);
    }

    private static Text Label(RectTransform parent, string text, Vector2 position, Vector2 size, int pixels, Color color)
    {
        var label = new GameObject(text, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent,false);
        if (parent == parent.GetComponentInParent<Canvas>().transform) { }
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, parent.pivot.y);
        label.rectTransform.sizeDelta = size;
        label.rectTransform.anchoredPosition = position;
        label.font = GamePanelStyle.Current.Body;
        label.fontSize = pixels;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = color;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    private static Image Box(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var box = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        box.transform.SetParent(parent,false);
        box.rectTransform.sizeDelta = size;
        box.rectTransform.anchoredPosition = position;
        box.color = color;
        box.raycastTarget = false;
        return box;
    }
}
