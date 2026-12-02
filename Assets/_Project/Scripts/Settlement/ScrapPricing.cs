using System;

// 상점 가격 계산(순수 C#). 같은 입력이면 실행·씬 로드와 무관하게 항상 같은 결과를 낸다.
// UnityEngine.Random / HashCode.Combine / string.GetHashCode 는 사용하지 않는다.
public static class ScrapPricing
{
    private const uint TableSalt = 0x5EED7AB1u;
    private const uint BuyPriceSalt = 0xB0B5A1E5u;

    public static int SelectTableIndex(int seed, int day, int tableCount)
    {
        if (tableCount <= 0)
        {
            return -1;
        }

        if (day < 1)
        {
            day = 1;
        }

        var random = new Random(ToRandomSeed(Mix(Mix((uint)seed, TableSalt), (uint)day)));
        return random.Next(tableCount);
    }

    // 장비가 아닌 아이템의 고물상 매입가.
    public static int CalculateSellPrice(ItemData item, ScrapPriceTable table)
    {
        if (item == null || table == null)
        {
            return 0;
        }

        double value = (double)item.baseValue * table.GetMultiplier(item.category);
        return ClampToNonNegativeInt(Math.Round(value, MidpointRounding.AwayFromZero));
    }

    // 상점 판매 물품의 당일 구매가. 원가 기준으로 매일 새로 계산하며 누적되지 않는다.
    public static int CalculateBuyPrice(int basePrice, int seed, int day, string itemKey, float variance)
    {
        if (basePrice <= 0)
        {
            return 0;
        }

        if (day < 1)
        {
            day = 1;
        }

        double v = variance;
        if (double.IsNaN(v) || v < 0d)
        {
            v = 0d;
        }
        else if (v > 1d)
        {
            v = 1d;
        }

        uint h = Mix((uint)seed, BuyPriceSalt);
        h = Mix(h, (uint)day);
        h = Mix(h, Fnv1a32(itemKey));

        var random = new Random(ToRandomSeed(h));
        double r = (random.NextDouble() * 2d - 1d) * v;
        double price = Math.Round(basePrice * (1d + r), MidpointRounding.AwayFromZero);
        return Math.Max(1, ClampToNonNegativeInt(price));
    }

    // 장비 되팔기 가격 = 원가 × ratio.
    public static int CalculateGearSellPrice(int basePrice, float ratio)
    {
        double value = (double)basePrice * ratio;
        return ClampToNonNegativeInt(Math.Round(value, MidpointRounding.AwayFromZero));
    }

    // 결정적 문자열 해시 (FNV-1a 32비트).
    public static uint Fnv1a32(string text)
    {
        unchecked
        {
            uint hash = 2166136261u;
            if (text == null)
            {
                return hash;
            }

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                hash ^= (byte)(c & 0xFF);
                hash *= 16777619u;
                hash ^= (byte)(c >> 8);
                hash *= 16777619u;
            }

            return hash;
        }
    }

    // 두 값을 섞은 뒤 murmur3 finalizer 로 비트를 고르게 퍼뜨린다(인접 day 값 쏠림 방지).
    private static uint Mix(uint a, uint b)
    {
        unchecked
        {
            uint h = a ^ (b * 0x9E3779B1u);
            h ^= h >> 16;
            h *= 0x85EBCA6Bu;
            h ^= h >> 13;
            h *= 0xC2B2AE35u;
            h ^= h >> 16;
            return h;
        }
    }

    private static int ToRandomSeed(uint h)
    {
        return (int)(h & 0x7FFFFFFFu);
    }

    private static int ClampToNonNegativeInt(double value)
    {
        if (double.IsNaN(value) || value <= 0d)
        {
            return 0;
        }

        return value >= int.MaxValue ? int.MaxValue : (int)value;
    }
}
