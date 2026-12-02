using System;

// 둥지 업그레이드를 구매할 수 없는 이유. None 이면 구매할 수 있다.
[Flags]
public enum NestPurchaseBlock
{
    None = 0,
    MaxLevel = 1,
    NoInventory = 2,
    NotEnoughAcorns = 4,
    NotEnoughMaterials = 8
}
