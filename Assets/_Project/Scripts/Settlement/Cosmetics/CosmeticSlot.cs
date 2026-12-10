// 꾸미기 부위. 지금은 안경과 모자만 구현한다(나머지는 데이터와 표시가 생기면 이어서 붙인다).
public enum CosmeticSlot
{
    Glasses,
    Hat,
    Cape,
    Top,
    Bottom,
    Gloves,
    Shoes
}

public static class CosmeticSlotNames
{
    public static string Korean(CosmeticSlot slot)
    {
        switch (slot)
        {
            case CosmeticSlot.Glasses: return "안경";
            case CosmeticSlot.Hat: return "모자";
            case CosmeticSlot.Cape: return "망토";
            case CosmeticSlot.Top: return "상의";
            case CosmeticSlot.Bottom: return "하의";
            case CosmeticSlot.Gloves: return "장갑";
            case CosmeticSlot.Shoes: return "신발";
            default: return slot.ToString();
        }
    }
}
