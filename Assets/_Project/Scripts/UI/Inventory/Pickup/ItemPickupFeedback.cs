using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerInteractor))]
public sealed class ItemPickupFeedback : MonoBehaviour
{
    private static readonly Color Ink = new Color32(49, 57, 43, 255);
    private static readonly Color MutedInk = new Color32(94, 103, 83, 255);
    private static readonly Color RingBackground = new Color32(95, 78, 51, 255);
    private static readonly Color FailureInk = new Color32(153, 53, 36, 255);

    private PlayerInteractor interactor;
    private PickupTargetOutline targetOutline;
    private InventoryToggle inventoryToggle;
    private WorldItem outlinedTarget;
    private GameObject canvasObject;
    private RectTransform card;
    private Image progressRing;
    private Text progressText;
    private Text itemName;
    private Text itemDetails;
    private Text instruction;
    private Font font;
    private bool ownsFont;
    private bool compactPickup;
    private Texture2D ringTexture;
    private Texture2D circleTexture;
    private Texture2D cardTexture;
    private Sprite ringSprite;
    private Sprite circleSprite;
    private Sprite cardSprite;
    private ItemData statusItem;
    private string statusMessage;
    private float statusExpires;
    private bool statusFailed;

    public bool Visible => canvasObject != null && canvasObject.activeSelf;
    public float DisplayedProgress => progressRing != null ? progressRing.fillAmount : 0f;
    public Image RingImage => progressRing;

    private void OnEnable()
    {
        interactor = GetComponent<PlayerInteractor>();
        targetOutline = GetComponent<PickupTargetOutline>() ?? gameObject.AddComponent<PickupTargetOutline>();
        interactor.OnTargetChanged += TargetChanged;
        interactor.OnPickupProgress += ProgressChanged;
        interactor.OnPickedUp += PickedUp;
        interactor.OnPickupFailed += PickupFailed;
        BuildHud();
        Refresh();
    }

    private void LateUpdate() => Refresh();

    private void OnDisable()
    {
        if (interactor != null)
        {
            interactor.OnTargetChanged -= TargetChanged;
            interactor.OnPickupProgress -= ProgressChanged;
            interactor.OnPickedUp -= PickedUp;
            interactor.OnPickupFailed -= PickupFailed;
        }
        ClearOutline();
        statusItem = null;
        statusMessage = null;
        DestroyHud();
    }

    private void TargetChanged(WorldItem target)
    {
        if (target != null && target.Item != statusItem) statusMessage = null;
        Refresh();
    }

    private void ProgressChanged(float progress)
    {
        if (progress > 0f) statusMessage = null;
        Refresh();
    }

    private void PickedUp(ItemData item)
    {
        statusItem = item;
        statusMessage = "가방에 담았어요";
        statusFailed = false;
        statusExpires = Time.unscaledTime + 1.1f;
        Refresh();
    }

    private void PickupFailed(ItemData item, string reason)
    {
        statusItem = item;
        statusMessage = InventoryProvider.Current == null ||
            (!string.IsNullOrEmpty(reason) && reason.Contains("No inventory"))
            ? "인벤토리가 연결되지 않았어요"
            : "가방에 빈 공간이 부족해요";
        statusFailed = true;
        statusExpires = Time.unscaledTime + 2.2f;
        Refresh();
    }

