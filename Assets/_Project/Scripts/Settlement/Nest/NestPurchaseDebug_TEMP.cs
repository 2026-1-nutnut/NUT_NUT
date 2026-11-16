using System.Collections.Generic;
using System.Text;
using UnityEngine;

// TEMP: W2-1 둥지 업그레이드 구매 로직 확인용 임시 컴포넌트. 개조 UI(W2-2)가 생기면 삭제한다.
// 인벤토리는 InventoryProvider.Current(IInventory)로만 다룬다. Play 중 컨텍스트 메뉴로 실행한다.
public class NestPurchaseDebug_TEMP : MonoBehaviour
{
    [SerializeField] private NestUpgradeData storageExpand;
    [SerializeField] private NestUpgradeData roofRepair;
    [SerializeField] private ItemData screw;
    [SerializeField] private ItemData nail;
    [SerializeField] private ItemData cloth;
    [SerializeField] private ItemData cotton;

    private int eventCount;
    private int passCount;
    private int failCount;
    private readonly StringBuilder sb = new StringBuilder();

    [ContextMenu("Log Levels")]
    private void LogLevels()
    {
        NestState state = NestStateProvider.Current;
        Debug.Log($"[NestDebug_TEMP] Levels: {NestUpgradeIds.StorageExpand}={state.GetLevel(NestUpgradeIds.StorageExpand)}, {NestUpgradeIds.RoofRepair}={state.GetLevel(NestUpgradeIds.RoofRepair)}");
    }

    [ContextMenu("Try Purchase Storage Expand")]
    private void TryStorage() => LogTry(storageExpand);

    [ContextMenu("Try Purchase Roof Repair")]
    private void TryRoof() => LogTry(roofRepair);

    private void LogTry(NestUpgradeData upgrade)
    {
        bool ok = NestUpgradeService.TryPurchase(upgrade, out string reason);
        Debug.Log($"[NestDebug_TEMP] TryPurchase {upgrade.id}: {(ok ? "성공" : "실패")} {reason} / level {NestStateProvider.Current.GetLevel(upgrade.id)} / {Snapshot()}");
    }

    [ContextMenu("Run All Scenarios")]
    private void RunAll()
    {
        sb.Clear();
        passCount = 0;
        failCount = 0;
        eventCount = 0;
        NestState state = NestStateProvider.Current;
        state.OnUpgradeLevelChanged += OnLevelChanged;
        try
        {
            RunScenarios(state);
        }
        finally
        {
            state.OnUpgradeLevelChanged -= OnLevelChanged;
        }
        sb.Insert(0, $"[NestDebug_TEMP] Run All Scenarios: PASS {passCount} / FAIL {failCount}\n");
        Debug.Log(sb.ToString());
    }

    private void RunScenarios(NestState state)
    {
        // 12, 13: 에셋 값과 id
        Check("12/13 storage id/maxLevel", storageExpand.id == NestUpgradeIds.StorageExpand && storageExpand.maxLevel == 2);
        Check("12/13 roof id/maxLevel", roofRepair.id == NestUpgradeIds.RoofRepair && roofRepair.maxLevel == 1);
        Check("12 storage L1 cost 300 + screw 3 + nail 5", CostIs(storageExpand, 1, 300, screw, 3, nail, 5));
        Check("12 storage L2 cost 1000 + screw 5 + nail 8", CostIs(storageExpand, 2, 1000, screw, 5, nail, 8));
        Check("12 roof L1 cost 1000 + cloth 4 + cotton 8", CostIs(roofRepair, 1, 1000, cloth, 4, cotton, 8));
        Check($"12 effects storage 0/1/2 = {storageExpand.GetEffect(0)}/{storageExpand.GetEffect(1)}/{storageExpand.GetEffect(2)}, roof 0/1 = {roofRepair.GetEffect(0)}/{roofRepair.GetEffect(1)}",
            storageExpand.GetEffect(0) == 0f && storageExpand.GetEffect(1) == 2f && storageExpand.GetEffect(2) == 4f
            && roofRepair.GetEffect(0) == 0f && roofRepair.GetEffect(1) == 1f);

        // 1: 초기 레벨
        Check($"1 initial levels storage={state.GetLevel(NestUpgradeIds.StorageExpand)} roof={state.GetLevel(NestUpgradeIds.RoofRepair)}",
            state.GetLevel(NestUpgradeIds.StorageExpand) == 0 && state.GetLevel(NestUpgradeIds.RoofRepair) == 0);

        IInventory inv = InventoryProvider.Current;
        if (inv == null)
        {
            Check("setup: InventoryProvider.Current exists", false);
            return;
        }

        // 6: 인벤토리 없음 (잠시 등록 해제 후 다시 등록)
        InventoryProvider.Unregister(inv);
        NestPurchaseBlock noInvBlock = NestUpgradeService.GetBlock(storageExpand);
        bool noInvOk = NestUpgradeService.TryPurchase(storageExpand, out string noInvReason);
        InventoryProvider.Register(inv);
        Check($"6 no inventory: ok={noInvOk} reason='{noInvReason}' block={noInvBlock}",
            !noInvOk && noInvBlock == NestPurchaseBlock.NoInventory && noInvReason == "인벤토리 없음");

        // 3: 도토리 부족
        Setup(inv, 299, (screw, 3), (nail, 5));
        ExpectFail("3 acorns short", storageExpand, NestPurchaseBlock.NotEnoughAcorns, "도토리 부족", 0);

        // 4: 재료 부족 (도토리 충분, 못 1개 부족)
        Setup(inv, 300, (screw, 3), (nail, 4));
        ExpectFail("4 materials short", storageExpand, NestPurchaseBlock.NotEnoughMaterials, "재료 부족", 0);

        // 13: 둘 다 부족
        Setup(inv, 100, (screw, 1));
        ExpectFail("13 both short", storageExpand, NestPurchaseBlock.NotEnoughAcorns | NestPurchaseBlock.NotEnoughMaterials, "도토리 부족, 재료 부족", 0);

        // 2, 7, 8: 성공(여유분 있음) — 정확한 차감
        Setup(inv, 350, (screw, 4), (nail, 6));
        ExpectSuccess("2/7 storage L1", storageExpand, 1, 50, (screw, 1), (nail, 1));

        // 2, 7: 2단계 성공(딱 맞는 수량)
        Setup(inv, 1000, (screw, 5), (nail, 8));
        ExpectSuccess("2/7 storage L2", storageExpand, 2, 0, (screw, 0), (nail, 0));

        // 5: 최대 레벨
        Setup(inv, 5000, (screw, 10), (nail, 10));
        ExpectFail("5 storage max level", storageExpand, NestPurchaseBlock.MaxLevel, "최대 레벨", 2);

        // 지붕 수리
        Setup(inv, 1200, (cloth, 4), (cotton, 8));
        ExpectSuccess("2/7 roof L1", roofRepair, 1, 200, (cloth, 0), (cotton, 0));
        Setup(inv, 1200, (cloth, 4), (cotton, 8));
        ExpectFail("5 roof max level", roofRepair, NestPurchaseBlock.MaxLevel, "최대 레벨", 1);

        // 8: 이벤트는 성공한 3회에서만
        Check($"8 OnUpgradeLevelChanged total = {eventCount} (expected 3)", eventCount == 3);

        Setup(inv, 0);
    }

