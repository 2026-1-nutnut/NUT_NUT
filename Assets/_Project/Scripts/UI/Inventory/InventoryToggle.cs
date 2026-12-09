using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Keep this controller active; only the referenced visual panel is hidden.
// Start a quick-slot preview before world interactions read the same key.
[DefaultExecutionOrder(-50)]
public sealed class InventoryToggle : MonoBehaviour
{
    // Colors from the inventory's bag well and parchment frame.
    internal static readonly Color QuickLeather = new Color32(0x46, 0x33, 0x2D, 255);
    internal static readonly Color QuickParchment = new Color32(0xDA, 0xBD, 0xA1, 255);
    private const float QuickHudScale = .7f;
    private const float QuickPitch = 70f;
    private const double RangedHintSeconds = 10.0;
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
    private Text rangedHint;
    private string rangedHintMessage;
    private double rangedHintUntil;
    private bool IsRangedHintVisible => Time.unscaledTimeAsDouble < rangedHintUntil;
    internal float QuickBarClearance => quickBarCanvas != null && quickBar != null && quickBar.activeInHierarchy
        ? (IsRangedHintVisible ? 150f : 125f) * QuickHudScale * quickBarCanvas.scaleFactor : 0f;
    private readonly Image[] quickFrames = new Image[PlayerInventory.QuickSlotCount];
    private readonly Image[] quickIcons = new Image[PlayerInventory.QuickSlotCount];
    private readonly Text[] quickLabels = new Text[PlayerInventory.QuickSlotCount];
    private readonly Text[] quickKeyLabels = new Text[PlayerInventory.QuickSlotCount];
    private readonly Text[] quickCounts = new Text[PlayerInventory.QuickSlotCount];
    private readonly Text[] quickRemainingUses = new Text[PlayerInventory.QuickSlotCount];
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

        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (IsVisible && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (!DebugPanel_TEMP.BlocksEscape) Close();
            return;
        }
        if (KeyboardBindings.Pressed(KeyboardAction.Inventory))
        {
            Toggle();
            return;
        }

        if (DebugPanel_TEMP.BlocksEscape || TownInputLock.IsLocked || (grid != null && grid.IsDragging)) return;
        bool useItemPressed = KeyboardBindings.Pressed(KeyboardAction.UseItem);
        if (useItemPressed && !IsVisible && FindFirstObjectByType<RaidExtraction>()?.TryUseExitPoint() == true) return;
        var inventory = ActiveInventory;
        if (inventory == null) return;

        for (int i = 0; i < PlayerInventory.QuickSlotCount; i++)
            if (KeyboardBindings.Pressed(KeyboardBindings.QuickSlot(i)))
            {
                inventory.SelectQuickSlot(i);
                if (IsVisible && grid != null) grid.ShowQuickSlots();
                break;
            }

        if (KeyboardBindings.Pressed(KeyboardAction.Interact) && grid != null)
        {
            if (IsInventoryPanelVisible)
            {
                grid.UseItemAtPointer(placingInterior: true);
                return;
            }

            if (NestInteriorPlacement.CanStartHere && inventory.TryGetQuickItem(out var interior) &&
                !(RaidUtilityItems.Current != null && interior.Item is RaidUtilityItemData { kind: RaidUtilityItemData.UtilityKind.HideBox }) &&
                interior.Item.category == ItemCategory.Interior && grid.BeginInteriorPlacement(inventory, interior) == null)
                return;
        }

