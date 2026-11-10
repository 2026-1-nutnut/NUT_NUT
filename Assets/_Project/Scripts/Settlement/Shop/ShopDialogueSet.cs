using System;
using UnityEngine;

public enum ShopSituation
{
    Opening,
    SellNormal,
    SellMid,
    SellHigh,
    Buy,
    NotEnoughAcorns,
    OutOfStock,
    NotSellable,
    BagFull
}

[Serializable]
public struct ShopSituationLines
{
    public ShopSituation situation;
    [Tooltip("여러 개면 그중 무작위 하나를 쓴다. 비어 있으면 말풍선을 숨긴다.")]
    public string[] lines;
}

// 물건별 대사 확장용. 같은 아이템·상황 항목이 있으면 기본 대사보다 먼저 쓴다.
[Serializable]
public struct ItemLineOverride
{
    public ItemData item;
    public ShopSituation situation;
    public string line;
}

// 상점 두더지 대사 데이터. 문구와 판매 대사 임계값은 코드가 아니라 이 에셋에 둔다.
[CreateAssetMenu(fileName = "NewShopDialogueSet", menuName = "NutNut/Shop/Dialogue Set")]
public class ShopDialogueSet : ScriptableObject
{
    public ShopSituationLines[] situations;
    [Tooltip("판 아이템의 원가(baseValue)가 이 값 이상이면 SellMid.")]
    [Min(0)] public int midSellThreshold = 300;
    [Tooltip("판 아이템의 원가(baseValue)가 이 값 이상이면 SellHigh.")]
    [Min(0)] public int highSellThreshold = 500;
    public ItemLineOverride[] itemOverrides;

    // 판매 성공 대사 상황. 시세와 무관하게 원가로 고른다(경계값 포함).
    public ShopSituation GetSellSituation(ItemData item)
    {
        int baseValue = item != null ? item.baseValue : 0;
        if (baseValue >= highSellThreshold)
        {
            return ShopSituation.SellHigh;
        }

        return baseValue >= midSellThreshold ? ShopSituation.SellMid : ShopSituation.SellNormal;
    }

    // 대사가 없으면 빈 문자열을 돌려준다.
    public string Pick(ShopSituation situation, ItemData item)
    {
        if (item != null && itemOverrides != null)
        {
            for (int i = 0; i < itemOverrides.Length; i++)
            {
                if (itemOverrides[i].item == item && itemOverrides[i].situation == situation
                    && !string.IsNullOrEmpty(itemOverrides[i].line))
                {
                    return itemOverrides[i].line;
                }
            }
        }

        if (situations == null)
        {
            return string.Empty;
        }

        for (int i = 0; i < situations.Length; i++)
        {
            if (situations[i].situation != situation)
            {
                continue;
            }

            string[] lines = situations[i].lines;
            if (lines == null || lines.Length == 0)
            {
                return string.Empty;
            }

            // 대사 연출용 무작위.
            return lines[UnityEngine.Random.Range(0, lines.Length)] ?? string.Empty;
        }

        return string.Empty;
    }

    private void OnValidate()
    {
        midSellThreshold = Mathf.Max(0, midSellThreshold);
        highSellThreshold = Mathf.Max(0, highSellThreshold);
    }
}
