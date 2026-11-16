using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 둥지 개조 로직. 열기/닫기, 목록 만들기, 구매 호출(NestUpgradeService), 대사 선택, 뷰 갱신을 맡는다.
// 표시는 IRenovationView로만 부르므로 RenovationView_TEMP를 다른 구현으로 바꿔도 이 파일은 그대로 둔다.
// 인벤토리는 InventoryProvider.Current(IInventory)로만 접근한다. 외형 오브젝트는 만지지 않는다.
public class RenovationController : MonoBehaviour
{
    [Tooltip("목록에 보일 업그레이드(순서대로: 창고 확장, 지붕 수리).")]
    [SerializeField] private NestUpgradeData[] upgrades;
    [SerializeField] private NestRenovationDialogueSet dialogue;
    [Tooltip("IRenovationView를 구현한 컴포넌트(지금은 RenovationView_TEMP).")]
    [SerializeField] private MonoBehaviour view;
    [Tooltip("작업대 상호작용 지점(InteractPoint_Workbench). E 상호작용으로 연다.")]
    [SerializeField] private TownInteractable workbenchPoint;

    [Header("TEMP 디버그")]
    [Tooltip("TEMP: B 키로 개조 화면을 열고 닫는다. 다른 화면이 입력을 잠그고 있으면 열지 않는다.")]
    [SerializeField] private bool debugToggleKey = true;

    [Header("구매 성공 뒤 화면 닫기 (W2-3)")]
    [Tooltip("켜져 있으면 구매 성공 대사를 closeDelay 동안 보여준 뒤 화면을 닫는다(닫힌 뒤 연기가 보이게). 실패 구매는 닫지 않는다.")]
    [SerializeField] private bool closeScreenOnUpgrade = true;
    [SerializeField, Min(0f)] private float closeDelay = 0.5f;

    private Coroutine closeRoutine;

    private readonly List<RenovationRowData> rowData = new List<RenovationRowData>();
    private readonly List<RenovationMaterialText> materialBuffer = new List<RenovationMaterialText>();

    private IRenovationView renovationView;
    private IInventory subscribedInventory;
    private NestState subscribedState;
    private bool isOpen;
    private bool holdsLock;

    public bool IsOpen => isOpen;

    // W2-3: 구매 성공 뒤 화면을 닫는지. 외형 컨트롤러가 연기 시작을 미룰지 정할 때 쓴다.
    public bool CloseScreenOnUpgrade => closeScreenOnUpgrade;

    // 업그레이드 구매가 성공했을 때 한 번 발생한다(업그레이드 id).
    public event Action<string> OnUpgradePurchased;

    public void Open()
    {
        if (isOpen || !EnsureReady())
        {
            return;
        }

        isOpen = true;
        if (!holdsLock)
        {
            holdsLock = true;
            TownInputLock.Lock();
        }

        renovationView.ShowDialogue(string.Empty);
        renovationView.SetOpen(true);
        RefreshAll();
    }

    public void Close()
    {
        // 예약된 자동 닫기가 있으면 취소한다(직접 닫은 뒤 다시 연 화면을 닫지 않게).
        if (closeRoutine != null)
        {
            StopCoroutine(closeRoutine);
            closeRoutine = null;
        }

        if (!isOpen)
        {
            return;
        }

        isOpen = false;
        if (renovationView != null)
        {
            renovationView.ShowDialogue(string.Empty);
            renovationView.SetOpen(false);
        }

        ReleaseLock();
    }

    private void Awake()
    {
        renovationView = view as IRenovationView;
        if (view != null && renovationView == null)
        {
            Debug.LogWarning($"[Renovation] view({view.GetType().Name})가 IRenovationView를 구현하지 않습니다.", this);
        }
    }

    private void OnEnable()
    {
        if (renovationView != null)
        {
            renovationView.PurchaseClicked += HandlePurchaseClicked;
            renovationView.CloseClicked += Close;
            renovationView.SetOpen(false);
        }

        if (workbenchPoint != null)
        {
            workbenchPoint.OnInteracted += HandleInteracted;
        }

        InventoryProvider.OnCurrentChanged += HandleInventoryProviderChanged;
        SubscribeInventory(InventoryProvider.Current);
        SubscribeState(NestStateProvider.Current);
    }

