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
        BagData bag = fixtures.Bag();
        Require(player.TryAdd(bag.item) && player.TryEquipBag(bag), "Equip large fixture bag");
        long bagId = Find(player, bag.item).Id;
        Require(player.TryMove(bagId, new Vector2Int(7, 6), false), "Put removed bag beyond fallback bounds");
        int inventoryEvents = 0;
        int bagEvents = 0;
        bool consistentDuringEvent = false;
        player.OnInventoryChanged += () =>
        {
            inventoryEvents++;
            consistentDuringEvent = player.CurrentBag == null && player.BagWidth == 8 && player.BagHeight == 3;
        };
        player.OnBagChanged += changed => { if (changed == null) bagEvents++; };
        Require(player.CanDiscardPlacement(bagId), "Fit check excludes the discarded bag placement");
        Require(player.TryDiscardPlacement(bagId, out InventoryPlacement removed), "Discard last equipped bag");
        Check(checks, removed.Id == bagId && player.CurrentBag == null && player.BagWidth == 8 &&
            player.BagHeight == 3 && player.Placements.Count == 0 && inventoryEvents == 1 && bagEvents == 1 &&
            consistentDuringEvent,
            "last equipped bag discard excludes its footprint and publishes an atomic 8x3 fallback");
    }

    private static void CheckRejectedFallback(Fixtures fixtures, List<string> checks)
    {
        PlayerInventory player = fixtures.Player();
        BagData bag = fixtures.Bag();
        ItemData edgeItem = fixtures.Item("discard_edge_fixture", new Vector2Int(2, 1));
        Require(player.TryAdd(bag.item) && player.TryEquipBag(bag) && player.TryAdd(edgeItem), "Create fallback rejection fixture");
        long bagId = Find(player, bag.item).Id;
        Require(player.TryMove(Find(player, edgeItem).Id, new Vector2Int(7, 5), true), "Put retained rotated item outside fallback");
        Require(player.TrySetPouch(edgeItem), "Preserve pouch on rejection");
        player.AddAcorns(23);
        var before = new Snapshot(player);
        int inventoryEvents = 0;
        int bagEvents = 0;
        player.OnInventoryChanged += () => inventoryEvents++;
        player.OnBagChanged += _ => bagEvents++;
        Check(checks, !player.CanDiscardPlacement(bagId) && !player.TryDiscardPlacement(bagId, out _) &&
            !player.CanDiscardPlacement(long.MaxValue) && !player.TryDiscardPlacement(long.MaxValue, out _) &&
            before.Matches(player) && inventoryEvents == 0 && bagEvents == 0,
            "overflowing fallback and unknown IDs preserve bag, placements, rotation, pouch and currency with zero events");
    }

    private static void CheckDuplicateBag(Fixtures fixtures, List<string> checks)
    {
        PlayerInventory player = fixtures.Player();
        BagData bag = fixtures.Bag();
        Require(player.TryAdd(bag.item) && player.TryAdd(bag.item) && player.TryEquipBag(bag), "Own two copies of equipped bag");
        InventoryPlacement selected = player.Placements[1];
        InventoryPlacement retained = player.Placements[0];
        int inventoryEvents = 0;
        int bagEvents = 0;
        player.OnInventoryChanged += () => inventoryEvents++;
        player.OnBagChanged += _ => bagEvents++;
        Require(player.TryDiscardPlacement(selected.Id, out InventoryPlacement removed), "Discard one duplicate bag");
        Check(checks, removed.Equals(selected) && player.CurrentBag == bag && player.BagWidth == 8 &&
            player.BagHeight == 7 && player.Placements.Count == 1 && player.Placements[0].Equals(retained) &&
            inventoryEvents == 1 && bagEvents == 0,
            "discarding one owned bag copy retains equipped bag and size while another copy remains");
    }

    private static void CheckEquippedPouchBag(Fixtures fixtures, List<string> checks)
    {
        PlayerInventory player = fixtures.Player();
        BagData bag = fixtures.Bag();
        Require(player.TryAdd(bag.item) && player.TryEquipBag(bag), "Equip pouch bag fixture");
        Require(player.TryMoveToPouch(Find(player, bag.item).Id), "Move equipped bag to pouch");
        long pouchId = player.PouchPlacement.Value.Id;
        int inventoryEvents = 0;
        int bagEvents = 0;
        player.OnInventoryChanged += () => inventoryEvents++;
        player.OnBagChanged += _ => bagEvents++;
        Require(player.TryDiscardPlacement(pouchId, out InventoryPlacement removed), "Discard last equipped bag from pouch");
        Check(checks, removed.Id == pouchId && !player.PouchPlacement.HasValue && player.CurrentBag == null &&
            player.BagWidth == 8 && player.BagHeight == 3 && inventoryEvents == 1 && bagEvents == 1,
            "last equipped bag in pouch also falls back to 8x3 with one event of each kind");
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

        public BagData Bag()
        {
            var bag = ScriptableObject.CreateInstance<BagData>();
            created.Add(bag);
            bag.id = "discard_large_bag_fixture";
            bag.height = 7;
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
