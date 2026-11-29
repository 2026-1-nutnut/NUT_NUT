using UnityEngine;

public sealed class InventoryUI : MonoBehaviour
{
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private BagGridUI bagGrid;
    [SerializeField] private PouchSlotUI pouchSlot;
    [SerializeField] private Vector2 preferredPanelSize = new Vector2(744f, 504f);
    private PlayerInventory subscribedInventory;
    [SerializeField] private RectTransform designFrame;

    public PlayerInventory Inventory => playerInventory != null ? playerInventory : InventoryProvider.Current as PlayerInventory;

    internal RectTransform EquipmentMenuBoundary => designFrame != null ? designFrame :
        transform.Find("InventoryFrame_TEMP") as RectTransform ?? (RectTransform)transform;

    private void OnEnable()
    {
        if (bagGrid != null)
            bagGrid.DropBoundary = designFrame != null ? designFrame : transform.Find("InventoryFrame_TEMP") as RectTransform;

        var canvas = GetComponentInParent<Canvas>();
        ConfigurePixelCanvas(canvas);
        Canvas.willRenderCanvases += FitToScreen;
        FitToScreen();
        InventoryProvider.OnCurrentChanged += OnCurrentInventoryChanged;
        SubscribeInventory(Inventory);
        Refresh();
    }

    private void OnRectTransformDimensionsChange() => FitToScreen();

    private void ConfigurePixelCanvas(Canvas canvas)
    {
        // This prefab owns the sole child of its dedicated overlay Canvas in
        // the inventory scenes. Do not change a shared HUD/other team's Canvas.
        var controller = GetComponentInParent<InventoryToggle>();
        if (canvas == null || !canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay ||
            controller == null || controller.transform.parent != canvas.transform || canvas.transform.childCount != 1)
            return;
        canvas.pixelPerfect = true;
        var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
        }
        // Dynamic Text uses Canvas.scaleFactor when rasterizing its glyphs.
        // Match raster size and display size instead of magnifying a small atlas.
        canvas.scaleFactor = 1f;
    }

    private void FitToScreen()
    {
        var available = transform.parent as RectTransform;
        if (available == null) return;
        if (designFrame != null)
        {
            float fit = Mathf.Min(available.rect.width / 1920f, available.rect.height / 1080f);
            designFrame.localScale = Vector3.one * fit;
            designFrame.anchoredPosition = new Vector2(-.5f, 15f) * fit;
            return;
        }
        // Author in screen pixels: a parent CanvasScaler must not turn 16px
        // Korean text into an unreadable 12px glyph in a short Game view.
        Vector3 parentScale = available.lossyScale;
        float pixelsPerUnit = Mathf.Max(.001f, Mathf.Abs(parentScale.y));
        float scale = Mathf.Min(1f,
            available.rect.width * Mathf.Abs(parentScale.x) / Mathf.Max(1f, preferredPanelSize.x),
            available.rect.height * pixelsPerUnit / Mathf.Max(1f, preferredPanelSize.y));
        Vector3 target = Vector3.one * (scale / pixelsPerUnit);
        if ((transform.localScale - target).sqrMagnitude > .000001f)
            transform.localScale = target;
    }

    private void OnDisable()
    {
        Canvas.willRenderCanvases -= FitToScreen;
        InventoryProvider.OnCurrentChanged -= OnCurrentInventoryChanged;
        SubscribeInventory(null);
    }

    private void OnCurrentInventoryChanged(IInventory _)
    {
        if (SubscribeInventory(Inventory)) Refresh();
    }

    private bool SubscribeInventory(PlayerInventory inventory)
    {
        if (ReferenceEquals(subscribedInventory, inventory)) return false;

        if (!ReferenceEquals(subscribedInventory, null))
            subscribedInventory.OnInventoryChanged -= Refresh;
        subscribedInventory = inventory;
        if (subscribedInventory != null)
            subscribedInventory.OnInventoryChanged += Refresh;
        return true;
    }

    public void Refresh()
    {
        var inventory = Inventory;
        if (bagGrid != null)
            bagGrid.Refresh(inventory);
        if (pouchSlot != null)
            pouchSlot.Refresh(inventory);
    }
}
