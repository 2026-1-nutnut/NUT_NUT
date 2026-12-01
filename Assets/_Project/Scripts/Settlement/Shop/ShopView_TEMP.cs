using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;

// Frame 1 uses a fixed design coordinate system inside a uniformly fitted stage.
public class ShopView_TEMP : MonoBehaviour, IShopView
{
    private const int Columns = 4;
    private const int RowsPerShelf = 3;
    private const float RowPitch = 251f;
    private readonly List<Button> tiles = new();
    private readonly List<VisualElement> shelves = new();
    private IReadOnlyList<ShopRowData> items;
    private PanelSettings settings;
    private VisualElement overlay, stage, more, details, speech;
    private Label itemName, itemInfo, balance, dayLabel, trendLabel, lineLabel, toast;
    private Button gear, material, sell, confirm, activeTab;
    private VisualElement boardShadow;
    private ScrollView catalog;
    private IVisualElementScheduledItem hideToast;
    private ShopCategory currentCategory;
    private ShopTab currentTab;
    private int selected = -1;
    private readonly DialogueTypewriter writer = new DialogueTypewriter();

    public event Action<ShopCategory> CategorySelected;
    public event Action<ShopTab> BuyTabSelected;
    public event Action<int> RowClicked;
    public event Action SellClicked;
    public event Action<int> BuyClicked;
    public event Action<int> DayDeltaClicked;
    public event Action CloseClicked;

    private void Build()
    {
        settings = ScriptableObject.CreateInstance<PanelSettings>();
        settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("ShopUI/ShopTheme");
        settings.scaleMode = PanelScaleMode.ConstantPixelSize;
        settings.sortingOrder = GetComponent<Canvas>().sortingOrder;

        var host = new GameObject("Shop Document");
        host.SetActive(false);
        host.transform.SetParent(transform, false);
        var document = host.AddComponent<UIDocument>();
        document.panelSettings = settings;
        document.visualTreeAsset = Resources.Load<VisualTreeAsset>("ShopUI/Shop");
        host.SetActive(true);
        VisualElement root = document.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        overlay = root.Q("overlay");
        stage = root.Q("stage");
        boardShadow = stage.Q(className: "board-shadow");
        root.RegisterCallback<GeometryChangedEvent>(e => Fit(e.newRect.size));
        Fit(root.contentRect.size);

        catalog = root.Q<ScrollView>("catalog");
        catalog.mouseWheelScrollSize = 70;
        EnableMouseDrag();
        more = root.Q("more");
        details = root.Q("details");
        itemName = root.Q<Label>("item-name");
        itemInfo = root.Q<Label>("item-info");
        balance = root.Q<Label>("balance");
        dayLabel = root.Q<Label>("day");
        trendLabel = root.Q<Label>("trend");
        speech = root.Q("speech");
        speech.RegisterCallback<ClickEvent>(e => writer.Complete());
        lineLabel = root.Q<Label>("line");
        toast = root.Q<Label>("toast");
        toast.style.display = DisplayStyle.None;
        gear = root.Q<Button>("gear");
        material = root.Q<Button>("material");
        sell = root.Q<Button>("sell");
        confirm = root.Q<Button>("confirm");
        gear.clicked += () => BuyTabSelected?.Invoke(ShopTab.Gear);
        material.clicked += () => BuyTabSelected?.Invoke(ShopTab.Material);
        sell.clicked += () => CategorySelected?.Invoke(ShopCategory.Sell);
        root.Q<Button>("special").SetEnabled(false);
        root.Q<Button>("previous").clicked += () => DayDeltaClicked?.Invoke(-1);
        root.Q<Button>("next").clicked += () => DayDeltaClicked?.Invoke(1);
        root.Q<Button>("close").clicked += () => CloseClicked?.Invoke();
        confirm.clicked += Confirm;
    }

