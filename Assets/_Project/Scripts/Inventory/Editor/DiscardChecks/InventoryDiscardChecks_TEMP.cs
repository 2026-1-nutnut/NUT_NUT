using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Run through Unity MCP in Play mode. Every fixture is temporary and isolated
// from the scene inventory, including the equipment ownership subscription.
public static class InventoryDiscardChecks_TEMP
{
    public static object Run()
    {
        if (!Application.isPlaying)
            throw new InvalidOperationException("Enter Play mode before running discard checks.");

        IInventory originalProvider = InventoryProvider.Current;
        var checks = new List<string>();
        using (var fixtures = new Fixtures())
        {
            CheckStackRemoval(fixtures, checks);
            CheckPouchRemoval(fixtures, checks);
            CheckBagFallback(fixtures, checks);
            CheckRejectedFallback(fixtures, checks);
            CheckDuplicateBag(fixtures, checks);
            CheckEquippedPouchBag(fixtures, checks);
            CheckFootwearEffects(fixtures, checks);
        }
        Check(checks, ReferenceEquals(InventoryProvider.Current, originalProvider),
            "fixtures preserve the scene InventoryProvider");
        return new { passed = checks.Count, checks };
    }

    private static void CheckStackRemoval(Fixtures fixtures, List<string> checks)
    {
        var grid = new GridInventory(8, 3);
        ItemData cotton = fixtures.Item("cotton", Vector2Int.one);
        ItemData longItem = fixtures.Item("discard_rotation_fixture", new Vector2Int(2, 1));
        for (int i = 0; i < 10; i++) Require(grid.TryAdd(cotton), "Create two full stacks");
        Require(grid.TryAdd(longItem), "Create rotated item");
        long retainedId = grid.Placements[0].Id;
        long selectedId = grid.Placements[1].Id;
        long rotatedId = grid.Placements[2].Id;
        Require(grid.TryMove(retainedId, new Vector2Int(7, 2), false), "Move retained stack");
        Require(grid.TryMove(rotatedId, new Vector2Int(4, 0), true), "Rotate retained item");
        Require(grid.TryGetPlacement(retainedId, out InventoryPlacement retained), "Read retained stack");
        Require(grid.TryGetPlacement(rotatedId, out InventoryPlacement rotated), "Read rotated item");
        grid.AddAcorns(17);
        int inventoryEvents = 0;
        grid.OnInventoryChanged += () => inventoryEvents++;

        Require(grid.CanRemovePlacement(selectedId, 8, 3), "Selected stack can be discarded");
        Require(grid.TryRemovePlacement(selectedId, 8, 3, out InventoryPlacement removed), "Discard selected stack");
        Check(checks, removed.Id == selectedId && removed.Item == cotton && removed.Count == 5 &&
            !grid.TryGetPlacement(selectedId, out _) && inventoryEvents == 1,
            "selected placement removes its entire five-unit stack with one inventory event");
        Check(checks, grid.TryGetPlacement(retainedId, out InventoryPlacement afterRetained) &&
            afterRetained.Equals(retained) && grid.TryGetPlacement(rotatedId, out InventoryPlacement afterRotated) &&
            afterRotated.Equals(rotated) && grid.GetItems().Count == 6 && grid.Acorns == 17,
            "other identical stack, position, rotation, units and currency are preserved");

        var before = new List<InventoryPlacement>(grid.Placements);
        inventoryEvents = 0;
        Check(checks, !grid.CanRemovePlacement(long.MaxValue, 8, 3) &&
            !grid.TryRemovePlacement(long.MaxValue, 8, 3, out _) &&
            !grid.CanRemovePlacement(retainedId, 0, 3) &&
            !grid.TryRemovePlacement(retainedId, 8, 0, out _) &&
            SamePlacements(before, grid.Placements) && grid.GetItems().Count == 6 &&
            grid.BagWidth == 8 && grid.BagHeight == 3 && grid.Acorns == 17 && inventoryEvents == 0,
            "unknown placement and invalid dimensions reject without state changes or events");

        Require(grid.Remove(cotton), "Use existing single-item removal");
        Check(checks, grid.TryGetPlacement(retainedId, out InventoryPlacement reduced) && reduced.Count == 4 &&
            grid.GetItems().Count == 5 && inventoryEvents == 1,
            "existing Remove(ItemData) contract still removes one unit");
    }