    private void Refresh()
    {
        if (canvasObject == null || interactor == null) return;
        if (inventoryToggle == null)
            inventoryToggle = FindFirstObjectByType<InventoryToggle>();
        bool blocked = !interactor.isActiveAndEnabled ||
            (inventoryToggle != null && inventoryToggle.IsVisible);
        WorldItem target = blocked ? null : interactor.Target;
        if (target != null && (!target.isActiveAndEnabled || target.Item == null)) target = null;
        if (!blocked && target == null) target = InteriorMusicPlayer.FindNearby(interactor)?.Item;
        UpdateOutline(target);
        bool hasStatus = !compactPickup && !blocked && !string.IsNullOrEmpty(statusMessage) && Time.unscaledTime < statusExpires;
        ItemData item = target != null ? target.Item : hasStatus ? statusItem : null;
        bool visible = !blocked && item != null;
        canvasObject.SetActive(visible);
        if (!visible)
        {
            progressRing.fillAmount = 0f;
            return;
        }

        card.sizeDelta = compactPickup
            ? new Vector2(Mathf.Min(376f, Screen.width - 24f), 80f)
            : new Vector2(Mathf.Min(456f, Mathf.Max(260f, Screen.width - 32f)), 112f);
        float quickBarClearance = inventoryToggle != null ? inventoryToggle.QuickBarClearance : 0f;
        card.anchoredPosition = new Vector2(0f, Mathf.Max(36f, quickBarClearance + 10f));
        bool picking = interactor.IsPicking && target != null;
        float progress = picking ? Mathf.Clamp01(interactor.Progress) : 0f;
        progressRing.fillAmount = progress;
        var keys = KeyboardBindings.Current;
        string key = keys.ShortLabel(KeyboardAction.Interact);
        itemName.text = string.IsNullOrWhiteSpace(item.displayName) ? item.id : item.displayName;
        if (compactPickup)
        {
            progressText.text = key;
            progressText.fontSize = key.Length > 2 ? 12 : 22;
            instruction.text = picking ? "줍는 중" : $"{keys.Label(KeyboardAction.Interact)} 길게 눌러 줍기";
            return;
        }
        progressText.text = picking ? $"{Mathf.FloorToInt(progress * 100f)}%" : hasStatus && !statusFailed ? "✓" : key;
        progressText.fontSize = picking ? 17 : key.Length > 2 && !hasStatus ? 12 : 22;
        float duration = target != null ? interactor.PickupDuration : interactor.CalculateConfiguredPickupDuration(item.weight);
        bool isMusicPlayer = target != null && target.TryGetComponent<InteriorMusicPlayer>(out _);
        bool isHideBox = RaidUtilityItems.Current != null && RaidUtilityItems.IsWorldHideBox(target);
        string action = isHideBox ? "짧게 숨기 · 길게 줍기" : isMusicPlayer ? "곡 선택 · 회수" : "길게 눌러 줍기";
        itemDetails.text = isMusicPlayer ? string.Empty : $"{Mathf.Max(0f, item.weight):0.##} kg  ·  {duration:0.0}초";
        instruction.color = hasStatus && statusFailed ? FailureInk : Ink;
        instruction.text = picking
            ? $"줍는 중  ·  {Mathf.Max(0f, duration * (1f - progress)):0.0}초 남음"
            : hasStatus ? statusMessage : $"[{keys.Label(KeyboardAction.Interact)}] {action}";
    }

    private void UpdateOutline(WorldItem target)
    {
        if (ReferenceEquals(target, outlinedTarget)) return;
        outlinedTarget = target;
        if (targetOutline == null) return;
        if (target != null) targetOutline.Show(target);
        else targetOutline.Clear();
    }

    private void ClearOutline()
    {
        outlinedTarget = null;
        if (targetOutline != null) targetOutline.Clear();
    }

    private void BuildHud()
    {
        compactPickup = GameManager.IsRaidScene(gameObject.scene.name);
        var style = Resources.Load<PickupFeedbackStyle>("NutNutPickupFeedbackStyle");
        font = compactPickup ? GamePanelStyle.Current.Body : style != null ? style.Font : null;
        if (font == null)
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Noto Sans CJK KR", "Malgun Gothic", "Arial" }, 18);
            ownsFont = true;
        }

        ringSprite = MakeCircleSprite(true, out ringTexture);
        circleSprite = MakeCircleSprite(false, out circleTexture);
        cardSprite = MakeCardSprite(out cardTexture);
        canvasObject = new GameObject("ItemPickupFeedbackHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 190;
        canvas.pixelPerfect = true;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;

        Image background = MakeImage("PickupCard", canvasObject.transform, cardSprite, new Color32(255, 250, 229, 255));
        background.type = Image.Type.Sliced;
        if (compactPickup) GamePanelStyle.Current.Paint(background, GamePanelStyle.Cream);
        else InventoryTheme.ApplyBorder(background);
        card = background.rectTransform;
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0f);
        card.pivot = new Vector2(0.5f, 0f);
        card.anchoredPosition = new Vector2(0f, 36f);
        card.sizeDelta = new Vector2(456f, 112f);

