using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 상점 로직. 열기/닫기, 탭 상태, 목록 만들기, 거래 호출, 대사 선택, 뷰 갱신을 맡는다.
// 표시는 IShopView로만 부르므로 ShopView_TEMP를 다른 구현으로 바꿔도 이 파일은 그대로 둔다.
[DefaultExecutionOrder(100)]
public class ShopController : MonoBehaviour
{
    [SerializeField] private SettlementShop shop;
    [SerializeField] private ShopDialogueSet dialogue;
    [Tooltip("IShopView를 구현한 컴포넌트(지금은 ShopView_TEMP).")]
    [SerializeField] private MonoBehaviour view;
    [Tooltip("상점 상호작용 지점(InteractPoint_Shop). E 상호작용으로 연다.")]
    [SerializeField] private TownInteractable shopPoint;
    [SerializeField] private CapsuleCollider shopkeeper;
    [Tooltip("상점을 열 때 카메라가 지금 시점에서 비버 쪽으로 부드럽게 이동하는 시간(초). 다 이동한 뒤 상점 UI가 뜬다. 0이면 바로 바뀐다.")]
    [SerializeField, Min(0f)] private float cameraMoveSeconds = 1.2f;
    private readonly ShopkeeperCameraShot cameraShot = new ShopkeeperCameraShot();

    [Header("시스템 메시지 (가방 가득 전용)")]
    [SerializeField] private string bagFullMessage = "가방이 가득 찼습니다!";
    [SerializeField, Min(0.1f)] private float bagFullMessageSeconds = 2f;

    [Header("TEMP 디버그")]
    [Tooltip("TEMP: P 키로 어디서든 상점을 열고 닫는다.")]
    [SerializeField] private bool debugToggleKey = true;

    private readonly List<SellRow> sellRows = new List<SellRow>();
    private readonly List<ShopCatalogEntry> buyEntries = new List<ShopCatalogEntry>();
    private readonly List<ShopRowData> rowData = new List<ShopRowData>();

    private IShopView shopView;
    private ShopTransactions transactions;
    private AudioClip transactionSound;
    private AudioClip beaverSound;
    private IInventory subscribedInventory;
    private bool isOpen;
    // 카메라가 다 이동해 상점 UI를 띄웠는지. isOpen이어도 카메라 이동 중에는 false다.
    private bool viewShown;
    private bool holdsLock;
    private ShopCategory category = ShopCategory.Buy;
    private ShopTab buyTab = ShopTab.Gear;
    private ItemData selectedItem;
    private bool selectedFromPouch;
    private int selectedBuyIndex = -1;

    public bool IsOpen => isOpen;

    private struct SellRow
    {
        public ItemData item;
        public bool fromPouch;
        public int count;
    }

    public void Open()
    {
        if (isOpen || !EnsureReady())
        {
            return;
        }

        isOpen = true;
        if (!holdsLock)
        {
            holdsLock = true;
            TownInputLock.Lock();
        }

        category = ShopCategory.Buy;
        buyTab = ShopTab.Gear;
        ClearSelection();
        viewShown = false;
        // 카메라가 비버 쪽으로 다 이동한 뒤 LateUpdate에서 상점 UI를 띄운다.
        cameraShot.Begin(Camera.main, shopkeeper, cameraMoveSeconds);
        if (cameraShot.IsSettled)
        {
            ShowView();
        }
    }

    private void ShowView()
    {
        viewShown = true;
        shopView.SetOpen(true);
        Say(ShopSituation.Opening, null);
        RefreshAll();
    }

    public void Close()
    {
        if (!isOpen)
        {
            return;
        }

        isOpen = false;
        viewShown = false;
        cameraShot.End();
        ClearSelection();
        if (shopView != null)
        {
            shopView.ShowDialogue(string.Empty);
            shopView.SetOpen(false);
        }

        ReleaseLock();
    }

