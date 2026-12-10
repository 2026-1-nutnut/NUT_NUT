using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 창고 화면 로직. 열기/닫기, 행 수 반영, 가방↔창고 클릭 이동, 상태 줄, 뷰 갱신을 맡는다.
// 창고는 IStorageContainer(NestStorageProvider.Current), 가방은 InventoryProvider.Current(IInventory)로만 접근한다.
// 표시는 IStorageView로만 부르므로 StorageView_TEMP를 다른 구현으로 바꿔도 이 파일은 그대로 둔다.
public class StorageController : MonoBehaviour
{
    [Tooltip("창고 확장 업그레이드(storage_expand). 레벨의 GetEffect가 추가 행 수다.")]
    [SerializeField] private NestUpgradeData storageUpgrade;
    [Tooltip("IStorageView를 구현한 컴포넌트(지금은 StorageView_TEMP).")]
    [SerializeField] private MonoBehaviour view;
    [Tooltip("창고 상호작용 지점(InteractPoint_Storage). E 상호작용으로 연다.")]
    [SerializeField] private TownInteractable storagePoint;
    [Tooltip("밤사이 창고 도난. 도난 뒤 처음 열 때는 발견 대사가 끝난 뒤 창고 화면을 연다. 비워 두면 바로 연다.")]
    [SerializeField] private NightStorageTheft nightTheft;

    [Header("가방 표시")]
    [Tooltip("가방 열 수. 총명의 가방 가로(BagData.ColumnCount, 현재 8)에 맞춘다. 가방 가로가 바뀌면 이 값만 바꾼다.")]
    [SerializeField, Min(1)] private int bagColumns = 8;
    [Tooltip("가방이 비어 있어도 보여줄 최소 행 수.")]
    [SerializeField, Min(1)] private int minBagRows = 3;

    [Header("상태 줄")]
    [SerializeField] private string storageFullMessage = "창고가 가득 찼어.";
    [SerializeField] private string bagFullMessage = "가방이 가득 찼어.";
    [SerializeField] private string cannotMoveMessage = "옮길 수 없어.";
    [Tooltip("드래그로 놓은 창고 칸에 놓을 수 없을 때(다른 물건과 겹침, 범위 밖).")]
    [SerializeField] private string cannotPlaceMessage = "거기엔 놓을 수 없어.";
    [SerializeField, Min(0.1f)] private float statusSeconds = 2f;

    [Header("소리")]
    [Tooltip("창고를 열 때 소리(sfx_creak).")]
    [SerializeField] private AudioClip openSound;
    [Tooltip("창고를 닫을 때 소리(sfx_creakclose).")]
    [SerializeField] private AudioClip closeSound;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 1f;

    [Header("TEMP 디버그")]
    [Tooltip("TEMP: V 키로 창고 화면을 열고 닫는다. 다른 화면이 입력을 잠그고 있으면 열지 않는다.")]
    [SerializeField] private bool debugToggleKey = true;

    private readonly List<StorageViewItem> storageViewItems = new List<StorageViewItem>();
    private readonly List<StoredItem> storageSnapshot = new List<StoredItem>();
    private readonly List<StorageViewItem> bagViewItems = new List<StorageViewItem>();
    private readonly List<ItemData> bagSnapshot = new List<ItemData>();   // 가방 뭉치 하나당 아이템 하나(뷰 목록 순서)
    private readonly List<int> bagCounts = new List<int>();               // 각 가방 뭉치의 개수
    private readonly List<Vector2Int> bagOrigins = new List<Vector2Int>();
    private readonly List<Vector2Int> bagSizes = new List<Vector2Int>();

    private IStorageView storageView;
    private IStorageContainer storage;
    private IInventory subscribedInventory;
    private NestState subscribedState;
    private bool isOpen;
    private bool holdsLock;
    private AudioSource soundSource;
    private bool discovering;

    public bool IsOpen => isOpen;

    public void Open() => Open(true);

