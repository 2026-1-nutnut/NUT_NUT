using System;
using UnityEngine;

[Serializable]
public struct CategoryMultiplier
{
    public ItemCategory category;
    [Min(0f)] public float multiplier;
}

// 고물상 매입 시세 테이블. 기본 시세(baseValue)에 곱하는 카테고리별 배율.
[CreateAssetMenu(fileName = "NewScrapPriceTable", menuName = "NutNut/Shop/Scrap Price Table")]
public class ScrapPriceTable : ScriptableObject
{
    public PriceTrend trend;
    public CategoryMultiplier[] multipliers;
    [Min(0f)] public float defaultMultiplier = 1f;

    public float GetMultiplier(ItemCategory category)
    {
        if (multipliers != null)
        {
            for (int i = 0; i < multipliers.Length; i++)
            {
                if (multipliers[i].category == category)
                {
                    return Mathf.Max(0f, multipliers[i].multiplier);
                }
            }
        }

        return Mathf.Max(0f, defaultMultiplier);
    }

    private void OnValidate()
    {
        defaultMultiplier = Mathf.Max(0f, defaultMultiplier);
        if (multipliers == null)
        {
            return;
        }

        for (int i = 0; i < multipliers.Length; i++)
        {
            multipliers[i].multiplier = Mathf.Max(0f, multipliers[i].multiplier);
        }
    }
}
