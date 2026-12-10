using UnityEngine;
using UnityEngine.UI;

public sealed class TownFishingHud : MonoBehaviour
{
    private GameObject canvas;
    private Text title, hint;
    private Image distance, strain;
    private GameObject meters;

    internal void Show(string message, string instruction, bool reeling)
    {
        if (canvas == null) Build();
        canvas.SetActive(true);
        title.text = message;
        hint.text = instruction.Length == 0 ? "잠시 후 강가로 돌아갑니다" : instruction + "     ·     " + TownFishing.CancelKey + " 취소";
        meters.SetActive(reeling);
    }

    internal void Hide()
    {
        if (canvas != null) canvas.SetActive(false);
    }

    internal void Meters(float progress, float tension)
    {
        distance.fillAmount = progress;
        strain.fillAmount = tension;
        strain.color = tension > TownFishing.GoodTensionMax ? new Color32(248,105,75,255) :
            tension < TownFishing.GoodTensionMin ? GamePanelStyle.Tan : new Color32(106,205,139,255);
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
        var card = Box(canvas.transform,"Fishing card",new Vector2(0,-62),new Vector2(460,86),GamePanelStyle.Walnut);
        card.rectTransform.anchorMin = card.rectTransform.anchorMax = new Vector2(.5f,1);
        title = Label(card.transform,"Catch",new Vector2(0,15),new Vector2(440,42),27);
        hint = Label(card.transform,"Controls",new Vector2(0,-21),new Vector2(444,29),16);
        var barCard = Box(card.transform,"Reel",new Vector2(0,-71),new Vector2(460,52),GamePanelStyle.Walnut);
        meters = barCard.gameObject;
        distance = Bar(barCard.transform,"감은 줄",11,new Color32(106,205,179,255));
        strain = Bar(barCard.transform,"장력",-11,GamePanelStyle.Tan);
        var track = strain.rectTransform.parent;
        float low = TownFishing.GoodTensionMin, high = TownFishing.GoodTensionMax;
        Box(track,"적정 장력", new Vector2(((low+high)*.5f-.5f)*335f,-6f),
            new Vector2((high-low)*335f,3f), new Color32(106,205,139,255));
    }

    private static Text Label(Transform parent,string text,Vector2 position,Vector2 size,int pixels)
    {
        var label = new GameObject(text,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent,false);
        label.rectTransform.sizeDelta = size;
        label.rectTransform.anchoredPosition = position;
        label.font = GamePanelStyle.Current.Body;
        label.fontSize = pixels;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = GamePanelStyle.Cream;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    private static Image Box(Transform parent,string name,Vector2 position,Vector2 size,Color color)
    {
        var box = new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        box.transform.SetParent(parent,false);
        box.rectTransform.sizeDelta = size;
        box.rectTransform.anchoredPosition = position;
        box.color = color;
        box.raycastTarget = false;
        return box;
    }

    private static Image Bar(Transform parent,string name,float y,Color color)
    {
        Label(parent,name,new Vector2(-172,y),new Vector2(72,22),15);
        var track = Box(parent,name,new Vector2(39,y),new Vector2(335,9),GamePanelStyle.Leather);
        var fill = Box(track.transform,"Fill",Vector2.zero,track.rectTransform.sizeDelta,color);
        fill.sprite = GamePanelStyle.Current.Surface;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        return fill;
    }

}
