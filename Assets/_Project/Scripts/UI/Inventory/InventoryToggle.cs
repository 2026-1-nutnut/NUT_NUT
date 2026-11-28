using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Keep this controller active; only the referenced visual panel is hidden.
public sealed class InventoryToggle : MonoBehaviour
{
    private static readonly Key[] QuickKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
    private static readonly Color32 QuickSelection = new Color32(255, 207, 97, 255);
    private const float QuickPitch = 70f;
    [SerializeField] private GameObject inventoryPanel;
    public bool IsVisible => IsInventoryPanelVisible || IsWorkshopPlacementBlockingInput;
    internal bool IsInventoryPanelVisible => inventoryPanel != null && inventoryPanel.activeSelf;
    private bool workshopPlacementOpen;
    private int workshopPlacementClosedFrame = -1;
    private bool IsWorkshopPlacementBlockingInput =>
        workshopPlacementOpen || workshopPlacementClosedFrame == Time.frameCount;
    private InventoryUI inventoryUI;
    private BagGridUI grid;
    private GameObject quickBar;
    private Canvas quickBarCanvas;
    private Text quickCaption;
    internal float QuickBarClearance => quickBarCanvas != null && quickBar != null && quickBar.activeInHierarchy
        ? 125f * quickBarCanvas.scaleFactor : 0f;
    private readonly Image[] quickFrames = new Image[PlayerInventory.QuickSlotCount];
    private readonly Image[] quickIcons = new Image[PlayerInventory.QuickSlotCount];
    private readonly Text[] quickLabels = new Text[PlayerInventory.QuickSlotCount];
    private readonly Text[] quickCounts = new Text[PlayerInventory.QuickSlotCount];
    private readonly InventoryCooldownRing[] quickRings = new InventoryCooldownRing[PlayerInventory.QuickSlotCount];
    private PlayerInventory ActiveInventory => inventoryUI != null ? inventoryUI.Inventory : InventoryProvider.Current as PlayerInventory;

    private void Awake()
    {
        if (inventoryPanel == null) return;
        inventoryUI = inventoryPanel.GetComponentInChildren<InventoryUI>(true);
        grid = inventoryPanel.GetComponentInChildren<BagGridUI>(true);
        inventoryPanel.SetActive(false);
    }

    private void Update()
    {
        if (TitleMenu_TEMP.IsVisible || SettingsController.IsOpen || TitleScreenFade.IsActive) return;
        if (IsWorkshopPlacementBlockingInput) return;

        // TODO: use the shared Inventory InputAction after SM approves its binding.
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (IsVisible && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (!DebugPanel_TEMP.BlocksEscape) Close();
            return;
        }
        if (keyboard.iKey.wasPressedThisFrame)
        {
            Toggle();
            return;
        }

        if (DebugPanel_TEMP.BlocksEscape || TownInputLock.IsLocked || (grid != null && grid.IsDragging)) return;
        var inventory = ActiveInventory;
        if (inventory == null) return;

        for (int i = 0; i < QuickKeys.Length; i++)
            if (keyboard[QuickKeys[i]].wasPressedThisFrame)
            {
                inventory.SelectQuickSlot(i);
                if (IsVisible && grid != null) grid.ShowQuickSlots();
                break;
            }

        if (IsVisible && keyboard.eKey.wasPressedThisFrame && grid != null)
        {
            grid.UseItemAtPointer(placingInterior: true);
            return;
        }

        var raid = RaidUtilityItems.Current;
        if (!keyboard.fKey.wasPressedThisFrame || raid == null) return;
        if (inventory.TryGetQuickItem(out var selected))
        {
            if (selected.Item is RaidUtilityItemData utility) raid.TryUse(inventory, selected, utility);
            if (IsVisible && grid != null) grid.ShowQuickSlots();
        }
        else if (IsVisible && grid != null)
        {
            grid.UseItemAtPointer(placingInterior: false);
        }
    }

    public void Toggle()
    {
        if (IsVisible) Close();
        else if (inventoryPanel != null) inventoryPanel.SetActive(true);
    }

    internal void SetWorkshopPlacementOpen(bool open)
    {
        workshopPlacementOpen = open;
        if (!open) workshopPlacementClosedFrame = Time.frameCount;
    }

    public void Close()
    {
        if (inventoryPanel == null) return;
        // Cancel while the panel is active so the view returns to its source
        // before OnDisable hides it. The placement itself is never moved.
        foreach (var grid in inventoryPanel.GetComponentsInChildren<BagGridUI>(true))
            grid.CancelDrag();
        inventoryPanel.SetActive(false);
    }