    private static void CheckPouchRemoval(Fixtures fixtures, List<string> checks)
    {
        var grid = new GridInventory(8, 3);
        ItemData item = fixtures.Item("discard_pouch_fixture", Vector2Int.one);
        Require(grid.TryAdd(item) && grid.TrySetPouch(item), "Create matching bag and pouch items");
        InventoryPlacement retained = grid.Placements[0];
        InventoryPlacement pouch = grid.PouchPlacement.Value;
        int inventoryEvents = 0;
        grid.OnInventoryChanged += () => inventoryEvents++;
        Require(grid.TryGetPlacement(pouch.Id, out InventoryPlacement found) && found.Equals(pouch), "Find pouch by ID");
        Require(grid.TryRemovePlacement(pouch.Id, 8, 3, out InventoryPlacement removed), "Discard pouch by ID");
        Check(checks, removed.Equals(pouch) && grid.GetPouch() == null && !grid.PouchPlacement.HasValue &&
            grid.Placements.Count == 1 && grid.Placements[0].Equals(retained) &&
            grid.GetItems().Count == 1 && inventoryEvents == 1,
            "pouch discard removes only its selected placement and emits one event");
    }

    private static void CheckBagFallback(Fixtures fixtures, List<string> checks)
    {
        PlayerInventory player = fixtures.Player();
        BagData bag = fixtures.Bag(3);
        Require(player.TryAdd(bag.item), "Add three-row fixture bag");
        long bagId = Find(player, bag.item).Id;
        Require(player.TryEquipBag(bag, bagId) && player.BagHeight == 3 &&
            player.Placements.Count == 0 && player.GetItems().Count == 0,
            "The equipped bag does not occupy storage");
        ItemData edgeItem = fixtures.Item("third_row_fixture", Vector2Int.one);
        Require(player.TryAdd(edgeItem) && player.TryMove(Find(player, edgeItem).Id, new Vector2Int(0, 2), false),
            "Place an item on the row that will be removed");
        Require(!player.CanUnequipBag && !player.TryUnequipBag() && player.CurrentBag == bag && player.BagHeight == 3,
            "The three-row bag stays equipped when the last row is occupied");
        Require(player.Remove(edgeItem), "Clear the third row");
        int inventoryEvents = 0;
        int bagEvents = 0;
        bool consistentDuringEvent = false;
        player.OnInventoryChanged += () =>
        {
            inventoryEvents++;
            consistentDuringEvent = player.CurrentBag == null && player.BagWidth == 8 && player.BagHeight == 2;
        };
        player.OnBagChanged += changed => { if (changed == null) bagEvents++; };
        Require(!player.CanDiscardPlacement(bagId) && !player.TryDiscardPlacement(bagId, out _),
            "Worn bags are excluded from storage discard operations");
        Require(player.TryUnequipBag(), "Unequip three-row fixture bag");
        Check(checks, player.TryGetPlacement(bagId, out var returned) && returned.Item == bag.item &&
            player.CurrentBag == null && player.BagWidth == 8 && player.BagHeight == 2 &&
            player.Placements.Count == 1 && inventoryEvents == 1 && bagEvents == 1 &&
            consistentDuringEvent,
            "unequipping returns the same bag copy and removes one row atomically");
    }

    private static void CheckRejectedFallback(Fixtures fixtures, List<string> checks)
    {
        PlayerInventory player = fixtures.Player();
        BagData bag = fixtures.Bag();
        ItemData edgeItem = fixtures.Item("discard_edge_fixture", new Vector2Int(2, 1));
        Require(player.TryAdd(bag.item) && player.TryEquipBag(bag) && player.TryAdd(edgeItem), "Create fallback rejection fixture");
        Require(player.TryMove(Find(player, edgeItem).Id, new Vector2Int(7, 5), true), "Put retained rotated item outside fallback");
        Require(player.TrySetPouch(edgeItem), "Preserve pouch on rejection");
        player.AddAcorns(23);
        var before = new Snapshot(player);
        int inventoryEvents = 0;
        int bagEvents = 0;
        player.OnInventoryChanged += () => inventoryEvents++;
        player.OnBagChanged += _ => bagEvents++;
        Check(checks, !player.CanUnequipBag && !player.TryUnequipBag() &&
            !player.CanDiscardPlacement(long.MaxValue) && !player.TryDiscardPlacement(long.MaxValue, out _) &&
            before.Matches(player) && inventoryEvents == 0 && bagEvents == 0,
            "overflowing fallback and unknown IDs preserve bag, placements, rotation, pouch and currency with zero events");

        Require(player.TryMove(Find(player, edgeItem).Id, Vector2Int.zero, true), "Return retained item to base bounds");
        ItemData filler = fixtures.Item("discard_full_base_fixture", Vector2Int.one);
        for (int i = 0; i < 14; i++) Require(player.TryAdd(filler), "Fill all 16 base cells");
        Require(player.Placements.Count == 15 && player.BagHeight == 7, "Full fallback fixture is valid");
        before = new Snapshot(player);
        inventoryEvents = bagEvents = 0;
        Check(checks, !player.CanUnequipBag && !player.TryUnequipBag() && before.Matches(player) &&
            inventoryEvents == 0 && bagEvents == 0,
            "unequipping is rejected when the base grid has no room for the worn bag");

        for (int i = 0; i < 8; i++) Require(player.TryAdd(filler), "Fill the third row before swapping");
        BagData smaller = fixtures.Bag(3);
        player.ClearPouch();
        Require(player.TrySetPouch(smaller.item), "Set the incoming bag in the pouch");
        long sourceId = player.PouchPlacement.Value.Id;
        before = new Snapshot(player);
        inventoryEvents = bagEvents = 0;
        Check(checks, !player.CanEquipBag(smaller, sourceId) && !player.TryEquipBag(smaller, sourceId) &&
            before.Matches(player) && inventoryEvents == 0 && bagEvents == 0,
            "an unsuccessful swap preserves the equipped bag and the exact incoming pouch copy");
    }

