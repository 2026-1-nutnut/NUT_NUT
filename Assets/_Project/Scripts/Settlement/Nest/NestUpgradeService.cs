using System.Collections.Generic;

// 둥지 업그레이드 구매. 인벤토리는 InventoryProvider.Current(IInventory)로만 접근한다.
public static class NestUpgradeService
{
    public static NestPurchaseBlock GetBlock(NestUpgradeData upgrade)
    {
        if (upgrade == null)
            return NestPurchaseBlock.MaxLevel;

        int level = NestStateProvider.Current.GetLevel(upgrade.id);
        NestUpgradeData.Level next = level < upgrade.maxLevel ? upgrade.GetLevelCost(level + 1) : null;
        if (next == null)
            return NestPurchaseBlock.MaxLevel;

        if (!InventoryProvider.HasInventory)
            return NestPurchaseBlock.NoInventory;

        IInventory inventory = InventoryProvider.Current;
        NestPurchaseBlock block = NestPurchaseBlock.None;

        if (inventory.Acorns < next.acornCost)
            block |= NestPurchaseBlock.NotEnoughAcorns;

        if (!HasMaterials(inventory, next))
            block |= NestPurchaseBlock.NotEnoughMaterials;

        return block;
    }

    public static bool CanPurchase(NestUpgradeData upgrade, out string reason)
    {
        NestPurchaseBlock block = GetBlock(upgrade);
        reason = GetReason(block);
        return block == NestPurchaseBlock.None;
    }

    public static bool TryPurchase(NestUpgradeData upgrade, out string reason)
    {
        // 모든 조건을 먼저 확인한 뒤에만 차감한다(부분 차감 없음).
        if (!CanPurchase(upgrade, out reason))
            return false;

        NestState state = NestStateProvider.Current;
        int level = state.GetLevel(upgrade.id);
        NestUpgradeData.Level next = upgrade.GetLevelCost(level + 1);
        IInventory inventory = InventoryProvider.Current;

        if (next.acornCost > 0 && !inventory.SpendAcorns(next.acornCost))
        {
            reason = GetReason(NestPurchaseBlock.NotEnoughAcorns);
            return false;
        }

        foreach (NestUpgradeData.MaterialCost cost in next.materials)
        {
            if (cost == null || cost.item == null)
                continue;
            for (int i = 0; i < cost.count; i++)
                inventory.Remove(cost.item);
        }

        state.SetLevel(upgrade.id, level + 1);
        reason = string.Empty;
        return true;
    }

    public static string GetReason(NestPurchaseBlock block)
    {
        if (block == NestPurchaseBlock.None)
            return string.Empty;
        if ((block & NestPurchaseBlock.MaxLevel) != 0)
            return "최대 레벨";
        if ((block & NestPurchaseBlock.NoInventory) != 0)
            return "인벤토리 없음";

        var parts = new List<string>(2);
        if ((block & NestPurchaseBlock.NotEnoughAcorns) != 0)
            parts.Add("도토리 부족");
        if ((block & NestPurchaseBlock.NotEnoughMaterials) != 0)
            parts.Add("재료 부족");
        return string.Join(", ", parts);
    }

    private static bool HasMaterials(IInventory inventory, NestUpgradeData.Level next)
    {
        if (next.materials == null || next.materials.Count == 0)
            return true;

        // 같은 ItemData 를 여러 줄로 요구해도 합산해서 비교한다.
        var required = new Dictionary<ItemData, int>();
        foreach (NestUpgradeData.MaterialCost cost in next.materials)
        {
            if (cost == null || cost.item == null || cost.count <= 0)
                continue;
            required.TryGetValue(cost.item, out int sum);
            required[cost.item] = sum + cost.count;
        }

        var owned = new Dictionary<ItemData, int>();
        IReadOnlyList<ItemData> items = inventory.GetItems();
        if (items != null)
        {
            foreach (ItemData item in items)
            {
                if (item == null)
                    continue;
                owned.TryGetValue(item, out int n);
                owned[item] = n + 1;
            }
        }

        foreach (KeyValuePair<ItemData, int> pair in required)
        {
            owned.TryGetValue(pair.Key, out int have);
            if (have < pair.Value)
                return false;
        }
        return true;
    }
}
