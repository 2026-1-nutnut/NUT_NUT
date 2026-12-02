using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct ShopCatalogEntry
{
    public ItemData item;
    [Tooltip("원가. 실제 구매가는 SettlementShop.GetBuyPrice가 날짜별로 변동시킨다.")]
    [Min(0)] public int price;
    public ShopTab tab;
    [Tooltip("하루 구매 가능 수량. 0이면 무제한. 소모·리필은 Step 4.")]
    [Min(0)] public int dailyStock;
}

[CreateAssetMenu(fileName = "NewShopCatalog", menuName = "NutNut/Shop/Shop Catalog")]
public class ShopCatalog : ScriptableObject
{
    public ShopCatalogEntry[] entries;

    public IReadOnlyList<ShopCatalogEntry> GetEntries(ShopTab tab)
    {
        var result = new List<ShopCatalogEntry>();
        if (entries == null)
        {
            return result;
        }

        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].item != null && entries[i].tab == tab)
            {
                result.Add(entries[i]);
            }
        }

        return result;
    }

    public bool TryGetEntry(ItemData item, out ShopCatalogEntry entry)
    {
        if (item != null && entries != null)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].item == item)
                {
                    entry = entries[i];
                    return true;
                }
            }
        }

        entry = default;
        return false;
    }

    private void OnValidate()
    {
        if (entries == null)
        {
            return;
        }

        for (int i = 0; i < entries.Length; i++)
        {
            entries[i].price = Mathf.Max(0, entries[i].price);
            entries[i].dailyStock = Mathf.Max(0, entries[i].dailyStock);
        }
    }
}