    private static void CheckDuplicateBag(Fixtures fixtures, List<string> checks)
    {
        PlayerInventory player = fixtures.Player();
        BagData bag = fixtures.Bag();
        Require(player.TryAdd(bag.item) && player.TryAdd(bag.item), "Store two copies of the same bag");
        InventoryPlacement selected = player.Placements[1];
        InventoryPlacement worn = player.Placements[0];
        Require(player.TryEquipBag(bag, worn.Id) && player.Placements.Count == 1 &&
            player.Placements[0].Equals(selected), "Wearing the selected copy leaves the other copy in the grid");
        int inventoryEvents = 0;
        int bagEvents = 0;
        player.OnInventoryChanged += () => inventoryEvents++;
        player.OnBagChanged += _ => bagEvents++;
        Require(player.TryDiscardPlacement(selected.Id, out InventoryPlacement removed), "Discard one duplicate bag");
        Check(checks, removed.Equals(selected) && player.CurrentBag == bag && player.BagWidth == 8 &&
            player.BagHeight == 7 && player.Placements.Count == 0 && !player.TryGetPlacement(worn.Id, out _) &&
            inventoryEvents == 1 && bagEvents == 0,
            "discarding a stored duplicate leaves the separately equipped copy and size intact");
    }

    private static void CheckEquippedPouchBag(Fixtures fixtures, List<string> checks)
    {
        PlayerInventory player = fixtures.Player();
        BagData bag = fixtures.Bag();
        Require(player.TryAdd(bag.item) && player.TrySetPouch(bag.item), "Store matching grid and pouch bags");
        var retained = Find(player, bag.item);
        var pouch = player.PouchPlacement.Value;
        int inventoryEvents = 0;
        int bagEvents = 0;
        player.OnInventoryChanged += () => inventoryEvents++;
        player.OnBagChanged += _ => bagEvents++;
        Require(player.TryEquipBag(bag, pouch.Id), "Equip the exact pouch copy");
        Check(checks, !player.PouchPlacement.HasValue && player.CurrentBag == bag &&
            player.BagWidth == 8 && player.BagHeight == 7 && player.Placements[0].Equals(retained) &&
            player.Placements.Count == 1 && inventoryEvents == 1 && bagEvents == 1,
            "equipping from the pouch clears that copy while preserving the identical grid placement");
    }

    private static void CheckFootwearEffects(Fixtures fixtures, List<string> checks)
    {
        PlayerInventory player = fixtures.Player();
        ItemData shoe = fixtures.Item("discard_boots_fixture", Vector2Int.one, ItemCategory.Gear);
        Require(player.TryAdd(shoe) && player.TryAdd(shoe), "Own duplicate footwear");
        ItemEquipment equipment = fixtures.Equipment(player, shoe);
        Require(equipment.TryEquip(shoe), "Equip effect fixture");
        Require(Mathf.Approximately(equipment.SpeedMultiplier, 1.4f) &&
            Mathf.Approximately(equipment.NoiseMultiplier, 0.5f), "Apply fixture footwear effects");
        int equipmentEvents = 0;
        int inventoryEvents = 0;
        equipment.OnEquipmentChanged += () => equipmentEvents++;
        player.OnInventoryChanged += () => inventoryEvents++;
        Require(player.TryDiscardPlacement(player.Placements[1].Id, out _), "Discard duplicate footwear");
        Check(checks, equipment.Equipped != null && Mathf.Approximately(equipment.SpeedMultiplier, 1.4f) &&
            Mathf.Approximately(equipment.NoiseMultiplier, 0.5f) && equipmentEvents == 0 && inventoryEvents == 1,
            "footwear effects remain while another owned copy exists");
        Require(player.TryDiscardPlacement(Find(player, shoe).Id, out _), "Discard last equipped footwear");
        Check(checks, equipment.Equipped == null && Mathf.Approximately(equipment.SpeedMultiplier, 1f) &&
            Mathf.Approximately(equipment.NoiseMultiplier, 1f) && equipmentEvents == 1 && inventoryEvents == 2,
            "last footwear discard clears actual speed and noise effects through inventory notification");
    }

