using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// TEMP: 꾸미기 NPC(지금은 캡슐). E로 꾸미기 화면을 연다.
// 화면: 왼쪽 = 다람쥐 정면 미리보기(전용 카메라 → RenderTexture), 오른쪽 = 입을 수 있는 아이템 그리드.
// 아이템을 누르면 입고(같은 부위의 다른 아이템은 벗음), 입은 아이템을 다시 누르면 벗는다. 입은 칸 오른쪽 아래에 '착용중'.
// 미리보기 동안 다람쥐(꾸미기 포함)를 previewLayer로 옮겨 그 레이어만 찍는다. 화면은 실행 중에 코드로 만든다.
// 열려 있는 동안 TownInputLock을 건다. Esc 또는 닫기 버튼으로 닫는다.
public class WardrobeController : MonoBehaviour
{
    [SerializeField] private TownInteractable interactable;
    [SerializeField] private CosmeticWearer wearer;
    [SerializeField] private CosmeticCatalog catalog;

    [Header("배치")]
    [Tooltip("켜면 시작할 때 아래로 레이를 쏴서 땅 위에 선다.")]
    [SerializeField] private bool snapToGround = true;

    [Header("미리보기")]
    [Tooltip("미리보기 카메라만 찍는 레이어(다른 곳에서 쓰지 않는 번호).")]
    [SerializeField, Range(0, 31)] private int previewLayer = 29;
    [SerializeField] private Color previewBackground = new Color(0.86f, 0.78f, 0.66f, 1f);
    [SerializeField, Range(10f, 60f)] private float previewFieldOfView = 26f;
    [Tooltip("다람쥐 높이 중 화면에 담을 비율(작을수록 크게 보인다).")]
    [SerializeField, Range(0.3f, 1.5f)] private float previewFraming = 0.5f;
    [Tooltip("바라보는 높이(다람쥐 높이 비율).")]
    [SerializeField, Range(0f, 1f)] private float previewLookHeight = 0.5f;

    [Header("화면")]
    [SerializeField] private int sortingOrder = 12;
    [SerializeField] private string title = "꾸미기";
    [SerializeField] private string equippedLabel = "착용중";
    [SerializeField] private string hint = "아이템을 누르면 착용, 다시 누르면 벗어요.";

    private bool isOpen;
    private bool holdsLock;
    private GameObject canvasObject;
    private RectTransform grid;
    private RawImage previewImage;
    private Text summaryText;
    private readonly List<Cell> cells = new List<Cell>();
    private Camera previewCamera;
    private RenderTexture previewTexture;
    private Font bodyFont;
    private Font headingFont;

    private sealed class Cell
    {
        public CosmeticItemData item;
        public Image background;
        public GameObject badge;
    }

    public bool IsOpen => isOpen;

    public void Open()
    {
        if (isOpen || TownInputLock.IsLocked || catalog == null)
        {
            return;
        }

        isOpen = true;
        holdsLock = true;
        TownInputLock.Lock();
        EnsureUi();
        canvasObject.SetActive(true);
        StartPreview();
        Refresh();
    }

    public void Close()
    {
        if (!isOpen)
        {
            return;
        }

        isOpen = false;
        StopPreview();
        if (canvasObject != null)
        {
            canvasObject.SetActive(false);
        }

        if (holdsLock)
        {
            holdsLock = false;
            TownInputLock.Unlock();
        }
    }

    private void Awake()
    {
        if (snapToGround)
        {
            SnapToGround();
        }
    }

    private void OnEnable()
    {
        if (interactable != null)
        {
            interactable.OnInteracted += HandleInteracted;
        }

        CosmeticLoadout.OnChanged += HandleLoadoutChanged;
    }

    private void OnDisable()
    {
        if (interactable != null)
        {
            interactable.OnInteracted -= HandleInteracted;
        }

        CosmeticLoadout.OnChanged -= HandleLoadoutChanged;
        Close();
    }

    private void OnDestroy()
    {
        if (previewTexture != null)
        {
            previewTexture.Release();
            Destroy(previewTexture);
        }

        if (canvasObject != null)
        {
            Destroy(canvasObject);
        }
    }

