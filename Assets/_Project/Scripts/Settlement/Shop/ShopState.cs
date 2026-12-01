using System;
using System.Collections.Generic;
using UnityEngine;

// 상점의 정적 상태. 현재 Day와 오늘 아이템별 구매 수량을 보관한다.
// 정적이므로 03_Settlement 씬을 다시 로드해도 유지되고, Play를 시작할 때마다 초기화된다.
public static class ShopState
{
    private static readonly Dictionary<string, int> PurchasedToday = new Dictionary<string, int>();
    private static int day;

    // Day가 실제로 바뀔 때만 발생한다(구매 수량은 이미 비워진 상태).
    public static event Action<int> OnDayChanged;

    // SetDay가 한 번이라도 호출되었는지. false면 SettlementShop의 인스펙터 Day를 그대로 쓴다.
    public static bool HasDay => day > 0;
    public static int Day => day;
    internal static IReadOnlyDictionary<string, int> Purchases => PurchasedToday;

    internal static void Restore(int savedDay, TownCheckpoint.Counter[] purchases)
    {
        day = savedDay;
        PurchasedToday.Clear();
        foreach (var entry in purchases) AddPurchasedToday(entry.key, entry.value);
    }

    public static void SetDay(int newDay)
    {
        newDay = Mathf.Max(1, newDay);
        if (newDay == day)
        {
            return;
        }

        day = newDay;
        // 날짜가 바뀌면 재고가 리필된다.
        PurchasedToday.Clear();
        OnDayChanged?.Invoke(day);
    }

    public static int GetPurchasedToday(string itemKey)
    {
        if (string.IsNullOrEmpty(itemKey))
        {
            return 0;
        }

        return PurchasedToday.TryGetValue(itemKey, out int count) ? count : 0;
    }

    public static void AddPurchasedToday(string itemKey, int amount = 1)
    {
        if (string.IsNullOrEmpty(itemKey) || amount <= 0)
        {
            return;
        }

        PurchasedToday[itemKey] = GetPurchasedToday(itemKey) + amount;
    }

    // 남은 재고. dailyStock이 0이면 무제한(-1)을 돌려준다.
    public static int GetRemainingStock(ShopCatalogEntry entry)
    {
        if (entry.dailyStock <= 0)
        {
            return -1;
        }

        int purchased = GetPurchasedToday(SettlementShop.GetItemKey(entry.item));
        return Mathf.Max(0, entry.dailyStock - purchased);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        day = 0;
        PurchasedToday.Clear();
        OnDayChanged = null;
    }
}