    private void OnDisable()
    {
        // 열린 채로 비활성/파괴되면 잠금을 푼다.
        Close();
        ReleaseLock();

        if (renovationView != null)
        {
            renovationView.PurchaseClicked -= HandlePurchaseClicked;
            renovationView.CloseClicked -= Close;
        }

        if (workbenchPoint != null)
        {
            workbenchPoint.OnInteracted -= HandleInteracted;
        }

        InventoryProvider.OnCurrentChanged -= HandleInventoryProviderChanged;
        SubscribeInventory(null);
        SubscribeState(null);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (debugToggleKey && keyboard.bKey.wasPressedThisFrame)
        {
            if (isOpen)
            {
                Close();
            }
            else if (!TownInputLock.IsLocked)
            {
                // 다른 화면(상점, 취침, 디버그 패널 등)이 잠그고 있으면 열지 않는다.
                Open();
            }
        }
        else if (isOpen && keyboard.escapeKey.wasPressedThisFrame && !DebugPanel_TEMP.BlocksEscape)
        {
            // TEMP 디버그 패널이 열려 있으면 Esc는 디버그 패널이 먼저 닫는다.
            Close();
        }
    }

    private bool EnsureReady()
    {
        if (renovationView == null || dialogue == null || upgrades == null || upgrades.Length == 0)
        {
            Debug.LogWarning("[Renovation] 업그레이드 목록, NestRenovationDialogueSet, 뷰 중 연결되지 않은 것이 있어 개조 화면을 열 수 없습니다.", this);
            return false;
        }

        return true;
    }

    private void ReleaseLock()
    {
        if (!holdsLock)
        {
            return;
        }

        holdsLock = false;
        TownInputLock.Unlock();
    }

    private void HandleInteracted(TownInteractable _)
    {
        Open();
    }

    private void HandlePurchaseClicked(int index)
    {
        if (!isOpen || upgrades == null || index < 0 || index >= upgrades.Length || upgrades[index] == null)
        {
            return;
        }

        NestUpgradeData upgrade = upgrades[index];
        NestPurchaseBlock block = NestUpgradeService.GetBlock(upgrade);
        if ((block & NestPurchaseBlock.MaxLevel) != 0)
        {
            // 최대 레벨 행은 눌러도 반응하지 않는다.
            return;
        }

        if ((block & NestPurchaseBlock.NoInventory) != 0)
        {
            Debug.LogWarning("[Renovation] 인벤토리가 없어 개조할 수 없습니다.", this);
            return;
        }

        bool purchased = NestUpgradeService.TryPurchase(upgrade, out string reason);
        int level = NestStateProvider.Current.GetLevel(upgrade.id);
        if (purchased)
        {
            Say(dialogue.PickSuccess(upgrade.id));
            Debug.Log($"[Renovation] Purchase {upgrade.id}: 성공 → Lv {level}", this);
            OnUpgradePurchased?.Invoke(upgrade.id);
            ScheduleCloseAfterUpgrade();
        }
        else
        {
            bool acorns = (block & NestPurchaseBlock.NotEnoughAcorns) != 0;
            bool materials = (block & NestPurchaseBlock.NotEnoughMaterials) != 0;
            if (acorns && materials)
            {
                Say(dialogue.Pick(RenovationSituation.NotEnoughBoth));
            }
            else if (acorns)
            {
                Say(dialogue.Pick(RenovationSituation.NotEnoughAcorns));
            }
            else if (materials)
            {
                Say(dialogue.Pick(RenovationSituation.NotEnoughMaterials));
            }

            Debug.Log($"[Renovation] Purchase {upgrade.id}: 실패({reason}) Lv {level}", this);
        }

        RefreshAll();
    }

    private void ScheduleCloseAfterUpgrade()
    {
        if (!closeScreenOnUpgrade || !isOpen)
        {
            return;
        }

        if (closeRoutine != null)
        {
            StopCoroutine(closeRoutine);
        }

        closeRoutine = StartCoroutine(CloseAfterDelay());
    }