        var raid = RaidUtilityItems.Current;
        if (raid == null) return;
        if (IsVisible)
        {
            if (useItemPressed && grid != null) grid.UseItemAtPointer(placingInterior: false);
            return;
        }
        if (Mouse.current?.rightButton.wasPressedThisFrame == true && !RaidAcornShotCamera.IsActive &&
            inventory.TryGetQuickItem(out var selected) && selected.Item is RaidUtilityItemData utility &&
            !RaidUtilityItems.IsFirework(utility))
            raid.TryUse(inventory, selected, utility);
    }

    internal static string RangedControls(ItemData item, string sceneName)
    {
        if (RaidUtilityItems.IsFirework(item) && RaidUtilityItems.Current != null)
            return "우클릭 유지로 조준 · 좌클릭 던지기";
        if (RaidAcornSling.IsAcorn(item) && GameManager.IsRaidScene(sceneName))
            return "우클릭 유지로 조준 · 좌클릭 발사";
        return null;
    }

    internal void ShowRangedControlsHint(ItemData item)
    {
        string controls = RangedControls(item, gameObject.scene.name);
        if (controls == null) return;
        rangedHintMessage = $"{BagSlotUI.ItemName(item)} 슬롯 선택 · {controls}";
        rangedHintUntil = Time.unscaledTimeAsDouble + RangedHintSeconds;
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
        var keys = KeyboardBindings.Current;
        string caption = string.Empty;
        for (int i = 0; i < quickFrames.Length; i++)
        {
            bool active = i == selected;
            Color rim = active ? QuickParchment : QuickLeather;
            if (quickFrames[i].color != rim)
            {
                quickFrames[i].color = rim;
                quickFrames[i].rectTransform.anchoredPosition = QuickPosition(i, active ? 5f : 0f);
            }

            var item = inventory.TryGetQuickSlotPlacement(i, out var placement) ? placement.Item : null;
            var icon = item != null ? item.icon : null;
            quickIcons[i].sprite = icon;
            quickIcons[i].enabled = icon != null;
            float cooldown = item is RaidUtilityItemData { kind: RaidUtilityItemData.UtilityKind.HideBox } box && box.reuseCooldown > 0f
                ? placement.CooldownRemaining / box.reuseCooldown : 0f;
            quickIcons[i].material = cooldown > 0f ? BagSlotUI.GrayscaleIconMaterial : null;
            quickRings[i].enabled = cooldown > 0f;
            if (cooldown > 0f) quickRings[i].SetProgress(cooldown);
            quickLabels[i].text = item != null && icon == null ? BagSlotUI.ItemName(item) : string.Empty;
            SetQuickKey(quickKeyLabels[i], keys.QuickLabel(i));
            int count = item != null ? inventory.CountQuickSlotItems(item) : 0;
            quickCounts[i].text = count > 1 || RaidAcornSling.IsAcorn(item) || RaidUtilityItems.IsFirework(item)
                ? count.ToString() : string.Empty;
            quickRemainingUses[i] = BagSlotUI.UpdateUsesBadge(quickRemainingUses[i], quickFrames[i].transform,
                quickLabels[i].font, item != null ? placement.RemainingUses : -1);
            if (active && item != null)
            {
                caption = BagSlotUI.ItemName(item);
                var utility = item as RaidUtilityItemData;
                bool canUse = utility != null && RaidUtilityItems.Current != null;
                if (item.category == ItemCategory.Interior && NestInteriorPlacement.CanStartHere &&
                    !(canUse && utility.kind == RaidUtilityItemData.UtilityKind.HideBox))
                    caption += $"  ·  [{keys.Label(KeyboardAction.Interact)}] 배치";
                string controls = RangedControls(item, gameObject.scene.name);
                if (controls != null)
                    caption += $"  ·  {controls}";
                else if (canUse)
                    caption += $"  ·  [우클릭] {utility.InventoryActionLabel}";
            }
        }

        quickCaption.text = caption;
        quickCaption.transform.parent.gameObject.SetActive(caption.Length > 0);
        rangedHint.text = rangedHintMessage;
        rangedHint.transform.parent.gameObject.SetActive(IsRangedHintVisible);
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
        var style = Resources.Load<PickupFeedbackStyle>("NutNutPickupFeedbackStyle");
        var font = style != null ? style.Font : null;
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var keyFont = style != null && style.QuickSlotKeyFont != null ? style.QuickSlotKeyFont : font;

        var content = (RectTransform)new GameObject("Quick Slots", typeof(RectTransform)).transform;
        content.SetParent(quickBar.transform, false);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 0f);
        content.sizeDelta = Vector2.zero;
        content.localScale = Vector3.one * QuickHudScale;
        var cell = grid != null ? grid.SlotSurface : null;
        var shape = cell != null ? cell.sprite : null;
        var fillColor = cell != null && cell.color.a > 0f ? cell.color : InventoryTheme.Card;

        quickCaption = AddQuickBanner("Selected Item", content, font, shape, 244f, 102f);
        rangedHint = AddQuickBanner("Ranged Controls Hint", content, font, shape, 390f, 132f);
        rangedHint.transform.parent.gameObject.SetActive(false);

        for (int i = 0; i < quickFrames.Length; i++)
        {
            var frame = AddQuickImage($"Quick Bar Slot {i + 1}", content, QuickLeather, shape);
            quickFrames[i] = frame;
            var rect = frame.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.anchoredPosition = QuickPosition(i, 0f);
            rect.sizeDelta = Vector2.one * 62f;
            var fill = AddQuickImage("Fill", rect, fillColor, shape);
            StretchQuick(fill.rectTransform, Vector2.one * 2f, Vector2.one * -2f);
            var icon = AddQuickImage("Icon", rect, Color.white);
            icon.preserveAspect = true;
            StretchQuick(icon.rectTransform, new Vector2(9f, 6f), new Vector2(-7f, -8f));
            quickIcons[i] = icon;
            var ring = new GameObject("Cooldown", typeof(RectTransform), typeof(InventoryCooldownRing))
                .GetComponent<InventoryCooldownRing>();
            ring.transform.SetParent(rect, false);
            StretchQuick(ring.rectTransform, Vector2.one * 10f, Vector2.one * -10f);
            ring.raycastTarget = false;
            ring.enabled = false;
            quickRings[i] = ring;
            quickLabels[i] = AddQuickLabel("Item Name", rect, font, 15, TextAnchor.MiddleCenter, InventoryTheme.Panel,
                new Vector2(6f, 9f), new Vector2(-6f, -10f));
            quickLabels[i].gameObject.AddComponent<Outline>().effectColor = QuickLeather;
            quickLabels[i].resizeTextForBestFit = true;
            quickLabels[i].resizeTextMinSize = 10;
            quickLabels[i].resizeTextMaxSize = 15;
            quickKeyLabels[i] = AddQuickKey(rect, keyFont, shape);
            quickCounts[i] = AddQuickLabel("Count", rect, font, 17, TextAnchor.LowerRight, InventoryTheme.Panel,
                new Vector2(4f, 4f), new Vector2(-6f, -3f));
            quickCounts[i].gameObject.AddComponent<Outline>().effectColor = QuickLeather;
        }
    }

    private static Text AddQuickBanner(string name, RectTransform parent, Font font, Sprite shape, float width, float y)
    {
        var rect = AddQuickImage(name, parent, QuickLeather, shape).rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
        rect.sizeDelta = new Vector2(width, 25f);
        rect.anchoredPosition = new Vector2(0f, y);
        var label = AddQuickLabel("Text", rect, font, 17, TextAnchor.MiddleCenter, InventoryTheme.Panel,
            new Vector2(6f, 0f), new Vector2(-6f, 0f));
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = 17;
        return label;
    }

    internal static void SetQuickKey(Text label, string binding)
    {
        if (label.text == binding) return;
        label.text = binding;
        ((RectTransform)label.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
            Mathf.Clamp(label.preferredWidth + 6f, 23f, 56f));
    }

    internal static Text AddQuickKey(RectTransform rect, Font keyFont, Sprite shape)
    {
        var keyTab = AddQuickImage("Key Tab", rect, QuickParchment, shape).rectTransform;
        keyTab.anchorMin = keyTab.anchorMax = keyTab.pivot = Vector2.up;
        keyTab.anchoredPosition = new Vector2(2f, -2f);
        keyTab.sizeDelta = new Vector2(23f, 19f);
        var label = AddQuickLabel("Key", keyTab, keyFont, 14, TextAnchor.MiddleCenter, QuickLeather,
            Vector2.zero, Vector2.zero);
        label.fontStyle = FontStyle.Normal;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 9;
        label.resizeTextMaxSize = 14;
        return label;
    }

    internal static Image AddQuickImage(string name, Transform parent, Color color, Sprite shape = null)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        if (shape != null)
        {
            image.sprite = shape;
            image.type = Image.Type.Sliced;
        }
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

    internal static void StretchQuick(RectTransform rect, Vector2 insetMin, Vector2 insetMax)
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
