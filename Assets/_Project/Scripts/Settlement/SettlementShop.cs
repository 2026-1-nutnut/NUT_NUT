using System;
using System.Collections.Generic;
using UnityEngine;

// 마을 상점의 가격 로직. 판매·구매 처리와 UI는 Step 4.
// 현재 Day는 외부에서 SetDay로만 받는다(TownDayFlow가 GameManager의 날짜로 맞춘다).
public class SettlementShop : MonoBehaviour
{
    private static readonly IReadOnlyList<ShopCatalogEntry> EmptyEntries = new ShopCatalogEntry[0];

    [Tooltip("오름/내림/유지 시세 테이블을 하나씩 넣는다.")]
    [SerializeField] private ScrapPriceTable[] priceTables;
    [SerializeField] private ShopCatalog catalog;
    [Tooltip("일자별 시세·구매가를 재현하기 위한 고정 시드.")]
    [SerializeField] private int priceSeed = 20260101;
    [SerializeField, Min(1)] private int day = 1;
    [Tooltip("구매가 변동폭(±). 원가 기준.")]
    [SerializeField, Range(0f, 1f)] private float buyPriceVariance = 0.15f;
    [Tooltip("장비 되팔기 비율(카탈로그 원가 기준).")]
    [SerializeField, Range(0f, 1f)] private float gearSellRatio = 0.6f;
    [Tooltip("0 이상이면 선택 로직을 무시하고 그 인덱스의 테이블을 쓴다(테스트용). -1이면 사용 안 함.")]
    [SerializeField] private int debugForceTableIndex = -1;

    private bool warnedMissingTables;

    public event Action OnPricesChanged;

    public int Day => day;
    public int PriceSeed => priceSeed;
    public float BuyPriceVariance => buyPriceVariance;
    public float GearSellRatio => gearSellRatio;
    public ShopCatalog Catalog => catalog;
    public int PriceTableCount => priceTables != null ? priceTables.Length : 0;

    public ScrapPriceTable CurrentTable
    {
        get
        {
            int count = PriceTableCount;
            if (count == 0)
            {
                return null;
            }

            int index = debugForceTableIndex >= 0 && debugForceTableIndex < count
                ? debugForceTableIndex
                : ScrapPricing.SelectTableIndex(priceSeed, day, count);
            return priceTables[index];
        }
    }

    public void SetDay(int newDay)
    {
        newDay = Mathf.Max(1, newDay);
        // 외부(GameManager 연결 등)에서 호출해도 상점 정적 상태(Day, 오늘 구매 수량)가 함께 바뀐다.
        ShopState.SetDay(newDay);
        if (newDay == day)
        {
            return;
        }

        day = newDay;
        OnPricesChanged?.Invoke();
    }

    public int GetSellPrice(ItemData item)
    {
        if (item == null)
        {
            return 0;
        }

        // The village shop pays a fixed number of acorns for each river species.
        if (item is TownFishItem) return item.baseValue;

        if (item.category == ItemCategory.Gear)
        {
            return catalog != null && catalog.TryGetEntry(item, out ShopCatalogEntry entry)
                ? ScrapPricing.CalculateGearSellPrice(entry.price, gearSellRatio)
                : 0;
        }

        return ScrapPricing.CalculateSellPrice(item, CurrentTable);
    }

    public bool IsSellable(ItemData item)
    {
        if (item == null)
        {
            return false;
        }

        if (item.category != ItemCategory.Gear)
        {
            return true;
        }

        return catalog != null && catalog.TryGetEntry(item, out _);
    }

    public int GetBuyPrice(ShopCatalogEntry entry)
    {
        if (entry.item == null)
        {
            return 0;
        }

        return ScrapPricing.CalculateBuyPrice(entry.price, priceSeed, day, GetItemKey(entry.item), buyPriceVariance);
    }

    public IReadOnlyList<ShopCatalogEntry> GetEntries(ShopTab tab)
    {
        return catalog != null ? catalog.GetEntries(tab) : EmptyEntries;
    }

    // 구매가 계산용 키. ItemData.id, 비어 있으면 에셋 이름.
    public static string GetItemKey(ItemData item)
    {
        if (item == null)
        {
            return string.Empty;
        }

        return string.IsNullOrEmpty(item.id) ? item.name : item.id;
    }

    private void Awake()
    {
        // 씬을 다시 로드해도 Day가 유지되도록 ShopState에 저장된 Day를 따른다. 없으면 인스펙터 Day를 기록한다.
        if (ShopState.HasDay)
        {
            if (day != ShopState.Day)
            {
                day = ShopState.Day;
                OnPricesChanged?.Invoke();
            }
        }
        else
        {
            ShopState.SetDay(day);
        }

        WarnIfMissingTables();
    }

    private void OnValidate()
    {
        day = Mathf.Max(1, day);
        warnedMissingTables = false;
        if (!WarnIfMissingTables())
        {
            ValidateTrendCoverage();
        }
    }

    // priceTables가 비어 있으면 경고를 한 번 남기고 true를 반환한다.
    private bool WarnIfMissingTables()
    {
        if (PriceTableCount > 0)
        {
            return false;
        }

        if (!warnedMissingTables)
        {
            warnedMissingTables = true;
            Debug.LogWarning($"[SettlementShop] priceTables가 비어 있습니다. 장비 외 아이템 판매가는 0이 됩니다. ({name})", this);
        }

        return true;
    }

    private void ValidateTrendCoverage()
    {
        int rising = 0;
        int falling = 0;
        int steady = 0;
        int nulls = 0;
        foreach (ScrapPriceTable table in priceTables)
        {
            if (table == null)
            {
                nulls++;
                continue;
            }

            switch (table.trend)
            {
                case PriceTrend.Rising: rising++; break;
                case PriceTrend.Falling: falling++; break;
                case PriceTrend.Steady: steady++; break;
            }
        }

        if (nulls > 0 || rising != 1 || falling != 1 || steady != 1)
        {
            Debug.LogWarning(
                $"[SettlementShop] priceTables에 오름/내림/유지가 각각 하나씩 있어야 합니다. " +
                $"(Rising {rising}, Falling {falling}, Steady {steady}, 빈 칸 {nulls}) ({name})", this);
        }
    }
}