    private void LateUpdate()
    {
        var inventory = ActiveInventory;
        if (inventoryPanel == null || inventory == null || IsVisible || TitleMenu_TEMP.IsVisible ||
            TitleScreenFade.IsActive || SettingsController.IsOpen || DebugPanel_TEMP.BlocksEscape || TownInputLock.IsLocked)
        {
            if (quickBar != null) quickBar.SetActive(false);
            return;
        }
        if (quickBar != null && quickFrames[0] == null)
        {
            quickBar.SetActive(false);
            Destroy(quickBar);
            quickBar = null;
        }
        if (quickBar == null) BuildQuickBar();
        if (!quickBar.activeSelf) quickBar.SetActive(true);

        int selected = inventory.SelectedQuickSlot;
        string caption = string.Empty;
        for (int i = 0; i < quickFrames.Length; i++)
        {
            bool active = i == selected;
            if (quickFrames[i].color != (active ? (Color)QuickSelection : InventoryTheme.Border))
            {
                quickFrames[i].color = active ? (Color)QuickSelection : InventoryTheme.Border;
                quickFrames[i].rectTransform.anchoredPosition = QuickPosition(i, active ? 5f : 0f);
            }

            var item = inventory.TryGetQuickSlotPlacement(i, out var placement) ? placement.Item : null;
            var icon = item != null ? item.icon : null;
            quickIcons[i].sprite = icon;
            quickIcons[i].enabled = icon != null;
            float cooldown = item is RaidUtilityItemData { kind: RaidUtilityItemData.UtilityKind.HideBox } box && box.reuseCooldown > 0f
                ? inventory.HideBoxCooldownRemaining / box.reuseCooldown : 0f;
            quickIcons[i].material = cooldown > 0f ? BagSlotUI.GrayscaleIconMaterial : null;
            quickRings[i].enabled = cooldown > 0f;
            if (cooldown > 0f) quickRings[i].SetProgress(cooldown);
            quickLabels[i].text = item != null && icon == null ? BagSlotUI.ItemName(item) : string.Empty;
            quickCounts[i].text = placement.Count > 1 ? placement.Count.ToString() : string.Empty;
            if (active && item != null)
            {
                caption = BagSlotUI.ItemName(item);
                if (item is RaidUtilityItemData && RaidUtilityItems.Current != null) caption += "  ·  [F] 사용";
            }
        }

        quickCaption.text = caption;
        quickCaption.transform.parent.gameObject.SetActive(caption.Length > 0);
    }

    private static Vector2 QuickPosition(int index, float lift) =>
        new Vector2((index - (PlayerInventory.QuickSlotCount - 1) * .5f) * QuickPitch, 49f + lift);

    private void BuildQuickBar()
    {
        quickBar = new GameObject("Quick Bar", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(quickBar, gameObject.scene);
        quickBarCanvas = quickBar.GetComponent<Canvas>();
        quickBarCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        quickBarCanvas.sortingOrder = 10;
        var scaler = quickBar.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = .5f;
        var font = Resources.Load<PickupFeedbackStyle>("NutNutPickupFeedbackStyle")?.Font;
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var captionPanel = AddQuickImage("Selected Item", quickBar.transform, InventoryTheme.Ink);
        var captionRect = captionPanel.rectTransform;
        captionRect.anchorMin = captionRect.anchorMax = new Vector2(.5f, 0f);
        captionRect.sizeDelta = new Vector2(244f, 25f);
        captionRect.anchoredPosition = new Vector2(0f, 102f);
        quickCaption = AddQuickLabel("Name", captionRect, font, 16, TextAnchor.MiddleCenter, Color.white,
            new Vector2(6f, 0f), new Vector2(-6f, 0f));

        for (int i = 0; i < quickFrames.Length; i++)
        {
            var frame = AddQuickImage($"Quick Bar Slot {i + 1}", quickBar.transform, InventoryTheme.Border);
            quickFrames[i] = frame;
            var rect = frame.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.anchoredPosition = QuickPosition(i, 0f);
            rect.sizeDelta = Vector2.one * 62f;
            var fill = AddQuickImage("Fill", rect, InventoryTheme.Card);
            StretchQuick(fill.rectTransform, Vector2.one * 3f, Vector2.one * -3f);
            var icon = AddQuickImage("Icon", rect, Color.white);
            icon.preserveAspect = true;
            StretchQuick(icon.rectTransform, new Vector2(11f, 11f), new Vector2(-11f, -11f));
            quickIcons[i] = icon;
            var ring = new GameObject("Cooldown", typeof(RectTransform), typeof(InventoryCooldownRing))
                .GetComponent<InventoryCooldownRing>();
            ring.transform.SetParent(rect, false);
            StretchQuick(ring.rectTransform, Vector2.one * 10f, Vector2.one * -10f);
            ring.raycastTarget = false;
            ring.enabled = false;
            quickRings[i] = ring;
            quickLabels[i] = AddQuickLabel("Item Name", rect, font, 13, TextAnchor.MiddleCenter, InventoryTheme.Ink,
                new Vector2(6f, 9f), new Vector2(-6f, -10f));
            AddQuickLabel("Key", rect, font, 15, TextAnchor.UpperLeft, InventoryTheme.Ink,
                new Vector2(6f, 3f), new Vector2(-4f, -4f)).text = (i + 1).ToString();
            quickCounts[i] = AddQuickLabel("Count", rect, font, 14, TextAnchor.LowerRight, InventoryTheme.Ink,
                new Vector2(4f, 4f), new Vector2(-6f, -3f));
        }
    }

    private static Image AddQuickImage(string name, Transform parent, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text AddQuickLabel(string name, Transform parent, Font font, int size,
        TextAnchor alignment, Color color, Vector2 insetMin, Vector2 insetMax)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent, false);
        StretchQuick(label.rectTransform, insetMin, insetMax);
        label.font = font;
        label.fontSize = size;
        label.fontStyle = FontStyle.Bold;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    private static void StretchQuick(RectTransform rect, Vector2 insetMin, Vector2 insetMax)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = insetMin;
        rect.offsetMax = insetMax;
    }

    private void OnDisable()
    {
        if (quickBar != null) quickBar.SetActive(false);
    }

    private void OnDestroy()
    {
        if (quickBar != null) Destroy(quickBar);
    }
}