    private void Update()
    {
        if (!isOpen || DebugPanel_TEMP.BlocksEscape)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
        }
    }

    private void LateUpdate()
    {
        if (isOpen)
        {
            PlacePreviewCamera();
        }
    }

    private void HandleInteracted(TownInteractable _) => Open();

    private void HandleLoadoutChanged(CosmeticSlot slot, CosmeticItemData item)
    {
        if (isOpen)
        {
            Refresh();
        }
    }

    private void SnapToGround()
    {
        // 배치한 높이 바로 위에서 쏜다. 높이 쏘면 큰나무 잎·지붕 충돌체에 먼저 맞아 그 위에 올라간다
        // (마을 지형 충돌체는 꺼져 있고 땅은 따로 만든 메시 충돌체다).
        Vector3 origin = transform.position + Vector3.up * 4f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit? best = null;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            if (best == null || hit.distance < best.Value.distance)
            {
                best = hit;
            }
        }

        if (best.HasValue)
        {
            transform.position = best.Value.point;
        }
    }

    // ---------- 미리보기 ----------

    private void StartPreview()
    {
        if (wearer == null)
        {
            return;
        }

        if (previewTexture == null)
        {
            previewTexture = new RenderTexture(700, 900, 24, RenderTextureFormat.ARGB32) { name = "WardrobePreview", antiAliasing = 2 };
        }

        if (previewCamera == null)
        {
            var cameraObject = new GameObject("WardrobePreviewCamera");
            cameraObject.transform.SetParent(transform, false);
            previewCamera = cameraObject.AddComponent<Camera>();
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.nearClipPlane = 0.05f;
            previewCamera.farClipPlane = 50f;
        }

        previewCamera.backgroundColor = previewBackground;
        previewCamera.fieldOfView = previewFieldOfView;
        previewCamera.cullingMask = 1 << previewLayer;
        previewCamera.targetTexture = previewTexture;
        previewCamera.gameObject.SetActive(true);
        previewImage.texture = previewTexture;
        wearer.SetPreviewLayer(previewLayer);
        PlacePreviewCamera();
    }

    private void StopPreview()
    {
        if (previewCamera != null)
        {
            previewCamera.gameObject.SetActive(false);
        }

        if (wearer != null)
        {
            wearer.ClearPreviewLayer();
        }
    }

    // 다람쥐 정면에서 다람쥐를 바라본다.
    private void PlacePreviewCamera()
    {
        if (previewCamera == null || wearer == null)
        {
            return;
        }

        Transform player = wearer.transform;
        Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = Vector3.forward;
        }

        forward.Normalize();
        Bounds bounds = wearer.PreviewBounds;
        Vector3 target = bounds.center + Vector3.up * bounds.size.y * (previewLookHeight - .5f);
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 e = bounds.extents;
        float halfWidth = Mathf.Abs(right.x) * e.x + Mathf.Abs(right.z) * e.z;
        float depth = Mathf.Abs(forward.x) * e.x + Mathf.Abs(forward.z) * e.z;
        float halfHeight = Mathf.Max(bounds.size.y * previewFraming,
            e.y + Mathf.Abs(target.y - bounds.center.y), halfWidth / previewCamera.aspect);
        float distance = depth + Mathf.Max(.1f, halfHeight) * 1.04f / Mathf.Tan(previewFieldOfView * .5f * Mathf.Deg2Rad);
        previewCamera.farClipPlane = Mathf.Max(50f, distance + depth + 1f);
        previewCamera.transform.SetPositionAndRotation(target + forward * distance, Quaternion.LookRotation(-forward, Vector3.up));
    }

    // ---------- 화면 ----------

    private void Refresh()
    {
        foreach (Cell cell in cells)
        {
            bool on = CosmeticLoadout.IsEquipped(cell.item);
            cell.badge.SetActive(on);
            cell.background.color = on ? new Color(0.95f, 0.84f, 0.6f, 1f) : GamePanelStyle.Tan;
        }

        if (summaryText != null)
        {
            CosmeticItemData glasses = CosmeticLoadout.Get(CosmeticSlot.Glasses);
            CosmeticItemData hat = CosmeticLoadout.Get(CosmeticSlot.Hat);
            summaryText.text = $"안경: {(glasses != null ? glasses.displayName : "없음")}    모자: {(hat != null ? hat.displayName : "없음")}";
        }
    }

    private void EnsureUi()
    {
        if (canvasObject != null)
        {
            return;
        }

        GamePanelStyle style = GamePanelStyle.Current;
        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        bodyFont = style != null && style.Body != null ? style.Body : fallback;
        headingFont = style != null && style.Heading != null ? style.Heading : bodyFont;

        canvasObject = new GameObject("WardrobeCanvas_TEMP", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.layer = LayerMask.NameToLayer("UI");
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 화면 전체를 살짝 어둡게(뒤 클릭 막기).
        Image dim = NewImage("Dim", canvasObject.transform, new Color(0f, 0f, 0f, 0.5f));
        Stretch(dim.rectTransform);

        Image panel = NewImage("Panel", canvasObject.transform, GamePanelStyle.Cream);
        Paint(style, panel, GamePanelStyle.Cream);
        Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1520f, 840f));
        RectTransform root = panel.rectTransform;

        Text titleText = NewText("Title", root, title, headingFont, 52, GamePanelStyle.Leather, TextAnchor.MiddleLeft);
        PlaceTopLeft(titleText.rectTransform, new Vector2(60f, -30f), new Vector2(600f, 80f));

        Button close = NewButton("CloseButton", root, GamePanelStyle.Leather, out _);
        PlaceTopRight(close.GetComponent<RectTransform>(), new Vector2(-30f, -30f), new Vector2(72f, 72f));
        if (style != null)
        {
            style.SetCloseIcon(close);
        }
        else
        {
            NewText("X", close.transform, "X", bodyFont, 40, Color.white, TextAnchor.MiddleCenter).rectTransform.anchorMax = Vector2.one;
        }

        close.onClick.AddListener(Close);

        // 왼쪽: 다람쥐 미리보기.
        Image frame = NewImage("PreviewFrame", root, GamePanelStyle.Leather);
        Paint(style, frame, GamePanelStyle.Leather);
        PlaceTopLeft(frame.rectTransform, new Vector2(60f, -130f), new Vector2(540f, 640f));
        previewImage = new GameObject("Preview", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        previewImage.transform.SetParent(frame.transform, false);
        previewImage.raycastTarget = false;
        Stretch(previewImage.rectTransform, 10f);

        summaryText = NewText("Summary", root, string.Empty, bodyFont, 28, GamePanelStyle.Ink, TextAnchor.MiddleCenter);
        PlaceTopLeft(summaryText.rectTransform, new Vector2(60f, -775f), new Vector2(540f, 50f));

        // 오른쪽: 아이템 그리드.
        var gridObject = new GameObject("ItemGrid", typeof(RectTransform), typeof(GridLayoutGroup));
        gridObject.transform.SetParent(root, false);
        grid = (RectTransform)gridObject.transform;
        PlaceTopLeft(grid, new Vector2(650f, -130f), new Vector2(810f, 600f));
        var layout = gridObject.GetComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(186f, 214f);
        layout.spacing = new Vector2(22f, 22f);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 4;
        layout.childAlignment = TextAnchor.UpperLeft;

        Text hintText = NewText("Hint", root, hint, bodyFont, 26, GamePanelStyle.Ink, TextAnchor.MiddleLeft);
        PlaceTopLeft(hintText.rectTransform, new Vector2(650f, -775f), new Vector2(810f, 50f));

        foreach (CosmeticItemData item in catalog.items)
        {
            if (item != null)
            {
                cells.Add(BuildCell(style, item));
            }
        }
    }

    private Cell BuildCell(GamePanelStyle style, CosmeticItemData item)
    {
        Button button = NewButton(item.displayName, grid, GamePanelStyle.Tan, out Image background);
        Paint(style, background, GamePanelStyle.Tan);
        button.onClick.AddListener(() => CosmeticLoadout.Toggle(item));

        Image swatch;
        if (item.icon != null)
        {
            swatch = NewImage("Icon", button.transform, Color.white);
            swatch.sprite = item.icon;
            swatch.preserveAspect = true;
        }
        else
        {
            swatch = NewImage("Swatch", button.transform, item.SwatchColor);
            Paint(style, swatch, item.SwatchColor);
        }

        swatch.raycastTarget = false;
        PlaceTopCenter(swatch.rectTransform, new Vector2(0f, -40f), new Vector2(152f, 88f));

        Text slot = NewText("Slot", button.transform, CosmeticSlotNames.Korean(item.slot), bodyFont, 20, GamePanelStyle.Leather, TextAnchor.UpperLeft);
        PlaceTopLeft(slot.rectTransform, new Vector2(12f, -8f), new Vector2(80f, 28f));

        Text label = NewText("Name", button.transform, item.displayName, bodyFont, 26, GamePanelStyle.Ink, TextAnchor.MiddleCenter);
        PlaceTopCenter(label.rectTransform, new Vector2(0f, -134f), new Vector2(176f, 36f));

        // 오른쪽 아래 '착용중'.
        Image badge = NewImage("EquippedBadge", button.transform, GamePanelStyle.Leather);
        Paint(style, badge, GamePanelStyle.Leather);
        badge.raycastTarget = false;
        var badgeRect = badge.rectTransform;
        badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(1f, 0f);
        badgeRect.anchoredPosition = new Vector2(-8f, 8f);
        badgeRect.sizeDelta = new Vector2(96f, 36f);
        Text badgeText = NewText("Text", badge.transform, equippedLabel, bodyFont, 22, GamePanelStyle.Cream, TextAnchor.MiddleCenter);
        Stretch(badgeText.rectTransform);
        badge.gameObject.SetActive(false);

        return new Cell { item = item, background = background, badge = badge.gameObject };
    }

    // ---------- UI 도우미 ----------

    private static void Paint(GamePanelStyle style, Image image, Color color)
    {
        if (style != null && style.Surface != null)
        {
            style.Paint(image, color);
        }
        else
        {
            image.color = color;
        }
    }

    private static Image NewImage(string objectName, Transform parent, Color color)
    {
        var image = new GameObject(objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        return image;
    }

    private static Text NewText(string objectName, Transform parent, string value, Font font, int size, Color color, TextAnchor anchor)
    {
        var text = new GameObject(objectName, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.text = value;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private static Button NewButton(string objectName, Transform parent, Color color, out Image image)
    {
        image = NewImage(objectName, parent, color);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        return button;
    }

    private static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void PlaceTopLeft(RectTransform rect, Vector2 position, Vector2 size) => Place(rect, new Vector2(0f, 1f), position, size);

    private static void PlaceTopRight(RectTransform rect, Vector2 position, Vector2 size) => Place(rect, new Vector2(1f, 1f), position, size);

    private static void PlaceTopCenter(RectTransform rect, Vector2 position, Vector2 size) => Place(rect, new Vector2(0.5f, 1f), position, size);
}
