using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class InventoryDebugHarness_TEMP : MonoBehaviour
{
    [SerializeField] private PlayerInventory standardInventory;
    [SerializeField] private PlayerInventory smallInventory;
    [SerializeField] private PlayerInventory largeInventory;
    [SerializeField] private Texture2D uiSampleIconAtlas;
    [SerializeField] private PlayerInventory uiSampleInventory;

    private readonly List<ItemData> temporaryItems = new List<ItemData>();
    private readonly List<ItemData> uiSampleItems = new List<ItemData>();
    private readonly List<Sprite> uiSampleSprites = new List<Sprite>();
    private PlayerInventory loadedSampleInventory;
    private int problemLogs;
    public int PassedChecks { get; private set; }
    public bool LastRunPassed { get; private set; }
    public int BagResizePassedChecks { get; private set; }
    public int StackPassedChecks { get; private set; }

    [ContextMenu("TEMP/Run Stack Checks")]
    public void RunStackChecks()
    {
        StackPassedChecks = 0;
        var definitions = new List<ItemData>();
        try
        {
            foreach (string id in new[] { "cotton", "nail", "screw" })
            {
                var item = CreateItem(id, 1, 1);
                item.id = id;
                definitions.Add(item);
                var single = new GridInventory(1, 1);
                int events = 0;
                single.OnInventoryChanged += () => events++;
                for (int i = 0; i < 5; i++)
                    Require(single.CanAdd(item) && single.TryAdd(item), "Stack did not accept five units.");
                Require(single.Placements.Count == 1 && single.Placements[0].Count == 5 &&
                    single.GetItems().Count == 5 && events == 5, "Stack count or event contract failed.");
                Require(!single.CanAdd(item) && !single.TryAdd(item) && events == 5,
                    "Full cell accepted sixth unit or emitted event.");
                long stableId = single.Placements[0].Id;
                Require(single.Remove(item) && single.Placements[0].Count == 4 &&
                    single.Placements[0].Id == stableId && single.GetItems().Count == 4 && single.TryAdd(item),
                    "Remove/refill did not preserve unit semantics.");
                StackPassedChecks++;
            }
            var material = definitions[0];
            var grid = new GridInventory(3, 1);
            for (int i = 0; i < 10; i++) Require(grid.TryAdd(material), "Overflow setup failed.");
            Require(grid.Placements.Count == 2 && grid.Placements[0].Count == 5 &&
                grid.Placements[1].Count == 5 && grid.GetItems().Count == 10, "Sixth unit did not start a new stack.");
            StackPassedChecks++;
            Require(grid.Remove(material), "Partial merge setup failed.");
            long source = grid.Placements[1].Id;
            int movedEvents = 0;
            grid.OnInventoryChanged += () => movedEvents++;
            Require(grid.TryMove(source, Vector2Int.zero, false) && grid.Placements[0].Count == 5 &&
                grid.Placements[1].Count == 4 && grid.GetItems().Count == 9 && movedEvents == 1,
                "Partial merge lost units or exceeded five.");
            Require(!grid.CanMove(source, Vector2Int.zero, false) &&
                !grid.TryMove(source, Vector2Int.zero, false) && movedEvents == 1, "Full target accepted a merge.");
            StackPassedChecks++;
            Require(grid.TryMove(source, new Vector2Int(2, 0), true) && grid.Placements[1].Count == 4,
                "Moving stack lost units.");
            Require(grid.TryMoveToPouch(grid.Placements[0].Id) && grid.Placements[0].Count == 4 &&
                grid.PouchPlacement.Value.Count == 1 && grid.GetItems().Count == 8,
                "Pouch must take one unit, not the whole stack.");
            Require(grid.TryMoveFromPouch(Vector2Int.zero, false) && grid.Placements[0].Count == 5 &&
                grid.GetItems().Count == 9 && grid.GetPouch() == null, "Pouch return did not merge one unit.");
            StackPassedChecks++;
            var mixed = new GridInventory(2, 1);
            Require(mixed.TryAdd(definitions[0]) && mixed.TryAdd(definitions[1]) &&
                !mixed.TryMove(mixed.Placements[1].Id, Vector2Int.zero, false), "Different materials merged.");
            var other = CreateItem("NonStackMaterial", 1, 1);
            definitions.Add(other);
            var normal = new GridInventory(1, 1);
            Require(normal.TryAdd(other) && !normal.TryAdd(other), "Unrelated item became stackable.");
            StackPassedChecks++;
            Debug.Log($"[InventoryDebugHarness_TEMP] STACK PASS {StackPassedChecks}/7", this);
        }
        finally
        {
            foreach (var item in definitions) Destroy(item);
        }
    }

    [ContextMenu("TEMP/Run Bag Resize Checks")]
    public void RunBagResizeChecks()
    {
        if (!Application.isPlaying) return;
        BagResizePassedChecks = 0;
        var testObject = new GameObject("BagResizeChecks_TEMP");
        testObject.SetActive(false);
        var player = testObject.AddComponent<PlayerInventory>();
        var starter = ScriptableObject.CreateInstance<BagData>();
        var larger = ScriptableObject.CreateInstance<BagData>();
        larger.height = 5;
        var invalid = ScriptableObject.CreateInstance<BagData>();
        invalid.height = 0;
        ItemData bar = CreateItem("ResizeBar", 2, 1);
        ItemData pouch = CreateItem("ResizePouch", 9, 9);
        ItemData bagItem = CreateItem("EquippableBag", 1, 1);
        bagItem.category = ItemCategory.Gear;
        Action changed = null;
        try
        {
            Require(player.CurrentBag == null && player.BagWidth == 8 && player.BagHeight == 3, "Eight-column fallback failed.");
            Require(player.TryEquipBag(starter) && player.TryAdd(bar), "Starter setup failed.");
            long id = player.Placements[0].Id;
            Require(player.TryMove(id, new Vector2Int(1, 0), true) && player.TrySetPouch(pouch), "Rotated/pouch setup failed.");
            player.AddAcorns(17);
            InventoryPlacement before = player.Placements[0];
            InventoryPlacement? pouchBefore = player.PouchPlacement;
            int inventoryEvents = 0;
            int bagEvents = 0;
            changed = () => { inventoryEvents++; Require(player.CurrentBag != null, "Bag identity unavailable during event."); };
            player.OnInventoryChanged += changed;
            player.OnBagChanged += bag => bagEvents++;
            Require(player.CanEquipBag(larger) && inventoryEvents == 0 && bagEvents == 0, "CanEquipBag changed state.");
            Require(player.TryEquipBag(larger) && player.BagWidth == 8 && player.BagHeight == 5 &&
                player.Placements[0].Equals(before) && inventoryEvents == 1 && bagEvents == 1, "Expansion changed placement or event counts.");
            BagResizePassedChecks++;
            Require(player.TryMove(id, new Vector2Int(7, 3), true), "Edge placement failed.");
            before = player.Placements[0];
            inventoryEvents = bagEvents = 0;
            Require(!player.CanEquipBag(starter) && !player.TryEquipBag(starter) &&
                player.CurrentBag == larger && player.BagWidth == 8 && player.BagHeight == 5 &&
                player.Placements[0].Equals(before) && inventoryEvents == 0 && bagEvents == 0, "Rejected shrink mutated state.");
            Require(!player.TryEquipBag(null) && !player.TryEquipBag(invalid) && inventoryEvents == 0 && bagEvents == 0, "Invalid resize mutated state.");
            BagResizePassedChecks++;
            Require(player.TryMove(id, Vector2Int.zero, true), "Return move failed.");
            before = player.Placements[0];
            inventoryEvents = bagEvents = 0;
            Require(player.TryEquipBag(starter) && player.CurrentBag == starter && player.BagWidth == 8 && player.BagHeight == 3 &&
                player.Placements[0].Equals(before) && inventoryEvents == 1 && bagEvents == 1, "Valid shrink failed.");
            BagResizePassedChecks++;
            Require(player.PouchPlacement.Equals(pouchBefore) && ReferenceEquals(player.GetPouch(), pouch) && player.Acorns == 17, "Resize changed pouch/currency.");
            BagResizePassedChecks++;
            inventoryEvents = bagEvents = 0;
            Require(player.TryEquipBag(starter) && inventoryEvents == 1 && bagEvents == 1, "Successful same-size request must emit once.");
            var grid = new GridInventory(6, 5);
            Require(grid.TryAdd(bar) && grid.TryMove(grid.Placements[0].Id, new Vector2Int(0, 4), false) &&
                !grid.CanResizeBag(6, 4) && !grid.TryResizeBag(6, 4) && grid.BagHeight == 5, "Height-only boundary accepted.");
            Require(grid.TryMove(grid.Placements[0].Id, new Vector2Int(4, 0), false) &&
                !grid.CanResizeBag(5, 5) && !grid.TryResizeBag(5, 5) && grid.BagWidth == 6, "Width-only boundary accepted.");
            BagResizePassedChecks++;
            player.OnInventoryChanged -= changed;
            changed = null;
            larger.item = bagItem;
            Require(!player.CanEquipBag(larger) && !player.TryEquipBag(larger), "Unowned bag was equipped.");
            Require(player.TryAdd(bagItem), "Add equippable bag.");
            long bagId = player.Placements[player.Placements.Count - 1].Id;
            Require(player.TryEquipBag(larger, bagId) && !player.TryGetPlacement(bagId, out _) &&
                !player.Remove(bagItem), "Wearing the bag must remove its occupied placement.");
            player.ClearPouch();
            Require(player.TrySetPouch(bagItem), "Added a separate copy to the pouch.");
            player.ClearPouch();
            Require(player.GetPouch() == null && player.CurrentBag == larger, "Clearing the pouch must keep the worn bag.");
            Require(player.TryUnequipBag() && player.TryGetPlacement(bagId, out _) && player.Remove(bagItem),
                "Unequipping must return the original bag to the grid.");
            BagResizePassedChecks++;
            Debug.Log($"[InventoryDebugHarness_TEMP] BAG RESIZE PASS {BagResizePassedChecks}/6", this);
        }
        finally
        {
            if (changed != null) player.OnInventoryChanged -= changed;
            Destroy(testObject);
            Destroy(starter);
            Destroy(larger);
            Destroy(invalid);
            Destroy(bar);
            Destroy(pouch);
            Destroy(bagItem);
            temporaryItems.Remove(bar);
            temporaryItems.Remove(pouch);
            temporaryItems.Remove(bagItem);
        }
    }

    [ContextMenu("TEMP/Load UI Sample")]
    public void LoadUISample()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("[InventoryDebugHarness_TEMP] Enter Play mode before loading the UI sample.", this);
            return;
        }
        ClearUISampleItems();
        loadedSampleInventory = uiSampleInventory != null ? uiSampleInventory : standardInventory;
        Require(loadedSampleInventory != null, "UI sample inventory reference is missing.");
        Empty(loadedSampleInventory);
        Require(loadedSampleInventory.TryAdd(CreateUISample("Nut_TEMP", 1, 1)), "UI sample unit did not fit.");
        Require(loadedSampleInventory.TryAdd(CreateUISample("Twig_TEMP", 2, 1)), "UI sample bar did not fit.");
        Require(loadedSampleInventory.TryAdd(CreateUISample("Cloth_TEMP", 2, 2)), "UI sample square did not fit.");
        Require(loadedSampleInventory.TrySetPouch(CreateUISample("Berry_TEMP", 1, 1)), "UI sample pouch failed.");
        loadedSampleInventory.AddAcorns(240);
        Debug.Log("[InventoryDebugHarness_TEMP] UI SAMPLE: bag=3 items / 7 occupied cells, pouch=Berry_TEMP, acorns=240", this);
    }

    private ItemData CreateUISample(string label, int width, int height)
    {
        ItemData item = ScriptableObject.CreateInstance<ItemData>();
        item.name = label;
        item.id = label;
        item.iconSize = new Vector2Int(width, height);
        int index = uiSampleItems.Count;
        string[] names = { "도토리", "나뭇가지", "포근한 천", "산딸기" };
        item.displayName = names[index];
        if (uiSampleIconAtlas != null)
        {
            float w = uiSampleIconAtlas.width / 2f;
            float h = uiSampleIconAtlas.height / 2f;
            var sprite = Sprite.Create(uiSampleIconAtlas, new Rect((index % 2) * w, (1 - index / 2) * h, w, h),
                new Vector2(0.5f, 0.5f), 100f);
            sprite.name = "TEMP_" + names[index];
            uiSampleSprites.Add(sprite);
            item.icon = sprite;
        }
        uiSampleItems.Add(item);
        return item;
    }

    private void OnDestroy() => ClearUISampleItems();

    private void ClearUISampleItems()
    {
        foreach (ItemData item in uiSampleItems)
        {
            if (item == null)
                continue;
            if (loadedSampleInventory != null)
            {
                while (loadedSampleInventory.Remove(item)) { }
                if (ReferenceEquals(loadedSampleInventory.GetPouch(), item))
                    loadedSampleInventory.ClearPouch();
            }
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }
        uiSampleItems.Clear();
        foreach (Sprite sprite in uiSampleSprites)
        {
            if (Application.isPlaying) Destroy(sprite);
            else DestroyImmediate(sprite);
        }
        uiSampleSprites.Clear();
        loadedSampleInventory = null;
    }

    [ContextMenu("TEMP/Run Inventory Checks 1-10")]
    public void RunAllChecks()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("[InventoryDebugHarness_TEMP] Enter Play mode, then run TEMP/Run Inventory Checks 1-10.", this);
            return;
        }

        PassedChecks = 0;
        LastRunPassed = false;
        problemLogs = 0;
        Application.logMessageReceived += CaptureProblemLog;
        Debug.Log("[InventoryDebugHarness_TEMP] BEGIN Play-mode checks 1-10", this);
        try
        {
            ItemData unit = CreateItem("Unit", 1, 1);
            ItemData bar = CreateItem("Bar", 2, 1);
            ItemData square = CreateItem("Square", 2, 2);
            RunCheck(1, "4x3: 12 units accepted, 13th rejected", () => CheckCapacity(unit));
            RunCheck(2, "fragmented free cells reject 2x2", () => CheckFragmentation(square));
            RunCheck(3, "row-major first-fit and removed footprint reused", () => CheckReuse(bar, square));
            RunCheck(4, "duplicate ItemData removed one at a time", () => CheckDuplicates(unit));
            RunCheck(5, "CanAdd is pure and agrees with TryAdd; invalid items rejected", () => CheckCanAdd(unit, bar, square));
            RunCheck(6, "one-item pouch is independent of bag cells", () => CheckPouch(unit, square));
            RunCheck(7, "acorn addition, spending, zero, negative and overflow rules", CheckAcorns);
            RunCheck(8, "exactly 8 events for 8 changes; failures/no-ops emit none", () => CheckEvents(unit, square));
            RunCheck(9, "2x2/6x4, minimum dimensions, no rotation, PlayerInventory delegation", () => CheckSizes(unit, bar));
            RunCheck(10, "no warnings/errors during checks", () => Require(problemLogs == 0, "Unexpected warnings/errors during harness execution."));
            LastRunPassed = PassedChecks == 10;
            Debug.Log($"[InventoryDebugHarness_TEMP] RESULT {(LastRunPassed ? "PASS" : "FAIL")} {PassedChecks}/10; warnings/errors={problemLogs}", this);
        }
        finally
        {
            Application.logMessageReceived -= CaptureProblemLog;
            foreach (ItemData item in temporaryItems)
                Destroy(item);
            temporaryItems.Clear();
        }
    }

    private ItemData CreateItem(string label, int width, int height)
    {
        ItemData item = ScriptableObject.CreateInstance<ItemData>();
        item.name = "TEMP_" + label;
        item.id = item.name;
        item.iconSize = new Vector2Int(width, height);
        temporaryItems.Add(item);
        return item;
    }

    private void RunCheck(int number, string description, Action check)
    {
        try
        {
            check();
            PassedChecks++;
            Debug.Log($"[InventoryDebugHarness_TEMP] PASS {number:00} {description}", this);
        }
        catch (Exception exception)
        {
            Debug.LogError($"[InventoryDebugHarness_TEMP] FAIL {number:00} {description}: {exception.Message}", this);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private void CaptureProblemLog(string message, string stackTrace, LogType type)
    {
        if (type == LogType.Warning || type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            problemLogs++;
    }

    private static void CheckCapacity(ItemData unit)
    {
        var bag = new GridInventory(4, 3);
        for (int i = 0; i < 12; i++)
        {
            Require(bag.TryAdd(unit), $"Unit {i + 1} was rejected.");
            Require(bag.Placements[i].Position == new Vector2Int(i % 4, i / 4), "First-fit is not row-major.");
        }
        Require(!bag.TryAdd(unit) && bag.GetItems().Count == 12, "Full bag accepted a 13th unit.");
    }

    private void CheckFragmentation(ItemData square)
    {
        var bag = new GridInventory(4, 3);
        var cells = new ItemData[12];
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i] = CreateItem("Fragment_" + i, 1, 1);
            Require(bag.TryAdd(cells[i]), "Could not prepare fragmentation case.");
        }
        for (int i = 0; i < cells.Length; i++)
            if ((i % 4 + i / 4) % 2 == 0)
                Require(bag.Remove(cells[i]), "Could not remove checkerboard cell.");
        Require(bag.GetItems().Count == 6, "Expected six free cells.");
        Require(!bag.CanAdd(square) && !bag.TryAdd(square), "2x2 incorrectly fitted fragmented space.");
    }

    private static void CheckReuse(ItemData bar, ItemData square)
    {
        var bag = new GridInventory(4, 3);
        Require(bag.TryAdd(bar) && bag.TryAdd(bar) && bag.TryAdd(square), "Mixed footprints did not fit.");
        Require(bag.Placements[1].Position == new Vector2Int(2, 0), "Second bar should start at (2,0).");
        Require(bag.Placements[2].Position == new Vector2Int(0, 1), "Square should start at (0,1).");
        Require(bag.Remove(bar) && bag.TryAdd(bar), "Removed footprint could not be reused.");
        Require(bag.Placements[2].Position == Vector2Int.zero, "First available hole was not reused.");
    }

    private static void CheckDuplicates(ItemData unit)
    {
        var bag = new GridInventory(2, 1);
        Require(bag.TryAdd(unit) && bag.TryAdd(unit), "Duplicate asset rejected.");
        Require(bag.Remove(unit) && bag.GetItems().Count == 1 && ReferenceEquals(bag.GetItems()[0], unit), "Remove did not remove exactly one occurrence.");
        Require(bag.Placements.Count == 1 && bag.Placements[0].Position == new Vector2Int(1, 0), "Wrong occurrence removed.");
        Require(bag.GetItems() is IList<ItemData> itemList && itemList.IsReadOnly, "Item view is writable.");
        Require(bag.Placements is IList<InventoryPlacement> placementList && placementList.IsReadOnly, "Placement view is writable.");
    }

    private void CheckCanAdd(ItemData unit, ItemData bar, ItemData square)
    {
        var bag = new GridInventory(2, 2);
        int events = 0;
        bag.OnInventoryChanged += () => events++;
        ItemData tooLarge = CreateItem("Oversized", 3, 1);
        ItemData invalid = CreateItem("Invalid", 0, 1);
        foreach (ItemData item in new[] { null, tooLarge, invalid, bar, square, bar, unit })
        {
            int beforeCount = bag.GetItems().Count;
            int beforeEvents = events;
            var before = new List<InventoryPlacement>(bag.Placements);
            bool canAdd = bag.CanAdd(item);
            Require(bag.CanAdd(item) == canAdd && bag.GetItems().Count == beforeCount && events == beforeEvents, "CanAdd changed state.");
            for (int i = 0; i < before.Count; i++)
                Require(bag.Placements[i].Equals(before[i]), "CanAdd changed a placement.");
            Require(bag.TryAdd(item) == canAdd, "CanAdd and TryAdd disagree.");
            Require(events == beforeEvents + (canAdd ? 1 : 0), "Unexpected add event count.");
        }
        Require(bag.GetItems().Count == 2, "Failed additions changed bag contents.");
    }

    private static void CheckPouch(ItemData unit, ItemData square)
    {
        var bag = new GridInventory(1, 1);
        Require(bag.TryAdd(unit) && !bag.TrySetPouch(null), "Pouch null or bag setup failed.");
        Require(bag.TrySetPouch(square) && ReferenceEquals(bag.GetPouch(), square), "Independent pouch rejected large item.");
        Require(!bag.TrySetPouch(unit) && bag.GetItems().Count == 1 && bag.Placements.Count == 1, "Occupied pouch accepted another item or changed the bag.");
        bag.ClearPouch();
        Require(bag.GetPouch() == null && bag.TrySetPouch(unit), "Cleared pouch could not be reused.");
        Require(bag.GetItems().Count == 1 && !bag.CanAdd(unit), "Pouch altered bag occupancy.");
    }

    private static void CheckAcorns()
    {
        var bag = new GridInventory(1, 1);
        bag.AddAcorns(0);
        bag.AddAcorns(-5);
        Require(bag.Acorns == 0 && !bag.SpendAcorns(-1) && bag.SpendAcorns(0), "Zero/negative currency rule failed.");
        bag.AddAcorns(10);
        Require(bag.SpendAcorns(4) && bag.Acorns == 6, "Normal spending failed.");
        Require(!bag.SpendAcorns(7) && bag.Acorns == 6, "Insufficient balance was spent.");
        bag.AddAcorns(int.MaxValue);
        Require(bag.Acorns == int.MaxValue, "Addition overflowed.");
        Require(bag.SpendAcorns(int.MaxValue) && bag.Acorns == 0, "Exact remaining balance could not be spent.");
    }

    private static void CheckEvents(ItemData unit, ItemData absent)
    {
        var bag = new GridInventory(1, 1);
        int events = 0;
        bag.OnInventoryChanged += () => events++;
        bag.CanAdd(unit);
        Require(!bag.TryAdd(null) && !bag.Remove(null) && !bag.Remove(absent) && !bag.TrySetPouch(null), "Invalid operation succeeded.");
        bag.ClearPouch();
        bag.AddAcorns(0);
        bag.AddAcorns(-1);
        Require(!bag.SpendAcorns(-1) && !bag.SpendAcorns(1) && bag.SpendAcorns(0) && events == 0, "No-op emitted an event.");
        Require(bag.TryAdd(unit) && events == 1, "Add event missing/duplicated.");
        Require(!bag.TryAdd(unit) && !bag.Remove(absent) && events == 1, "Failed bag operation emitted an event.");
        Require(bag.Remove(unit) && events == 2 && !bag.Remove(unit) && events == 2, "Remove event mismatch.");
        Require(bag.TrySetPouch(unit) && events == 3 && !bag.TrySetPouch(absent) && events == 3, "Pouch event mismatch.");
        bag.ClearPouch();
        Require(events == 4, "Clear pouch event mismatch.");
        bag.ClearPouch();
        Require(events == 4, "Empty clear emitted an event.");
        bag.AddAcorns(5);
        Require(events == 5 && !bag.SpendAcorns(-1) && !bag.SpendAcorns(6) && bag.SpendAcorns(0) && events == 5, "Currency no-op emitted an event.");
        Require(bag.SpendAcorns(3) && events == 6, "Spend event mismatch.");
        bag.AddAcorns(int.MaxValue);
        Require(events == 7, "Saturating add event mismatch.");
        bag.AddAcorns(1);
        Require(events == 7 && bag.SpendAcorns(int.MaxValue) && events == 8, "Unchanged saturated balance emitted an event or final spend failed.");
    }

    private void CheckSizes(ItemData unit, ItemData bar)
    {
        foreach (Vector2Int size in new[] { new Vector2Int(2, 2), new Vector2Int(6, 4) })
        {
            var bag = new GridInventory(size.x, size.y);
            for (int i = 0; i < size.x * size.y; i++)
                Require(bag.TryAdd(unit), "Configurable bag filled early.");
            Require(!bag.TryAdd(unit) && bag.BagWidth == size.x && bag.BagHeight == size.y, "Configurable capacity mismatch.");
        }
        var minimum = new GridInventory(0, -1);
        Require(minimum.BagWidth == 1 && minimum.BagHeight == 1 && minimum.TryAdd(unit) && !minimum.TryAdd(unit), "Minimum size not clamped to 1x1.");
        Require(!new GridInventory(1, 2).TryAdd(bar), "Item was incorrectly rotated.");
        CheckPlayerInventory(standardInventory, 8, 3, unit);
        CheckPlayerInventory(smallInventory, 8, 2, unit);
        CheckPlayerInventory(largeInventory, largeInventory.BagWidth, largeInventory.BagHeight, unit);
    }

    private static void CheckPlayerInventory(PlayerInventory player, int width, int height, ItemData unit)
    {
        Require(player != null, "Sandbox PlayerInventory reference is missing.");
        Require(player.BagWidth == width && player.BagHeight == height, "Inspector dimensions not used.");
        IInventory api = player;
        Empty(api);
        int events = 0;
        Action changed = () => events++;
        api.OnInventoryChanged += changed;
        try
        {
            for (int i = 0; i < width * height; i++)
                Require(api.CanAdd(unit) && api.TryAdd(unit), "PlayerInventory refused available cell.");
            Require(!api.CanAdd(unit) && !api.TryAdd(unit) && player.Placements.Count == width * height, "PlayerInventory full capacity mismatch.");
            Require(events == width * height && api.Remove(unit), "PlayerInventory bag events/removal failed.");
            Require(api.TrySetPouch(unit) && ReferenceEquals(api.GetPouch(), unit), "PlayerInventory pouch delegation failed.");
            api.ClearPouch();
            api.AddAcorns(3);
            Require(api.SpendAcorns(2) && api.Acorns == 1 && events == width * height + 5, "PlayerInventory currency/event delegation failed.");
            api.OnInventoryChanged -= changed;
            api.AddAcorns(1);
            Require(events == width * height + 5, "PlayerInventory event unsubscription failed.");
        }
        finally
        {
            api.OnInventoryChanged -= changed;
            Empty(api);
        }
    }

    private static void Empty(IInventory inventory)
    {
        var player = inventory as PlayerInventory;
        while (inventory.GetItems().Count > 0)
            Require(inventory.Remove(inventory.GetItems()[0]), "Could not clean up harness inventory.");
        if (player != null && player.CurrentBag != null)
            Require(player.TryUnequipBag(), "Unequip the bag before emptying this harness inventory.");
        while (inventory.GetItems().Count > 0)
            Require(inventory.Remove(inventory.GetItems()[0]), "Could not clean up harness inventory.");
        inventory.ClearPouch();
        Require(inventory.SpendAcorns(inventory.Acorns), "Could not clean up harness currency.");
    }
}