    private static InventoryPlacement Find(PlayerInventory player, ItemData item)
    {
        foreach (InventoryPlacement placement in player.Placements)
            if (placement.Item == item) return placement;
        throw new InvalidOperationException("Fixture placement was not found.");
    }

    private static bool SamePlacements(IReadOnlyList<InventoryPlacement> expected, IReadOnlyList<InventoryPlacement> actual)
    {
        if (expected.Count != actual.Count) return false;
        for (int i = 0; i < expected.Count; i++)
            if (!expected[i].Equals(actual[i])) return false;
        return true;
    }

    private static void Check(List<string> checks, bool result, string description)
    {
        Require(result, description);
        checks.Add(description);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Snapshot
    {
        private readonly BagData bag;
        private readonly int width, height, acorns;
        private readonly List<InventoryPlacement> placements;
        private readonly InventoryPlacement? pouch;
        private readonly List<ItemData> items;

        public Snapshot(PlayerInventory player)
        {
            bag = player.CurrentBag;
            width = player.BagWidth;
            height = player.BagHeight;
            acorns = player.Acorns;
            placements = new List<InventoryPlacement>(player.Placements);
            pouch = player.PouchPlacement;
            items = new List<ItemData>(player.GetItems());
        }

        public bool Matches(PlayerInventory player)
        {
            if (player.CurrentBag != bag || player.BagWidth != width || player.BagHeight != height ||
                player.Acorns != acorns || !Nullable.Equals(pouch, player.PouchPlacement) ||
                !SamePlacements(placements, player.Placements) || items.Count != player.GetItems().Count)
                return false;
            for (int i = 0; i < items.Count; i++)
                if (items[i] != player.GetItems()[i]) return false;
            return true;
        }
    }

    private sealed class Fixtures : IDisposable
    {
        private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        public ItemData Item(string id, Vector2Int size, ItemCategory category = ItemCategory.Material)
        {
            var item = ScriptableObject.CreateInstance<ItemData>();
            created.Add(item);
            item.id = id;
            item.displayName = id;
            item.iconSize = size;
            item.category = category;
            return item;
        }

        public BagData Bag(int height = 7)
        {
            var bag = ScriptableObject.CreateInstance<BagData>();
            created.Add(bag);
            bag.id = "discard_large_bag_fixture";
            bag.height = height;
            bag.item = Item("discard_large_bag_fixture", Vector2Int.one, ItemCategory.Gear);
            return bag;
        }

        public PlayerInventory Player()
        {
            var go = new GameObject("DiscardInventoryFixture_TEMP");
            go.SetActive(false);
            created.Add(go);
            return go.AddComponent<PlayerInventory>();
        }

        public ItemEquipment Equipment(PlayerInventory player, ItemData shoe)
        {
            var profile = ScriptableObject.CreateInstance<ItemEquipmentProfile>();
            created.Add(profile);
            profile.item = shoe;
            profile.speedMultiplier = 1.4f;
            profile.movementNoiseMultiplier = 0.5f;
            var go = new GameObject("DiscardEquipmentFixture_TEMP");
            go.SetActive(false);
            created.Add(go);
            ItemEquipment equipment = go.AddComponent<ItemEquipment>();
            var serialized = new SerializedObject(equipment);
            SerializedProperty profiles = serialized.FindProperty("profiles");
            profiles.arraySize = 1;
            profiles.GetArrayElementAtIndex(0).objectReferenceValue = profile;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(true);
            // Bind only this temporary equipment component, avoiding replacement
            // of the scene provider and its other equipment/UI subscribers.
            MethodInfo bind = typeof(ItemEquipment).GetMethod("BindInventory", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(bind != null, "Equipment inventory binding is available");
            bind.Invoke(equipment, new object[] { player });
            return equipment;
        }

        public void Dispose()
        {
            for (int i = created.Count - 1; i >= 0; i--)
            {
                UnityEngine.Object instance = created[i];
                if (instance is GameObject go) go.SetActive(false);
                if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
            }
        }
    }
}