        Image disc = MakeImage("ProgressDisc", card, circleSprite, RingBackground);
        Place(disc.rectTransform, new Vector2(56f, 56f), new Vector2(80f, 80f));
        Image track = MakeImage("ProgressTrack", disc.transform, ringSprite, new Color(1f, 1f, 1f, 0.22f));
        Center(track.rectTransform, new Vector2(66f, 66f));
        progressRing = MakeImage("ProgressRing", disc.transform, ringSprite, Color.white);
        Center(progressRing.rectTransform, new Vector2(66f, 66f));
        progressRing.type = Image.Type.Filled;
        progressRing.fillMethod = Image.FillMethod.Radial360;
        progressRing.fillOrigin = (int)Image.Origin360.Top;
        progressRing.fillClockwise = true;
        progressRing.fillAmount = 0f;
        progressText = MakeText("ProgressValue", disc.transform, 22, FontStyle.Bold, Color.white);
        progressText.alignment = TextAnchor.MiddleCenter;
        Center(progressText.rectTransform, new Vector2(60f, 40f));

        itemName = MakeText("ItemName", card, 18, FontStyle.Bold, Ink);
        PlaceText(itemName.rectTransform, 15f, 30f);
        itemDetails = MakeText("ItemDetails", card, 14, FontStyle.Normal, MutedInk);
        PlaceText(itemDetails.rectTransform, 47f, 23f);
        instruction = MakeText("PickupInstruction", card, 15, FontStyle.Normal, Ink);
        PlaceText(instruction.rectTransform, 75f, 23f);
        if (compactPickup)
        {
            disc.color = GamePanelStyle.Leather;
            Place(disc.rectTransform, new Vector2(42f, 40f), new Vector2(52f, 52f));
            Center(track.rectTransform, new Vector2(46f, 46f));
            Center(progressRing.rectTransform, track.rectTransform.sizeDelta);
            itemDetails.enabled = false;
            itemName.font = GamePanelStyle.Current.Heading;
            itemName.fontStyle = FontStyle.Normal;
            itemName.color = GamePanelStyle.Ink;
            instruction.color = GamePanelStyle.Leather;
            PlaceText(itemName.rectTransform, 10f, 32f, 82f);
            PlaceText(instruction.rectTransform, 42f, 27f, 82f);
        }
    }

    private static Image MakeImage(string objectName, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text MakeText(string objectName, Transform parent, int size, FontStyle style, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        Text text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.raycastTarget = false;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Center(RectTransform rect, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
    }

    private static void PlaceText(RectTransform rect, float top, float height, float left = 110f)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(-18f, -top);
    }

    private static Sprite MakeCircleSprite(bool ring, out Texture2D texture)
    {
        const int size = 256;
        texture = NewTexture(size, size);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x - 127.5f, y - 127.5f).magnitude;
                float alpha = Mathf.Clamp01(126.5f - distance);
                if (ring) alpha *= Mathf.Clamp01(distance - 102.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    private static Sprite MakeCardSprite(out Texture2D texture)
    {
        const int size = 128;
        texture = NewTexture(size, size);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var edge = new Vector2(Mathf.Max(Mathf.Abs(x - 63.5f) - 45f, 0f),
                    Mathf.Max(Mathf.Abs(y - 63.5f) - 45f, 0f));
                float alpha = Mathf.Clamp01(18f - edge.magnitude);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(20f, 20f, 20f, 20f));
    }

    private static Texture2D NewTexture(int width, int height) => new Texture2D(width, height, TextureFormat.RGBA32, false)
    {
        name = "PickupFeedbackShape",
        filterMode = FilterMode.Bilinear,
        wrapMode = TextureWrapMode.Clamp
    };

    private void DestroyHud()
    {
        if (canvasObject != null)
        {
            canvasObject.SetActive(false);
            Destroy(canvasObject);
        }
        if (ringSprite != null) Destroy(ringSprite);
        if (circleSprite != null) Destroy(circleSprite);
        if (cardSprite != null) Destroy(cardSprite);
        if (ringTexture != null) Destroy(ringTexture);
        if (circleTexture != null) Destroy(circleTexture);
        if (cardTexture != null) Destroy(cardTexture);
        if (ownsFont && font != null) Destroy(font);
        canvasObject = null;
        card = null;
        font = null;
        ownsFont = false;
    }
}
