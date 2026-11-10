public enum ShopResult
{
    Sold,
    Bought,
    NotSellable,
    OutOfStock,
    NotEnoughAcorns,
    BagFull,
    NoInventory,
    ItemMissing
}

public readonly struct ShopOutcome
{
    public readonly ShopResult Result;
    public readonly ItemData Item;
    public readonly int Price;

    public ShopOutcome(ShopResult result, ItemData item, int price)
    {
        Result = result;
        Item = item;
        Price = price;
    }

    public bool Success => Result == ShopResult.Sold || Result == ShopResult.Bought;
}

// 판매·구매 처리. 표시(UI)와 MonoBehaviour에 의존하지 않는다.
// 실패하면 인벤토리·도토리·재고를 바꾸지 않는다.
public sealed class ShopTransactions
{
    private readonly SettlementShop shop;

    public ShopTransactions(SettlementShop shop)
    {
        this.shop = shop;
    }

    // 1개를 판다. fromPouch면 볼주머니, 아니면 가방에서 꺼낸다.
    public ShopOutcome Sell(IInventory inventory, ItemData item, bool fromPouch)
    {
        if (inventory == null)
        {
            return new ShopOutcome(ShopResult.NoInventory, item, 0);
        }

        if (shop == null || item == null || !shop.IsSellable(item))
        {
            return new ShopOutcome(ShopResult.NotSellable, item, 0);
        }

        int price = shop.GetSellPrice(item);
        if (fromPouch)
        {
            if (!ReferenceEquals(inventory.GetPouch(), item))
            {
                return new ShopOutcome(ShopResult.ItemMissing, item, price);
            }

            inventory.ClearPouch();
        }
        else if (!inventory.Remove(item))
        {
            return new ShopOutcome(ShopResult.ItemMissing, item, price);
        }

        inventory.AddAcorns(price);
        return new ShopOutcome(ShopResult.Sold, item, price);
    }

    // 1개를 산다. 확인 순서: 재고 → 도토리 → 가방 공간.
    public ShopOutcome Buy(IInventory inventory, ShopCatalogEntry entry)
    {
        ItemData item = entry.item;
        if (inventory == null)
        {
            return new ShopOutcome(ShopResult.NoInventory, item, 0);
        }

        if (shop == null || item == null)
        {
            return new ShopOutcome(ShopResult.ItemMissing, item, 0);
        }

        int price = shop.GetBuyPrice(entry);
        if (ShopState.GetRemainingStock(entry) == 0)
        {
            return new ShopOutcome(ShopResult.OutOfStock, item, price);
        }

        if (inventory.Acorns < price)
        {
            return new ShopOutcome(ShopResult.NotEnoughAcorns, item, price);
        }

        if (!inventory.CanAdd(item))
        {
            return new ShopOutcome(ShopResult.BagFull, item, price);
        }

        if (!inventory.SpendAcorns(price))
        {
            return new ShopOutcome(ShopResult.NotEnoughAcorns, item, price);
        }

        if (!inventory.TryAdd(item))
        {
            // CanAdd를 통과했는데 실패한 예외 상황. 도토리를 되돌린다.
            inventory.AddAcorns(price);
            return new ShopOutcome(ShopResult.BagFull, item, price);
        }

        ShopState.AddPurchasedToday(SettlementShop.GetItemKey(item));
        return new ShopOutcome(ShopResult.Bought, item, price);
    }
}