    private void ExpectFail(string label, NestUpgradeData upgrade, NestPurchaseBlock expectedBlock, string expectedReason, int expectedLevel)
    {
        string before = Snapshot();
        int eventsBefore = eventCount;
        NestPurchaseBlock block = NestUpgradeService.GetBlock(upgrade);
        bool ok = NestUpgradeService.TryPurchase(upgrade, out string reason);
        string after = Snapshot();
        int level = NestStateProvider.Current.GetLevel(upgrade.id);
        Check($"{label}: ok={ok} reason='{reason}' block={block} level={level} events+{eventCount - eventsBefore}\n      before {before}\n      after  {after}",
            !ok && block == expectedBlock && reason == expectedReason && before == after && level == expectedLevel && eventCount == eventsBefore);
    }

    private void ExpectSuccess(string label, NestUpgradeData upgrade, int expectedLevel, int expectedAcorns, params (ItemData item, int count)[] expectedItems)
    {
        string before = Snapshot();
        int eventsBefore = eventCount;
        bool ok = NestUpgradeService.TryPurchase(upgrade, out string reason);
        string after = Snapshot();
        int level = NestStateProvider.Current.GetLevel(upgrade.id);
        IInventory inv = InventoryProvider.Current;
        bool countsOk = inv.Acorns == expectedAcorns;
        foreach (var e in expectedItems)
            countsOk &= Count(inv, e.item) == e.count;
        Check($"{label}: ok={ok} reason='{reason}' level={level} events+{eventCount - eventsBefore}\n      before {before}\n      after  {after}",
            ok && level == expectedLevel && countsOk && eventCount - eventsBefore == 1);
    }

    private void Setup(IInventory inv, int acorns, params (ItemData item, int count)[] items)
    {
        var current = new List<ItemData>(inv.GetItems());
        foreach (ItemData item in current)
            inv.Remove(item);
        if (inv.Acorns > 0)
            inv.SpendAcorns(inv.Acorns);
        if (acorns > 0)
            inv.AddAcorns(acorns);
        foreach (var e in items)
        {
            for (int i = 0; i < e.count; i++)
            {
                if (!inv.TryAdd(e.item))
                    Debug.LogWarning($"[NestDebug_TEMP] Bag full while adding {e.item.name}. Increase bag size for the test.");
            }
        }
    }

    private static bool CostIs(NestUpgradeData upgrade, int level, int acorns, ItemData a, int aCount, ItemData b, int bCount)
    {
        NestUpgradeData.Level cost = upgrade.GetLevelCost(level);
        if (cost == null || cost.acornCost != acorns || cost.materials == null || cost.materials.Count != 2)
            return false;
        return cost.materials[0].item == a && cost.materials[0].count == aCount
            && cost.materials[1].item == b && cost.materials[1].count == bCount;
    }

    private string Snapshot()
    {
        IInventory inv = InventoryProvider.Current;
        if (inv == null)
            return "(no inventory)";
        return $"acorns {inv.Acorns}, screw {Count(inv, screw)}, nail {Count(inv, nail)}, cloth {Count(inv, cloth)}, cotton {Count(inv, cotton)}, items {inv.GetItems().Count}";
    }

    private static int Count(IInventory inv, ItemData item)
    {
        int n = 0;
        foreach (ItemData i in inv.GetItems())
        {
            if (i == item)
                n++;
        }
        return n;
    }

    private void Check(string label, bool pass)
    {
        if (pass)
            passCount++;
        else
            failCount++;
        sb.AppendLine($"{(pass ? "PASS" : "FAIL")} {label}");
    }

    private void OnLevelChanged(string id, int level)
    {
        eventCount++;
        sb.AppendLine($"  event OnUpgradeLevelChanged({id}, {level})");
    }
}