    // playSound가 false면 여는 소리를 내지 않는다(상호작용 순간에 이미 냈을 때).
    private void Open(bool playSound)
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

        ApplyRows();
        storageView.ShowStatus(string.Empty, 0f);
        storageView.SetOpen(true);
        RefreshAll();
        if (playSound)
        {
            PlaySound(openSound);
        }
    }

    public void Close()
    {
        if (!isOpen)
        {
            return;
        }

        isOpen = false;
        if (storageView != null)
        {
            storageView.ShowStatus(string.Empty, 0f);
            storageView.SetOpen(false);
        }

        ReleaseLock();
        PlaySound(closeSound);
    }

    private void PlaySound(AudioClip clip)
    {
        // 꺼지는 중(OnDisable의 Close)에는 재생하지 않는다.
        if (clip == null || !isActiveAndEnabled)
        {
            return;
        }

        if (soundSource == null)
        {
            soundSource = gameObject.AddComponent<AudioSource>();
            soundSource.playOnAwake = false;
            soundSource.spatialBlend = 0f;
            var group = RaidAudio.SfxGroup;
            if (group != null)
            {
                // 설정의 효과음 볼륨을 따른다(마스터 볼륨은 믹서가 적용).
                soundSource.outputAudioMixerGroup = group;
                soundSource.ignoreListenerVolume = true;
            }
        }

        soundSource.PlayOneShot(clip, soundVolume);
    }

    private void Awake()
    {
        storageView = view as IStorageView;
        if (view != null && storageView == null)
        {
            Debug.LogWarning($"[Storage] view({view.GetType().Name})가 IStorageView를 구현하지 않습니다.", this);
        }
    }

    private void OnEnable()
    {
        SubscribeStorage(NestStorageProvider.Current);

        if (storageView != null)
        {
            storageView.StorageItemClicked += HandleStorageItemClicked;
            storageView.BagItemClicked += HandleBagItemClicked;
            storageView.CloseClicked += Close;
            storageView.ItemDropped += HandleItemDropped;
            storageView.SetOpen(false);
        }

        if (storagePoint != null)
        {
            storagePoint.OnInteracted += HandleInteracted;
        }

        InventoryProvider.OnCurrentChanged += HandleInventoryProviderChanged;
        SubscribeInventory(InventoryProvider.Current);
        SubscribeState(NestStateProvider.Current);
        ApplyRows();
    }

    private void OnDisable()
    {
        // 열린 채로 비활성/파괴되면 잠금을 푼다.
        Close();
        ReleaseLock();

        if (storageView != null)
        {
            storageView.StorageItemClicked -= HandleStorageItemClicked;
            storageView.BagItemClicked -= HandleBagItemClicked;
            storageView.CloseClicked -= Close;
            storageView.ItemDropped -= HandleItemDropped;
        }

        if (storagePoint != null)
        {
            storagePoint.OnInteracted -= HandleInteracted;
        }

        InventoryProvider.OnCurrentChanged -= HandleInventoryProviderChanged;
        SubscribeInventory(null);
        SubscribeState(null);
        SubscribeStorage(null);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (debugToggleKey && keyboard.vKey.wasPressedThisFrame && KeyboardBindings.AllowsDebugShortcut(Key.V))
        {
            if (isOpen)
            {
                Close();
            }
            else if (!TownInputLock.IsLocked)
            {
                // 다른 화면(상점, 개조, 취침, 디버그 패널 등)이 잠그고 있으면 열지 않는다.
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
        if (storageView == null || storage == null)
        {
            Debug.LogWarning("[Storage] 뷰 또는 창고가 연결되지 않아 창고 화면을 열 수 없습니다.", this);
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
        if (isOpen || discovering)
        {
            return;
        }

        if (nightTheft != null && nightTheft.HasPendingDiscovery && !TownInputLock.IsLocked)
        {
            // 여는 소리는 누른 순간에 낸다(발견 대사가 끝난 뒤 화면만 연다).
            PlaySound(openSound);
            discovering = true;
            StartCoroutine(nightTheft.PlayDiscovery(() =>
            {
                discovering = false;
                Open(false);
            }));
            return;
        }

        Open();
    }

    // 창고 확장 레벨의 효과(누적 추가 행 수)를 창고에 반영한다.
    private void ApplyRows()
    {
        if (storageUpgrade == null)
        {
            return;
        }

        int level = NestStateProvider.Current.GetLevel(storageUpgrade.id);
        NestStorageProvider.ApplyExtraRows((int)storageUpgrade.GetEffect(level));
    }

    // ───────── 이동 ─────────

    // 가방 → 창고(클릭 1개): 창고에 넣을 수 있는지 확인 → 넣기 → 가방에서 Remove 1회. Remove가 거부하면 창고에서 되돌린다.
    private void HandleBagItemClicked(int index)
    {
        IInventory inventory = InventoryProvider.Current;
        if (!isOpen || inventory == null || index < 0 || index >= bagSnapshot.Count)
        {
            return;
        }

        ItemData item = bagSnapshot[index];
        if (item == null)
        {
            return;
        }

        if (!storage.CanAdd(item))
        {
            ShowStatus(storageFullMessage);
            return;
        }

        Dictionary<Vector2Int, int> before = StacksOf(item);
        if (!storage.TryAdd(item))
        {
            ShowStatus(storageFullMessage);
            return;
        }

        if (inventory.Remove(item))
        {
            Debug.Log($"[Storage] 가방 → 창고: {ItemName(item)} x1", this);
            return;
        }

        // 가방이 거부함(장착 중인 마지막 가방 등): 방금 늘어난 뭉치에서 1개만 꺼내 원래대로 되돌린다.
        foreach (StoredItem stored in new List<StoredItem>(storage.Items))
        {
            if (stored.item == item && (!before.TryGetValue(stored.origin, out int old) || stored.count > old))
            {
                storage.RemoveAt(stored.origin, 1);
                break;
            }
        }

        ShowStatus(cannotMoveMessage);
        Debug.Log($"[Storage] 가방 → 창고 거부: {ItemName(item)}", this);
    }

    // 창고 → 가방(클릭 1개): 가방 TryAdd 1회 → 창고에서 1개 꺼내기. 꺼내기가 실패하면 가방에서 되돌린다.
    private void HandleStorageItemClicked(int index)
    {
        IInventory inventory = InventoryProvider.Current;
        if (!isOpen || inventory == null || index < 0 || index >= storageSnapshot.Count)
        {
            return;
        }

        StoredItem stored = storageSnapshot[index];
        if (stored.item == null)
        {
            return;
        }

        if (!inventory.CanAdd(stored.item) || !inventory.TryAdd(stored.item))
        {
            ShowStatus(bagFullMessage);
            return;
        }

        if (storage.RemoveAt(stored.origin, 1) == 1)
        {
            Debug.Log($"[Storage] 창고 → 가방: {ItemName(stored.item)} x1 ({stored.origin.x},{stored.origin.y})", this);
            return;
        }

        inventory.Remove(stored.item);
        ShowStatus(cannotMoveMessage);
        Debug.LogWarning($"[Storage] 창고에서 꺼내지 못해 가방에서 되돌렸습니다: {ItemName(stored.item)}", this);
    }

    // ───────── 드래그 드롭 (뭉치 전체) ─────────

    private void HandleItemDropped(StorageArea from, int index, StorageArea to, Vector2Int origin, bool rotated)
    {
        if (!isOpen || to == StorageArea.None)
        {
            return; // 두 영역 밖: 취소(문구 없음)
        }

        if (from == StorageArea.Bag && to == StorageArea.Storage)
        {
            DropBagToStorage(index, origin, rotated);
        }
        else if (from == StorageArea.Storage && to == StorageArea.Storage)
        {
            DropStorageToStorage(index, origin, rotated);
        }
        else if (from == StorageArea.Storage && to == StorageArea.Bag)
        {
            DropStorageToBag(index);
        }

        // 가방 → 가방: 아무 일도 없다(가방 안 재배치는 가방 쪽이 한다).
    }

    // 가방 뭉치(N개) → 창고 칸: TryPlace로 놓은 개수 P만큼 가방에서 Remove P번.
    private void DropBagToStorage(int index, Vector2Int origin, bool rotated)
    {
        IInventory inventory = InventoryProvider.Current;
        if (inventory == null || index < 0 || index >= bagSnapshot.Count || bagSnapshot[index] == null)
        {
            return;
        }

        ItemData item = bagSnapshot[index];
        int count = bagCounts[index];
        int placed = storage.TryPlace(item, count, origin, rotated);
        if (placed <= 0)
        {
            ShowStatus(cannotPlaceMessage);
            return;
        }

        int removed = 0;
        while (removed < placed && inventory.Remove(item))
        {
            removed++;
        }

        if (removed < placed)
        {
            // 가방이 거부함(장착 중인 마지막 가방 등): 가방에서 빠지지 않은 만큼은 창고에서 되돌린다.
            storage.RemoveAt(origin, placed - removed);
            ShowStatus(cannotMoveMessage);
            Debug.Log($"[Storage] 드래그 가방 → 창고 거부: {ItemName(item)} (놓음 {placed}, 가방에서 뺌 {removed})", this);
            return;
        }

        if (placed < count)
        {
            ShowStatus(storageFullMessage);
        }

        Debug.Log($"[Storage] 드래그 가방 → 창고: {ItemName(item)} x{placed}/{count} ({origin.x},{origin.y})", this);
    }

    // 창고 뭉치 → 창고 칸: TryMove(통째로 이동, 같은 아이템 위면 여유만큼 합침). 같은 자리면 아무 일도 없다.
    private void DropStorageToStorage(int index, Vector2Int origin, bool rotated)
    {
        if (index < 0 || index >= storageSnapshot.Count)
        {
            return;
        }

        StoredItem stored = storageSnapshot[index];
        if (stored.origin == origin && stored.rotated == rotated)
        {
            return;
        }

        if (!storage.TryMove(stored.origin, origin, rotated))
        {
            ShowStatus(cannotPlaceMessage);
            return;
        }

        Debug.Log($"[Storage] 드래그 창고 재배치: {ItemName(stored.item)} x{stored.count} ({stored.origin.x},{stored.origin.y}) → ({origin.x},{origin.y})", this);
    }

    // 창고 뭉치(N개) → 가방 영역: 가방이 받아 주는 만큼(최대 N번) TryAdd, 받은 개수 P만큼 창고에서 뺀다.
    private void DropStorageToBag(int index)
    {
        IInventory inventory = InventoryProvider.Current;
        if (inventory == null || index < 0 || index >= storageSnapshot.Count)
        {
            return;
        }

        StoredItem stored = storageSnapshot[index];
        if (stored.item == null)
        {
            return;
        }

        int accepted = 0;
        while (accepted < stored.count && inventory.CanAdd(stored.item) && inventory.TryAdd(stored.item))
        {
            accepted++;
        }

        if (accepted == 0)
        {
            ShowStatus(bagFullMessage);
            return;
        }

        int taken = storage.RemoveAt(stored.origin, accepted);
        for (int i = taken; i < accepted; i++)
        {
            inventory.Remove(stored.item); // 창고에서 못 꺼낸 만큼은 가방에서 되돌린다.
        }

        if (taken < accepted)
        {
            ShowStatus(cannotMoveMessage);
            return;
        }

        if (accepted < stored.count)
        {
            ShowStatus(bagFullMessage);
        }

        Debug.Log($"[Storage] 드래그 창고 → 가방: {ItemName(stored.item)} x{accepted}/{stored.count} ({stored.origin.x},{stored.origin.y})", this);
    }

    // 창고에 있는 그 아이템 뭉치들의 {위치 → 개수}.
    private Dictionary<Vector2Int, int> StacksOf(ItemData item)
    {
        var result = new Dictionary<Vector2Int, int>();
        foreach (StoredItem stored in storage.Items)
        {
            if (stored.item == item)
            {
                result[stored.origin] = stored.count;
            }
        }

        return result;
    }

    private void ShowStatus(string message)
    {
        if (storageView != null)
        {
            storageView.ShowStatus(message, statusSeconds);
        }
    }

    // ───────── 구독 ─────────

    private void HandleInventoryProviderChanged(IInventory inventory)
    {
        SubscribeInventory(inventory);
        RefreshIfOpen();
    }

    private void HandleLevelChanged(string id, int level)
    {
        if (storageUpgrade != null && id == storageUpgrade.id)
        {
            ApplyRows();
        }
    }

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

    private void SubscribeStorage(IStorageContainer container)
    {
        if (ReferenceEquals(storage, container))
        {
            return;
        }

        if (storage != null)
        {
            storage.OnChanged -= RefreshIfOpen;
        }

        storage = container;
        if (storage != null)
        {
            storage.OnChanged += RefreshIfOpen;
        }
    }

    // ───────── 표시 ─────────

    private void RefreshAll()
    {
        if (storageView == null || storage == null)
        {
            return;
        }

        storageSnapshot.Clear();
        storageViewItems.Clear();
        foreach (StoredItem stored in storage.Items)
        {
            storageSnapshot.Add(stored);
            storageViewItems.Add(new StorageViewItem
            {
                label = ItemName(stored.item),
                icon = stored.item != null ? stored.item.icon : null,
                origin = stored.origin,
                size = StorageGridLayout.SizeOf(stored.item, stored.rotated),
                rotated = stored.rotated,
                count = stored.count
            });
        }

        storageView.ShowStorage(storage.Columns, storage.Rows, storageViewItems);

        // 가방: GetItems()(뭉친 개수만큼 풀려 있다)를 같은 아이템끼리 Limit개씩 묶어 뭉치로 만들고(처음 나온 순서),
        // bagColumns열 규칙으로 자동 배치해 보여준다(볼주머니는 GetItems에 없다).
        bagSnapshot.Clear();
        bagCounts.Clear();
        bagViewItems.Clear();
        IInventory inventory = InventoryProvider.Current;
        IReadOnlyList<ItemData> items = inventory != null ? inventory.GetItems() : null;
        if (items != null)
        {
            var totals = new Dictionary<ItemData, int>();
            var order = new List<ItemData>();
            foreach (ItemData item in items)
            {
                if (item == null)
                {
                    continue;
                }

                if (!totals.ContainsKey(item))
                {
                    totals[item] = 0;
                    order.Add(item);
                }

                totals[item]++;
            }

            foreach (ItemData item in order)
            {
                int limit = Mathf.Max(1, StorageStackRule.Limit(item));
                for (int left = totals[item]; left > 0; left -= limit)
                {
                    bagSnapshot.Add(item);
                    bagCounts.Add(Mathf.Min(left, limit));
                }
            }
        }

        int bagRows = StorageGridLayout.AutoLayout(bagSnapshot, bagColumns, minBagRows, bagOrigins, bagSizes);
        for (int i = 0; i < bagSnapshot.Count; i++)
        {
            bagViewItems.Add(new StorageViewItem
            {
                label = ItemName(bagSnapshot[i]),
                icon = bagSnapshot[i] != null ? bagSnapshot[i].icon : null,
                origin = bagOrigins[i],
                size = bagSizes[i],
                count = bagCounts[i]
            });
        }

        storageView.ShowBag(bagColumns, bagRows, bagViewItems);
    }

    private static string ItemName(ItemData item)
    {
        if (item == null)
        {
            return "(없음)";
        }

        return string.IsNullOrEmpty(item.displayName) ? item.name : item.displayName;
    }
}