    private IEnumerator CloseAfterDelay()
    {
        yield return new WaitForSeconds(closeDelay);
        closeRoutine = null;
        Close();
    }

    private void Say(string line)
    {
        if (renovationView != null)
        {
            renovationView.ShowDialogue(line);
        }
    }

    private void HandleInventoryProviderChanged(IInventory inventory)
    {
        SubscribeInventory(inventory);
        RefreshIfOpen();
    }

    private void HandleLevelChanged(string id, int level) => RefreshIfOpen();

    private void RefreshIfOpen()
    {
        if (isOpen)
        {
            RefreshAll();
        }
    }

    private void SubscribeInventory(IInventory inventory)
    {
        if (ReferenceEquals(subscribedInventory, inventory))
        {
            return;
        }

        if (subscribedInventory != null)
        {
            subscribedInventory.OnInventoryChanged -= RefreshIfOpen;
        }

        subscribedInventory = inventory;
        if (subscribedInventory != null)
        {
            subscribedInventory.OnInventoryChanged += RefreshIfOpen;
        }
    }

    private void SubscribeState(NestState state)
    {
        if (ReferenceEquals(subscribedState, state))
        {
            return;
        }

        if (subscribedState != null)
        {
            subscribedState.OnUpgradeLevelChanged -= HandleLevelChanged;
        }

        subscribedState = state;
        if (subscribedState != null)
        {
            subscribedState.OnUpgradeLevelChanged += HandleLevelChanged;
        }
    }

    private void RefreshAll()
    {
        if (renovationView == null)
        {
            return;
        }

        IInventory inventory = InventoryProvider.Current;
        int acorns = inventory != null ? inventory.Acorns : 0;
        renovationView.ShowAcorns(acorns);

        rowData.Clear();
        NestState state = NestStateProvider.Current;
        IReadOnlyList<ItemData> items = inventory != null ? inventory.GetItems() : null;
        if (upgrades != null)
        {
            for (int i = 0; i < upgrades.Length; i++)
            {
                NestUpgradeData upgrade = upgrades[i];
                if (upgrade != null)
                {
                    rowData.Add(BuildRow(upgrade, state.GetLevel(upgrade.id), acorns, items));
                }
            }
        }

        renovationView.ShowRows(rowData);
    }

    private RenovationRowData BuildRow(NestUpgradeData upgrade, int level, int acorns, IReadOnlyList<ItemData> items)
    {
        NestUpgradeData.Level next = level < upgrade.maxLevel ? upgrade.GetLevelCost(level + 1) : null;
        var row = new RenovationRowData
        {
            name = string.IsNullOrEmpty(upgrade.displayName) ? upgrade.name : upgrade.displayName,
            levelText = $"Lv {level} / {upgrade.maxLevel}",
            maxed = next == null,
            icon = upgrade.icon,
            description = upgrade.description ?? string.Empty,
            acornText = string.Empty,
            materials = Array.Empty<RenovationMaterialText>()
        };

        if (next == null)
        {
            return row;
        }

        row.acornText = $"도토리 {next.acornCost}";
        row.acornLacking = acorns < next.acornCost;

        materialBuffer.Clear();
        if (next.materials != null)
        {
            foreach (NestUpgradeData.MaterialCost cost in next.materials)
            {
                if (cost == null || cost.item == null)
                {
                    continue;
                }

                int have = CountItem(items, cost.item);
                materialBuffer.Add(new RenovationMaterialText
                {
                    text = $"{ItemName(cost.item)} {have}/{cost.count}",
                    lacking = have < cost.count
                });
            }
        }

        row.materials = materialBuffer.ToArray();
        return row;
    }

    private static int CountItem(IReadOnlyList<ItemData> items, ItemData item)
    {
        if (items == null)
        {
            return 0;
        }

        int count = 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (ReferenceEquals(items[i], item))
            {
                count++;
            }
        }

        return count;
    }

    private static string ItemName(ItemData item)
    {
        return string.IsNullOrEmpty(item.displayName) ? item.name : item.displayName;
    }
}