    public void Toggle()
    {
        if (isOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    private void Awake()
    {
        transactionSound = Resources.Load<AudioClip>("ShopTransaction");
        beaverSound = Resources.Load<AudioClip>("sfx_beaver");
        shopView = view as IShopView;
        if (view != null && shopView == null)
        {
            Debug.LogWarning($"[Shop] view({view.GetType().Name})가 IShopView를 구현하지 않습니다.", this);
        }

        transactions = new ShopTransactions(shop);
    }

    private void Start()
    {
        if (shopkeeper == null) return;

        TownNpcMarker.Create(shopkeeper.transform, TownNpcMarker.ConversationColor,
            () => this != null && isActiveAndEnabled &&
                  (TownTutorialDay1.InProgress || (shopPoint != null && shopPoint.isActiveAndEnabled)));
    }

    private void OnEnable()
    {
        if (shopView != null)
        {
            shopView.CategorySelected += HandleCategorySelected;
            shopView.BuyTabSelected += HandleBuyTabSelected;
            shopView.RowClicked += HandleRowClicked;
            shopView.SellClicked += HandleSellClicked;
            shopView.BuyClicked += HandleBuyClicked;
            shopView.DayDeltaClicked += HandleDayDelta;
            shopView.CloseClicked += Close;
            shopView.SetOpen(false);
        }

        if (shopPoint != null)
        {
            shopPoint.OnInteracted += HandleInteracted;
        }

        if (shop != null)
        {
            shop.OnPricesChanged += HandlePricesChanged;
        }

        InventoryProvider.OnCurrentChanged += HandleInventoryProviderChanged;
        SubscribeInventory(InventoryProvider.Current);
    }

    private void OnDisable()
    {
        // 열린 채로 비활성/파괴되면 잠금을 푼다.
        Close();
        ReleaseLock();

        if (shopView != null)
        {
            shopView.CategorySelected -= HandleCategorySelected;
            shopView.BuyTabSelected -= HandleBuyTabSelected;
            shopView.RowClicked -= HandleRowClicked;
            shopView.SellClicked -= HandleSellClicked;
            shopView.BuyClicked -= HandleBuyClicked;
            shopView.DayDeltaClicked -= HandleDayDelta;
            shopView.CloseClicked -= Close;
        }

        if (shopPoint != null)
        {
            shopPoint.OnInteracted -= HandleInteracted;
        }

        if (shop != null)
        {
            shop.OnPricesChanged -= HandlePricesChanged;
        }

        InventoryProvider.OnCurrentChanged -= HandleInventoryProviderChanged;
        SubscribeInventory(null);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (debugToggleKey && keyboard.pKey.wasPressedThisFrame && KeyboardBindings.AllowsDebugShortcut(Key.P))
        {
            Toggle();
        }
        else if (isOpen && keyboard.escapeKey.wasPressedThisFrame && !DebugPanel_TEMP.BlocksEscape)
        {
            // TEMP 디버그 패널이 열려 있으면 Esc는 디버그 패널이 먼저 닫는다.
            Close();
        }
    }

    private void LateUpdate()
    {
        if (!isOpen) return;
        cameraShot.Advance(Time.unscaledDeltaTime);
        cameraShot.Frame();
        if (!viewShown && cameraShot.IsSettled) ShowView();
    }

    private bool EnsureReady()
    {
        if (shopView == null || shop == null || dialogue == null)
        {
            Debug.LogWarning("[Shop] SettlementShop, ShopDialogueSet, 뷰 중 연결되지 않은 것이 있어 상점을 열 수 없습니다.", this);
            return false;
        }

        return true;
    }

    private void ReleaseLock()
    {
        if (!holdsLock)
        {
            return;
        }

        holdsLock = false;
        TownInputLock.Unlock();
    }

    private void HandleInteracted(TownInteractable _)
    {
        bool wasOpen = isOpen;
        Open();
        if (!wasOpen && isOpen && beaverSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySfx(beaverSound, .65f);
    }

    private void HandleCategorySelected(ShopCategory newCategory)
    {
        if (!isOpen)
        {
            return;
        }

        category = newCategory;
        ClearSelection();
        RefreshAll();
    }

    private void HandleBuyTabSelected(ShopTab tab)
    {
        if (!isOpen)
        {
            return;
        }

        category = ShopCategory.Buy;
        buyTab = tab;
        ClearSelection();
        RefreshAll();
    }

    private void HandleRowClicked(int index)
    {
        if (isOpen && category == ShopCategory.Buy && index >= 0 && index < buyEntries.Count)
        {
            selectedBuyIndex = index;
            selectedItem = buyEntries[index].item;
            RefreshSelection();
            return;
        }

        if (!isOpen || category != ShopCategory.Sell || index < 0 || index >= sellRows.Count)
        {
            return;
        }

        SellRow row = sellRows[index];
        if (!shop.IsSellable(row.item))
        {
            // 판매 불가 행은 선택하지 않고 두더지가 거절한다.
            Say(ShopSituation.NotSellable, row.item);
            return;
        }

        selectedItem = row.item;
        selectedFromPouch = row.fromPouch;
        RefreshSelection();
    }

    private void HandleSellClicked()
    {
        if (!isOpen || category != ShopCategory.Sell || selectedItem == null)
        {
            return;
        }

        ShopOutcome outcome = transactions.Sell(InventoryProvider.Current, selectedItem, selectedFromPouch);
        switch (outcome.Result)
        {
            case ShopResult.Sold:
                PlayTransactionSound();
                Say(dialogue.GetSellSituation(outcome.Item), outcome.Item);
                break;
            case ShopResult.NotSellable:
                Say(ShopSituation.NotSellable, outcome.Item);
                break;
        }

        Debug.Log($"[Shop] Sell {ItemName(outcome.Item)}{(selectedFromPouch ? " (볼주머니)" : string.Empty)}: {outcome.Result}, +{(outcome.Success ? outcome.Price : 0)} 도토리");
        RefreshAll();
    }

    private void HandleBuyClicked(int index)
    {
        if (!isOpen || category != ShopCategory.Buy || index < 0 || index >= buyEntries.Count)
        {
            return;
        }

        ShopOutcome outcome = transactions.Buy(InventoryProvider.Current, buyEntries[index]);
        switch (outcome.Result)
        {
            case ShopResult.Bought:
                PlayTransactionSound();
                Say(ShopSituation.Buy, outcome.Item);
                break;
            case ShopResult.OutOfStock:
                Say(ShopSituation.OutOfStock, outcome.Item);
                break;
            case ShopResult.NotEnoughAcorns:
                Say(ShopSituation.NotEnoughAcorns, outcome.Item);
                break;
            case ShopResult.BagFull:
                Say(ShopSituation.BagFull, outcome.Item);
                shopView.ShowToast(bagFullMessage, bagFullMessageSeconds);
                break;
        }

        Debug.Log($"[Shop] Buy {ItemName(outcome.Item)}: {outcome.Result}, price {outcome.Price}");
        RefreshAll();
    }

    private void PlayTransactionSound()
    {
        if (transactionSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySfx(transactionSound);
    }

    private void HandleDayDelta(int delta)
    {
        if (shop != null)
        {
            shop.SetDay(shop.Day + delta);
        }
    }

    private void HandlePricesChanged()
    {
        if (isOpen)
        {
            RefreshAll();
        }
    }

    private void HandleInventoryProviderChanged(IInventory inventory)
    {
        SubscribeInventory(inventory);
        if (isOpen)
        {
            RefreshAll();
        }
    }

    private void HandleInventoryChanged()
    {
        if (isOpen)
        {
            RefreshAll();
        }
    }

    private void SubscribeInventory(IInventory inventory)
    {
        if (ReferenceEquals(subscribedInventory, inventory))
        {
            return;
        }

        if (subscribedInventory != null)
        {
            subscribedInventory.OnInventoryChanged -= HandleInventoryChanged;
        }

        subscribedInventory = inventory;
        if (subscribedInventory != null)
        {
            subscribedInventory.OnInventoryChanged += HandleInventoryChanged;
        }
    }

    private void Say(ShopSituation situation, ItemData item)
    {
        if (shopView != null && dialogue != null)
        {
            shopView.ShowDialogue(dialogue.Pick(situation, item));
        }
    }

    private void ClearSelection()
    {
        selectedBuyIndex = -1;
        selectedItem = null;
        selectedFromPouch = false;
    }

    private void RefreshAll()
    {
        if (shopView == null || shop == null)
        {
            return;
        }

        IInventory inventory = InventoryProvider.Current;
        shopView.ShowCategory(category, buyTab);
        shopView.ShowAcorns(inventory != null ? inventory.Acorns : 0);
        ScrapPriceTable table = shop.CurrentTable;
        shopView.ShowDay(shop.Day, table != null ? table.trend : (PriceTrend?)null);

        if (category == ShopCategory.Sell)
        {
            BuildSellRows(inventory);
        }
        else
        {
            BuildBuyRows();
        }

        shopView.ShowRows(rowData);
        RefreshSelection();
    }

    private void BuildSellRows(IInventory inventory)
    {
        sellRows.Clear();
        rowData.Clear();
        buyEntries.Clear();
        if (inventory == null)
        {
            return;
        }

        IReadOnlyList<ItemData> items = inventory.GetItems();
        if (items != null)
        {
            for (int i = 0; i < items.Count; i++)
            {
                AddSellItem(items[i], false);
            }
        }

        ItemData pouch = inventory.GetPouch();
        if (pouch != null)
        {
            AddSellItem(pouch, true);
        }

        for (int i = 0; i < sellRows.Count; i++)
        {
            SellRow row = sellRows[i];
            bool sellable = shop.IsSellable(row.item);
            string name = (row.fromPouch ? "[볼주머니] " : string.Empty) + ItemName(row.item)
                + (row.count > 1 ? $" x{row.count}" : string.Empty);
            rowData.Add(new ShopRowData
            {
                label = name,
                priceText = sellable ? $"{shop.GetSellPrice(row.item)} 도토리" : "-",
                changeText = string.Empty,
                change = ShopPriceChange.Same,
                stockText = sellable ? string.Empty : "판매 불가",
                dimmed = !sellable,
                soldOut = false,
                isBuyRow = false,
                icon = row.item.icon
            });
        }
    }

    private void AddSellItem(ItemData item, bool fromPouch)
    {
        if (item == null)
        {
            return;
        }

        if (ShopGrouping.CanGroup(item))
        {
            for (int i = 0; i < sellRows.Count; i++)
            {
                if (sellRows[i].item == item && sellRows[i].fromPouch == fromPouch)
                {
                    SellRow grouped = sellRows[i];
                    grouped.count++;
                    sellRows[i] = grouped;
                    return;
                }
            }
        }

        sellRows.Add(new SellRow { item = item, fromPouch = fromPouch, count = 1 });
    }

    private void BuildBuyRows()
    {
        sellRows.Clear();
        rowData.Clear();
        buyEntries.Clear();
        buyEntries.AddRange(shop.GetEntries(buyTab));

        for (int i = 0; i < buyEntries.Count; i++)
        {
            ShopCatalogEntry entry = buyEntries[i];
            int price = shop.GetBuyPrice(entry);
            int remaining = ShopState.GetRemainingStock(entry);
            ShopPriceChange change = ShopPriceChange.Same;
            string changeText = "－";
            if (entry.price > 0 && price != entry.price)
            {
                int percent = Mathf.RoundToInt(Mathf.Abs(price - entry.price) * 100f / entry.price);
                change = price > entry.price ? ShopPriceChange.Up : ShopPriceChange.Down;
                changeText = percent == 0 ? "－" : (change == ShopPriceChange.Up ? "▲" : "▼") + percent + "%";
                if (percent == 0)
                {
                    change = ShopPriceChange.Same;
                }
            }

            string stockText = remaining < 0 ? string.Empty : remaining == 0 ? "품절" : $"남은 수량 {remaining}";
            rowData.Add(new ShopRowData
            {
                label = ItemName(entry.item),
                priceText = $"{price} 도토리",
                changeText = changeText,
                change = change,
                stockText = stockText,
                dimmed = false,
                soldOut = remaining == 0,
                isBuyRow = true,
                icon = entry.item.icon
            });
        }
    }

    private void RefreshSelection()
    {
        if (shopView == null)
        {
            return;
        }

        if (category == ShopCategory.Buy)
        {
            bool valid = selectedBuyIndex >= 0 && selectedBuyIndex < buyEntries.Count
                && buyEntries[selectedBuyIndex].item == selectedItem;
            if (!valid) ClearSelection();
            shopView.ShowSelection(selectedBuyIndex, string.Empty, valid);
            return;
        }

        int index = -1;
        if (category == ShopCategory.Sell && selectedItem != null)
        {
            for (int i = 0; i < sellRows.Count; i++)
            {
                if (sellRows[i].item == selectedItem && sellRows[i].fromPouch == selectedFromPouch)
                {
                    index = i;
                    break;
                }
            }

            // 다 팔려서 행이 없어지면 선택을 푼다.
            if (index < 0)
            {
                ClearSelection();
            }
        }

        if (index < 0)
        {
            shopView.ShowSelection(-1, string.Empty, false);
            return;
        }

        string summary = $"{(selectedFromPouch ? "[볼주머니] " : string.Empty)}{ItemName(selectedItem)} — {shop.GetSellPrice(selectedItem)} 도토리";
        shopView.ShowSelection(index, summary, true);
    }

    private static string ItemName(ItemData item)
    {
        if (item == null)
        {
            return "(없음)";
        }

        return string.IsNullOrEmpty(item.displayName) ? item.name : item.displayName;
    }
}
