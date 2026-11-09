using System.Collections.Generic;
using System.Text;
using UnityEngine;

// TEMP: Step 2 가격 로직 확인용 임시 컴포넌트. 상점 UI가 생기면 삭제한다.
public class SettlementShopDebug_TEMP : MonoBehaviour
{
    [SerializeField] private SettlementShop shop;
    [SerializeField] private ItemData[] sampleItems;
    [SerializeField, Min(1)] private int logDays = 21;

    [ContextMenu("Log Prices")]
    private void LogPrices()
    {
        if (!TryGetShop())
        {
            return;
        }

        int originalDay = shop.Day;
        var trendCounts = new Dictionary<PriceTrend, int>
        {
            { PriceTrend.Rising, 0 },
            { PriceTrend.Falling, 0 },
            { PriceTrend.Steady, 0 }
        };

        var sb = new StringBuilder();
        sb.AppendLine($"[ShopDebug_TEMP] Log Prices (seed {shop.PriceSeed}, days 1~{logDays}, variance ±{shop.BuyPriceVariance:0.##}, gearRatio {shop.GearSellRatio:0.##})");

        for (int d = 1; d <= logDays; d++)
        {
            shop.SetDay(d);
            ScrapPriceTable table = shop.CurrentTable;
            if (table != null)
            {
                trendCounts[table.trend]++;
            }

            sb.AppendLine($"Day {shop.Day,2} | {(table != null ? table.trend.ToString() : "(none)")} ({(table != null ? table.name : "-")})");

            if (sampleItems != null)
            {
                foreach (ItemData item in sampleItems)
                {
                    if (item == null)
                    {
                        continue;
                    }

                    string mult = item.category == ItemCategory.Gear
                        ? $"gear x{shop.GearSellRatio:0.##}"
                        : $"x{(table != null ? table.GetMultiplier(item.category) : 0f):0.##}";
                    string sell = shop.IsSellable(item) ? shop.GetSellPrice(item).ToString() : "판매불가";
                    sb.AppendLine($"    SELL {item.name} / {item.category} / base {item.baseValue} / {mult} / 판매가 {sell}");
                }
            }

            AppendCatalogLines(sb, ShopTab.Gear);
            AppendCatalogLines(sb, ShopTab.Material);
        }

        shop.SetDay(originalDay);
        sb.AppendLine($"Summary: Rising {trendCounts[PriceTrend.Rising]}, Falling {trendCounts[PriceTrend.Falling]}, Steady {trendCounts[PriceTrend.Steady]} (Day 복구 -> {shop.Day})");
        Debug.Log(sb.ToString(), this);
    }

    [ContextMenu("Check Determinism")]
    private void CheckDeterminism()
    {
        if (!TryGetShop())
        {
            return;
        }

        int failures = 0;
        int checks = 0;
        var sb = new StringBuilder();
        var entries = new List<ShopCatalogEntry>(shop.GetEntries(ShopTab.Gear));
        entries.AddRange(shop.GetEntries(ShopTab.Material));

        for (int d = 1; d <= logDays; d++)
        {
            int a = ScrapPricing.SelectTableIndex(shop.PriceSeed, d, shop.PriceTableCount);
            int b = ScrapPricing.SelectTableIndex(shop.PriceSeed, d, shop.PriceTableCount);
            checks++;
            if (a != b)
            {
                failures++;
                sb.AppendLine($"  FAIL table Day {d}: {a} != {b}");
            }

            foreach (ShopCatalogEntry entry in entries)
            {
                string key = SettlementShop.GetItemKey(entry.item);
                int p1 = ScrapPricing.CalculateBuyPrice(entry.price, shop.PriceSeed, d, key, shop.BuyPriceVariance);
                int p2 = ScrapPricing.CalculateBuyPrice(entry.price, shop.PriceSeed, d, key, shop.BuyPriceVariance);
                checks++;
                if (p1 != p2)
                {
                    failures++;
                    sb.AppendLine($"  FAIL buy Day {d} {key}: {p1} != {p2}");
                }
            }
        }

        string result = failures == 0 ? "PASS" : "FAIL";
        Debug.Log($"[ShopDebug_TEMP] Check Determinism {result}: days 1~{logDays}, {checks} checks, {failures} failures\n{sb}", this);
    }

    private void AppendCatalogLines(StringBuilder sb, ShopTab tab)
    {
        foreach (ShopCatalogEntry entry in shop.GetEntries(tab))
        {
            int buy = shop.GetBuyPrice(entry);
            float percent = entry.price > 0 ? buy * 100f / entry.price : 0f;
            string stock = entry.dailyStock == 0 ? "무제한(0)" : entry.dailyStock.ToString();
            sb.AppendLine($"    BUY  [{tab}] {entry.item.name} / 원가 {entry.price} / 구매가 {buy} ({percent:0.0}%) / dailyStock {stock}");
        }
    }

    private bool TryGetShop()
    {
        if (shop == null)
        {
            shop = GetComponent<SettlementShop>();
        }

        if (shop == null)
        {
            Debug.LogWarning("[ShopDebug_TEMP] SettlementShop이 연결되지 않았습니다.", this);
            return false;
        }

        return true;
    }
}
