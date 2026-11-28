using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

public static class InventoryEquipmentDropChecks_TEMP
{
    private static UnityEngine.InputSystem.InputSettings originalSettings;
    private static UnityEngine.InputSystem.InputSettings temporarySettings;
    private static UnityEngine.InputSystem.Keyboard keyboard, nativeKeyboard;
    private static UnityEngine.InputSystem.Mouse mouse, nativeMouse;
    public static void BeginVirtualInput()
    {
        if (originalSettings != null) throw new InvalidOperationException("Input validation already active.");
        originalSettings = UnityEngine.InputSystem.InputSystem.settings;
        nativeKeyboard = UnityEngine.InputSystem.Keyboard.current;
        nativeMouse = UnityEngine.InputSystem.Mouse.current;
        temporarySettings = UnityEngine.Object.Instantiate(originalSettings);
        temporarySettings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
        UnityEngine.InputSystem.InputSystem.settings = temporarySettings;
        keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("InventoryCheckKeyboard");
        mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>("InventoryCheckMouse");
        keyboard.MakeCurrent(); mouse.MakeCurrent();
    }
    public static void QueueOpenKey(bool down) => UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
        down ? new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.I) :
        new UnityEngine.InputSystem.LowLevel.KeyboardState());
    public static void QueueEscapeKey(bool down) => UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
        down ? new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape) :
        new UnityEngine.InputSystem.LowLevel.KeyboardState());
    public static void QueuePickupKey(bool down) => UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,
        down ? new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.E) :
        new UnityEngine.InputSystem.LowLevel.KeyboardState());
    public static void QueuePointer(float x,float y,bool down) => UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
        new UnityEngine.InputSystem.LowLevel.MouseState { position = new Vector2(x,y) }
            .WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, down));
    public static void EndVirtualInput()
    {
        if (keyboard != null && keyboard.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
        if (mouse != null && mouse.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
        if (originalSettings != null) UnityEngine.InputSystem.InputSystem.settings = originalSettings;
        if (nativeKeyboard != null && nativeKeyboard.added) nativeKeyboard.MakeCurrent();
        if (nativeMouse != null && nativeMouse.added) nativeMouse.MakeCurrent();
        if (temporarySettings != null) UnityEngine.Object.DestroyImmediate(temporarySettings);
        keyboard=null; mouse=null; originalSettings=null; temporarySettings=null;
    }
    public static object Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Sandbox_Items first.");
        var toggle = UnityEngine.Object.FindFirstObjectByType<InventoryToggle>();
        if (!toggle.IsVisible) toggle.Toggle();
        var ui = UnityEngine.Object.FindFirstObjectByType<InventoryUI>();
        var player = ui.Inventory;
        Require(ReferenceEquals(InventoryProvider.Current, player), "Scene inventory is not registered before checks");
        var grid = ui.GetComponentInChildren<BagGridUI>();
        var bagSlot = ui.GetComponentInChildren<BagEquipmentUI>();
        var shoeSlot = ui.GetComponentInChildren<FootwearEquipmentUI>();
        if (shoeSlot.Equipment == null) throw new InvalidOperationException("Sandbox_Items is required.");
        Canvas.ForceUpdateCanvases();
        var bagTarget = DropTargetCenter(bagSlot);
        var shoeTarget = DropTargetCenter(shoeSlot);
        var checks = new List<string>();
        var starter = AssetDatabase.LoadAssetAtPath<BagData>("Assets/_Project/Data/Bags/Bag_Starter.asset");
        var large = AssetDatabase.LoadAssetAtPath<BagData>("Assets/_Project/Data/Bags/Bag_Large_TEMP.asset");
        var cotton = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/_Project/Data/Items/Item_cotton.asset");
        if (player.CurrentBag == large || !player.OwnsBag(large)) Require(player.TryAdd(large.item), "Store large bag");
        if (!player.OwnsBag(starter)) Require(player.TryAdd(starter.item), "Own starter bag");
        Require(player.TryAdd(cotton), "Own material");
        ItemEquipmentProfile boot = null;
        foreach (var p in shoeSlot.Equipment.Profiles)
            if (p != null && p.item != null && p.item.id == "boots_of_swiftness") boot = p;
        Require(boot != null && player.TryAdd(boot.item), "Own boots");
        shoeSlot.Equipment.Unequip();
        int inventoryEvents = 0, bagEvents = 0, equipmentEvents = 0;
        Action changed = () => inventoryEvents++;
        Action<BagData> bagChanged = b => bagEvents++;
        Action equipped = () => equipmentEvents++;
        player.OnInventoryChanged += changed; player.OnBagChanged += bagChanged;
        shoeSlot.Equipment.OnEquipmentChanged += equipped;
        try
        {
            var before = Snapshot(player);
            var selected = Placement(player, large.item);
            var previousBag = player.CurrentBag;
            Drop(grid, selected.Id, bagTarget);
            Require(player.CurrentBag == large && !player.TryGetPlacement(selected.Id, out _) &&
                inventoryEvents == 1 && bagEvents == 1, "Bag drop must remove only the equipped copy from storage");
            before.Remove(selected);
            foreach (var retained in before)
                Require(player.TryGetPlacement(retained.Id, out var actual) && actual.Equals(retained), "A retained placement moved");
            if (previousBag != null && previousBag.item != null)
            {
                Require(player.Placements.Count == before.Count + 1 &&
                    new List<InventoryPlacement>(player.Placements).Exists(p => p.Item == previousBag.item && !before.Contains(p)),
                    "Worn bag must return to storage when swapped");
            }
            else Require(player.Placements.Count == before.Count, "Equip created a storage copy");
            checks.Add("bag drop / chosen copy worn / previous bag returned / one event");

            before = Snapshot(player); inventoryEvents = 0;
            Drop(grid, Placement(player, boot.item).Id, shoeTarget);
            Require(shoeSlot.Equipment.Equipped == boot && shoeSlot.Equipment.SpeedMultiplier == boot.speedMultiplier &&
                equipmentEvents == 1 && inventoryEvents == 0 && Same(before, player), "Boot drop / effect / unchanged grid");
            checks.Add("shoe drop / speed effect / unchanged grid");

            Drop(grid, Placement(player, cotton).Id, bagTarget);
            Drop(grid, Placement(player, starter.item).Id, shoeTarget);
            Require(player.CurrentBag == large && shoeSlot.Equipment.Equipped == boot && Same(before, player), "Wrong-slot rejection");
            checks.Add("wrong item types rejected");

            var material = Placement(player, cotton);
            Require(player.TryMove(material.Id, new Vector2Int(7, 6), false), "Edge setup");
            before = Snapshot(player); inventoryEvents = bagEvents = 0;
            Drop(grid, Placement(player, starter.item).Id, bagTarget);
            Require(player.CurrentBag == large && inventoryEvents == 0 && bagEvents == 0 && Same(before, player), "Shrink rejection changed state");
            checks.Add("out-of-bounds shrink rejected / zero events");
            Require(player.TryMove(material.Id, material.Position, material.IsRotated), "Restore edge item");

            before = Snapshot(player); inventoryEvents = bagEvents = 0;
            Begin(grid, Placement(player, starter.item).Id, bagTarget);
            Require(Same(before, player) && player.CurrentBag == large && inventoryEvents == 0, "Preview mutated inventory");
            grid.CancelDrag();
            Require(!grid.IsDragging && Same(before, player) && player.CurrentBag == large, "Cancel mutated inventory");
            checks.Add("pure preview / cancel preserves state");

            Drop(grid, Placement(player, starter.item).Id, new Vector2(-100,-100));
            Require(Same(before, player) && player.CurrentBag == large && inventoryEvents == 0, "Outside drop changed state");
            checks.Add("outside drop rejected");

            Begin(grid, Placement(player, starter.item).Id, bagTarget);
            toggle.Toggle();
            Require(!grid.IsDragging && Same(before, player), "Closing while dragging changed model");
            toggle.Toggle();
            checks.Add("close while dragging cancels");
            return new { passed = checks.Count, checks, bag = player.CurrentBag.id,
                shoe = shoeSlot.Equipment.Equipped.item.id, speed = shoeSlot.Equipment.SpeedMultiplier };
        }
        finally
        {
            player.OnInventoryChanged -= changed; player.OnBagChanged -= bagChanged;
            shoeSlot.Equipment.OnEquipmentChanged -= equipped;
            if (grid.IsDragging) grid.CancelDrag();
        }
    }
    public static object RunViewRecovery()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Sandbox_Items first.");
        var toggle = UnityEngine.Object.FindFirstObjectByType<InventoryToggle>();
        if (!toggle.IsVisible) toggle.Toggle();
        var ui = UnityEngine.Object.FindFirstObjectByType<InventoryUI>();
        var grid = ui.GetComponentInChildren<BagGridUI>();
        var before = Snapshot(ui.Inventory);
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        // Reproduce a script reload: view children survive but managed caches do not.
        ((List<BagSlotUI>)typeof(BagGridUI).GetField("slots", flags).GetValue(grid)).Clear();
        ((List<BagSlotUI>)typeof(BagGridUI).GetField("itemViews", flags).GetValue(grid)).Clear();
        grid.Refresh(ui.Inventory);
        CheckGridViews(grid, ui.Inventory);

        // Also repair a stray active cell when the normal cache is still valid.
        var stray = UnityEngine.Object.Instantiate(grid.GetSlot(0, 0), grid.transform, false);
        stray.name = "BagSlot_TEMP_orphan";
        grid.Refresh(ui.Inventory);
        CheckGridViews(grid, ui.Inventory);
        for (int i = 0; i < 3; i++) { toggle.Toggle(); toggle.Toggle(); }
        CheckGridViews(grid, ui.Inventory);
        Require(Same(before, ui.Inventory), "View recovery changed inventory");
        return new { passed = 4, checks = new[] { "lost caches repaired", "orphan cell repaired",
            "three close/reopen cycles keep one grid", "placements preserved" },
            cells = grid.SlotCount, items = grid.ItemViewCount };
    }
    private static void CheckGridViews(BagGridUI grid, PlayerInventory player)
    {
        int cells = 0, items = 0;
        foreach (Transform child in grid.transform)
        {
            if (!child.gameObject.activeSelf) continue;
            if (child.name.StartsWith("BagSlot_TEMP_")) cells++;
            if (child.name == "InventoryItem_TEMP") items++;
        }
        Require(cells == player.BagWidth * player.BagHeight && cells == grid.SlotCount,
            "Duplicate or missing grid cells");
        Require(items == player.Placements.Count && items == grid.ItemViewCount,
            "Duplicate or missing item views");
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)grid.transform);
        var layout = grid.GetComponent<UnityEngine.UI.GridLayoutGroup>();
        var first = (RectTransform)grid.GetSlot(0, 0).transform;
        var last = (RectTransform)grid.GetSlot(grid.Columns - 1, grid.Rows - 1).transform;
        Vector2 origin = new Vector2(layout.padding.left, -layout.padding.top);
        Vector2 expected = origin + Vector2.Scale(layout.cellSize + layout.spacing,
            new Vector2(grid.Columns - 1, 1 - grid.Rows));
        Require(Vector2.Distance(first.anchoredPosition, origin) < .01f &&
            Vector2.Distance(last.anchoredPosition, expected) < .01f, "Grid cells overflow their rows");
    }
    private static Vector2 DropTargetCenter(Component slot)
    {
        using var serialized = new SerializedObject(slot);
        var area = serialized.FindProperty("dropArea")?.objectReferenceValue as RectTransform;
        Require(area != null, "Equipment drop area is not assigned: " + slot.name);
        return Center(area);
    }

    private static Vector2 Center(Transform t) => RectTransformUtility.WorldToScreenPoint(null,
        ((RectTransform)t).TransformPoint(((RectTransform)t).rect.center));
    private static InventoryPlacement Placement(PlayerInventory p, ItemData item)
    {
        foreach (var x in p.Placements) if (x.Item == item) return x;
        throw new Exception("Missing item: " + item.id);
    }
    private static PointerEventData Begin(BagGridUI grid,long id,Vector2 target)
    {
        BagSlotUI view = null;
        foreach(var v in grid.GetComponentsInChildren<BagSlotUI>()) if(v.PlacementId == id) view=v;
        Require(view != null, "Missing item view");
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        pointer.position = pointer.pressPosition = Center(view.transform);
        grid.BeginItemDrag(view,pointer); pointer.position=target; grid.DragItem(pointer);
        return pointer;
    }
    private static void Drop(BagGridUI grid,long id,Vector2 target) => grid.EndItemDrag(Begin(grid,id,target));
    private static List<InventoryPlacement> Snapshot(PlayerInventory p) => new List<InventoryPlacement>(p.Placements);
    private static bool Same(List<InventoryPlacement> a,PlayerInventory p)
    {
        if(a.Count != p.Placements.Count) return false;
        for(int i=0;i<a.Count;i++) if(!a[i].Equals(p.Placements[i])) return false;
        return true;
    }
    private static void Require(bool ok,string message) { if(!ok) throw new Exception(message); }
}
