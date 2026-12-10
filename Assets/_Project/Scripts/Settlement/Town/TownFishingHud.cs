using UnityEngine;
using UnityEngine.UI;

// Fishing uses the village's paper labels and the actual inventory illustration at landing.
public sealed class TownFishingHud : MonoBehaviour
{
    private static readonly Color Moss = new Color32(156, 185, 131, 255);
    private static readonly Color Warning = new Color32(244, 175, 134, 255);
    private static readonly Color Track = new Color32(45, 33, 29, 255);
    private const float Span = 276f;
    private GameObject canvas;
    private Image panel, distance, needle, safeBand, icon;
    private Text title, hint, cancel, tensionLabel;
    private RectTransform meters;
    private float low, high, reveal;

    internal void Show(string message, string instruction, bool reeling)
    {
        if (canvas == null) Build();
        canvas.SetActive(true);
        bool result = string.IsNullOrEmpty(instruction);
        title.text = message;
        title.rectTransform.anchoredPosition = new Vector2(20,-12);
        title.rectTransform.sizeDelta = new Vector2(result ? 392 : 264,38);
        title.color = GamePanelStyle.Cream;
        hint.text = result ? "잠시 후 강가로 돌아갑니다" : instruction;
        hint.rectTransform.anchoredPosition = new Vector2(20,-52);
        hint.rectTransform.sizeDelta = new Vector2(392,48);
        cancel.text = result ? string.Empty : TownFishing.CancelKey + "  취소";
        icon.gameObject.SetActive(false);
        meters.gameObject.SetActive(reeling && !result);
        panel.rectTransform.sizeDelta = new Vector2(432, reeling && !result ? 164 : 108);
        reveal = 0f;
    }

    internal void Hide()
    {
        if (canvas != null) canvas.SetActive(false);
    }

    internal void Meters(float progress, float tension)
    {
        distance.rectTransform.sizeDelta = new Vector2(Span * Mathf.Clamp01(progress), 8);
        needle.rectTransform.anchoredPosition = new Vector2(Span * (Mathf.Clamp01(tension) - .5f), 0);
        bool strained = tension > high;
        needle.color = strained ? Warning : GamePanelStyle.Cream;
        tensionLabel.text = strained ? "장력 높음" : tension < low ? "장력 낮음" : "장력 적정";
        tensionLabel.color = strained ? Warning : GamePanelStyle.Cream;
    }

    internal void SetTensionBand(float minimum, float maximum)
    {
        low = minimum;
        high = maximum;
        safeBand.rectTransform.anchoredPosition = new Vector2(((low + high) * .5f - .5f) * Span,0);
        safeBand.rectTransform.sizeDelta = new Vector2((high-low) * Span,12);
    }

    internal void Result(bool success, Sprite sprite)
    {
        if (!success) return;
        hint.text = "가방에 담음";
        if (sprite == null) return;
        icon.sprite = sprite;
        icon.gameObject.SetActive(true);
        title.rectTransform.anchoredPosition = new Vector2(112,-18);
        title.rectTransform.sizeDelta = new Vector2(300,40);
        hint.rectTransform.anchoredPosition = new Vector2(112,-60);
        hint.rectTransform.sizeDelta = new Vector2(300,32);
        reveal = .22f;
        icon.rectTransform.localScale = Vector3.one * .88f;
    }

    internal void AdvanceResult(float dt)
    {
        if (reveal <= 0f) return;
        reveal = Mathf.Max(0f, reveal-dt);
        icon.rectTransform.localScale = Vector3.one * (1f - .12f * Mathf.Pow(reveal / .22f, 2f));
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
        scaler.referenceResolution = new Vector2(1280,720);
        scaler.matchWidthOrHeight = .5f;

        panel = Box(canvas.transform,"Fishing panel",432,164,GamePanelStyle.Walnut);
        var rect = panel.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(24,24);
        GamePanelStyle.Current.Paint(panel,GamePanelStyle.Walnut);
        panel.pixelsPerUnitMultiplier = 2f;
        title = Label(rect,"Status",20,12,264,38,22);
        title.font = GamePanelStyle.Current.Body;
        cancel = Label(rect,"Cancel",280,12,132,38,15);
        cancel.color = GamePanelStyle.Tan;
        cancel.alignment = TextAnchor.MiddleRight;
        hint = Label(rect,"Controls",20,52,392,48,17);
        hint.alignment = TextAnchor.UpperLeft;
        hint.color = GamePanelStyle.Tan;

        meters = new GameObject("Reel meters",typeof(RectTransform)).GetComponent<RectTransform>();
        meters.SetParent(rect,false);
        Place(meters,20,90,392,64);
        var rule = Box(meters,"Rule",392,1,GamePanelStyle.Leather);
        Place(rule.rectTransform,0,0,392,1);
        Label(meters,"감은 줄",0,8,100,24,16);
        tensionLabel = Label(meters,"장력",0,36,100,24,16);
        var line = Box(meters,"Line track",Span,8,Track);
        Place(line.rectTransform,116,16,Span,8);
        distance = Box(line.transform,"Line progress",0,8,GamePanelStyle.Tan);
        distance.rectTransform.anchorMin = distance.rectTransform.anchorMax = distance.rectTransform.pivot = new Vector2(0,.5f);
        var gauge = Box(meters,"Tension track",Span,12,Track);
        Place(gauge.rectTransform,116,42,Span,12);
        safeBand = Box(gauge.transform,"적정 장력",0,12,Moss);
        SetTensionBand(TownFishing.GoodTensionMin,TownFishing.GoodTensionMax);
        var scale = new GameObject("Scale marks",typeof(RectTransform),typeof(CanvasRenderer),typeof(TownFishingHudEffects));
        scale.transform.SetParent(gauge.transform,false);
        var scaleRect = (RectTransform)scale.transform;
        scaleRect.anchorMin = Vector2.zero;
        scaleRect.anchorMax = Vector2.one;
        scaleRect.offsetMin = scaleRect.offsetMax = Vector2.zero;
        scale.GetComponent<TownFishingHudEffects>().raycastTarget = false;
        needle = Box(gauge.transform,"Tension needle",4,22,GamePanelStyle.Cream);

        icon = Box(rect,"Catch",80,80,Color.white);
        Place(icon.rectTransform,16,14,80,80);
        icon.preserveAspect = true;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x,-y);
        rect.sizeDelta = new Vector2(width,height);
    }

    private static Text Label(RectTransform parent,string name,float x,float y,float w,float h,int size)
    {
        var label = new GameObject(name,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent,false);
        Place(label.rectTransform,x,y,w,h);
        label.font = DialoguePanel.ReadingFont;
        label.fontSize = size;
        label.color = GamePanelStyle.Cream;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        label.text = name;
        return label;
    }

    private static Image Box(Transform parent,string name,float width,float height,Color color)
    {
        var image = new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent,false);
        image.rectTransform.sizeDelta = new Vector2(width,height);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