    // ScrollView handles wheel and touch. Keep the original mouse-drag gesture as well.
    private void EnableMouseDrag()
    {
        Vector2 start = default;
        float initialOffset = 0;
        bool tracking = false;
        catalog.RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.pointerType != PointerType.mouse || e.button != 0) return;
            tracking = true;
            start = catalog.WorldToLocal(e.position);
            initialOffset = catalog.scrollOffset.y;
        }, TrickleDown.TrickleDown);
        catalog.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (!tracking || e.pointerType != PointerType.mouse || (e.pressedButtons & 1) == 0) return;
            float distance = start.y - catalog.WorldToLocal(e.position).y;
            if (!catalog.HasPointerCapture(e.pointerId))
            {
                if (Mathf.Abs(distance) < 8 || catalog.verticalScroller.highValue <= 0) return;
                catalog.CapturePointer(e.pointerId);
            }
            catalog.scrollOffset = new Vector2(0, initialOffset + distance);
            e.StopPropagation();
        }, TrickleDown.TrickleDown);
        catalog.RegisterCallback<PointerUpEvent>(e =>
        {
            if (e.pointerType != PointerType.mouse || e.button != 0) return;
            tracking = false;
            if (!catalog.HasPointerCapture(e.pointerId)) return;
            catalog.ReleasePointer(e.pointerId);
            e.StopPropagation();
        }, TrickleDown.TrickleDown);
    }

    private void Fit(Vector2 size)
    {
        if (size.x > 0 && size.y > 0)
            stage.style.scale = new Scale(Vector3.one * Mathf.Min(size.x / 1920f, size.y / 1080f));
    }

    private void OnDestroy()
    {
        if (settings != null) Destroy(settings);
    }

    public void SetOpen(bool open)
    {
        if (open && overlay == null) Build();
        if (overlay == null) return;
        overlay.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
        if (!open)
        {
            writer.Complete();
            hideToast?.Pause();
            toast.style.display = DisplayStyle.None;
            catalog.scrollOffset = Vector2.zero;
        }
    }

    public void ShowCategory(ShopCategory category, ShopTab tab)
    {
        bool buying = category == ShopCategory.Buy;
        if (category != currentCategory || tab != currentTab)
            catalog.scrollOffset = Vector2.zero;
        currentCategory = category;
        currentTab = tab;
        Button nextTab = buying ? (tab == ShopTab.Gear ? gear : material) : sell;
        if (activeTab != nextTab)
        {
            if (activeTab != null)
            {
                activeTab.RemoveFromClassList("active");
                activeTab.PlaceBehind(boardShadow);
            }
            activeTab = nextTab;
            activeTab.AddToClassList("active");
            activeTab.PlaceInFront(boardShadow);
        }
        confirm.text = buying ? "구매하기" : "판매하기";
    }

    public void ShowRows(IReadOnlyList<ShopRowData> data)
    {
        items = data;
        const int perShelf = Columns * RowsPerShelf;
        int shelfCount = Mathf.Max(1, (data.Count + perShelf - 1) / perShelf);
        while (shelves.Count < shelfCount)
        {
            var shelf = new VisualElement();
            shelf.AddToClassList("shelves");
            var rules = new VisualElement { pickingMode = PickingMode.Ignore };
            rules.AddToClassList("shelf-rules");
            shelf.Add(rules);
            catalog.Add(shelf);
            shelves.Add(shelf);
        }
        for (int i = 0; i < shelves.Count; i++)
        {
            int count = Mathf.Clamp(data.Count - i * perShelf, 0, perShelf);
            var shelf = shelves[i];
            shelf.style.display = i < shelfCount ? DisplayStyle.Flex : DisplayStyle.None;
            int rowCount = (count + Columns - 1) / Columns;
            float height = i + 1 < shelfCount ? RowsPerShelf * RowPitch : (rowCount - 1) * RowPitch + 220;
            shelf.style.height = Mathf.Max(i == 0 ? 725 : 0, height);
            shelf.style.overflow = Overflow.Hidden;
        }
        for (int i = 0; i < data.Count; i++)
        {
            if (i == tiles.Count) CreateTile(i, shelves[i / perShelf]);
            BindTile(tiles[i], data[i]);
        }
        for (int i = data.Count; i < tiles.Count; i++)
            tiles[i].style.display = DisplayStyle.None;
    }

    private void CreateTile(int index, VisualElement shelf)
    {
        var tile = new Button(() => RowClicked?.Invoke(index));
        tile.AddToClassList("tile");
        tile.EnableInClassList("last-column", index % Columns == Columns - 1);
        tile.style.marginBottom = RowPitch - 198f;
        var icon = new Label { name = "icon", pickingMode = PickingMode.Ignore };
        icon.AddToClassList("product-icon");
        icon.AddToClassList("fallback");
        tile.Add(icon);
        var price = new VisualElement { pickingMode = PickingMode.Ignore };
        price.AddToClassList("tile-price");
        var acorn = new VisualElement { pickingMode = PickingMode.Ignore };
        acorn.AddToClassList("acorn");
        price.Add(acorn);
        var number = new Label { name = "price", pickingMode = PickingMode.Ignore };
        number.AddToClassList("price");
        price.Add(number);
        tile.Add(price);
        shelf.Add(tile);
        tiles.Add(tile);
    }

    private static void BindTile(Button tile, ShopRowData item)
    {
        tile.style.display = DisplayStyle.Flex;
        tile.EnableInClassList("buy", item.isBuyRow);
        tile.EnableInClassList("unavailable", item.dimmed || item.soldOut);
        var icon = tile.Q<Label>("icon");
        icon.style.backgroundImage = item.icon != null ? new StyleBackground(item.icon) : StyleKeyword.None;
        icon.text = item.icon == null ? item.label : string.Empty;
        tile.Q<Label>("price").text = item.soldOut || item.dimmed ? item.stockText : item.priceText.Replace(" 도토리", "");
        tile.tooltip = item.label;
    }

    public void ShowSelection(int index, string summary, bool canSell)
    {
        if (selected >= 0 && selected < tiles.Count) tiles[selected].RemoveFromClassList("selected");
        selected = index;
        bool valid = items != null && index >= 0 && index < items.Count;
        confirm.SetEnabled(valid && canSell);
        details.style.display = valid ? DisplayStyle.Flex : DisplayStyle.None;
        if (!valid) return;
        tiles[index].AddToClassList("selected");
        ShopRowData item = items[index];
        itemName.text = item.label;
        itemInfo.text = (item.priceText + "  " + item.changeText).TrimEnd();
        if (!string.IsNullOrEmpty(item.stockText)) itemInfo.text += "\n" + item.stockText;
    }

    private void Confirm()
    {
        if (selected < 0 || items == null || selected >= items.Count) return;
        if (currentCategory == ShopCategory.Buy) BuyClicked?.Invoke(selected);
        else SellClicked?.Invoke();
    }

    private void Update()
    {
        if (overlay == null || overlay.style.display == DisplayStyle.None) return;
        writer.Tick(Time.unscaledDeltaTime);
        float remaining = catalog.contentContainer.layout.height - catalog.contentViewport.layout.height - catalog.scrollOffset.y;
        more.style.display = remaining > 1f ? DisplayStyle.Flex : DisplayStyle.None;
        if (remaining > 1f)
            more.style.translate = new Translate(0, 4f * Mathf.Sin(Time.unscaledTime * 4f));
    }

    public void ShowAcorns(int acorns) => balance.text = acorns.ToString("N0");

    public void ShowDay(int day, PriceTrend? trend)
    {
        dayLabel.text = $"Day {day}";
        trendLabel.text = trend switch {
            PriceTrend.Rising => "오늘 시세 ▲ 오름",
            PriceTrend.Falling => "오늘 시세 ▼ 내림",
            null => "오늘 시세 -",
            _ => "오늘 시세 － 유지"
        };
    }

    public void ShowDialogue(string line)
    {
        string formatted = Regex.Replace(line ?? string.Empty, @"(!+)[ \t]*(?=[^!\s])", "$1\n");
        writer.Begin(formatted, text => lineLabel.text = text);
        speech.style.display = string.IsNullOrEmpty(line) ? DisplayStyle.None : DisplayStyle.Flex;
    }

    public void ShowToast(string message, float seconds)
    {
        toast.text = message;
        toast.style.display = DisplayStyle.Flex;
        hideToast?.Pause();
        hideToast = toast.schedule.Execute(() => toast.style.display = DisplayStyle.None).StartingIn((long)(seconds * 1000));
    }
}
