#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class RaidDebugStart
{
    private const string MenuPath = "NutNut/Raid/Debug Mode";
    private const string ItemsPath = "Assets/_Project/Data/Items";
    private const string DebugBagPath = "Assets/_Project/Data/Bags/Bag_Large_TEMP.asset";
    private static string PreferenceKey => "NutNut.RaidDebugMode." + Application.dataPath;
    private static readonly string[] QuickItemIds = { "raid_firework", "raid_timer", "raid_hide_box", "acorn" };
    private static readonly (string Id, int Count)[] TestItems =
    {
        ("jukebox", 1), ("turntable", 1), ("jack_in_the_box", 1), ("mirror_ball", 1),
        ("raid_hide_box", 1), ("boots_of_swiftness", 1), ("quiet_shoes", 1), ("squeaky_shoes", 1),
        ("portable_radio", 1), ("raid_firework", 2), ("raid_timer", 1), ("acorn", 4)
    };

    internal static bool Enabled { get; private set; }

    [MenuItem(MenuPath)]
    private static void ToggleMode()
    {
        EditorPrefs.SetBool(PreferenceKey, !EditorPrefs.GetBool(PreferenceKey));
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateModeMenu()
    {
        Menu.SetChecked(MenuPath, EditorPrefs.GetBool(PreferenceKey));
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        Enabled = EditorPrefs.GetBool(PreferenceKey);
        SceneManager.sceneLoaded -= PrepareScene;
        if (Enabled) SceneManager.sceneLoaded += PrepareScene;
    }

    private static void PrepareScene(Scene scene, LoadSceneMode mode)
    {
        if (NutNut.Multiplayer.MultiplayerRoomServices.ActiveRound.HasValue) return;
        if (mode != LoadSceneMode.Single ||
            (scene.name != GameManager.DefaultSettlementSceneName && !GameManager.IsRaidScene(scene.name)))
            return;

        // Give each gameplay scene a temporary test inventory. The title still uses
        // Services' inventory, and the save system only saves that session inventory.
        if (InventoryProvider.Current is { } current)
            InventoryProvider.Unregister(current);
        var root = new GameObject("Raid Debug Inventory");
        SceneManager.MoveGameObjectToScene(root, scene);
        var inventory = root.AddComponent<PlayerInventory>();
        FillBag(inventory);
    }

    private static void FillBag(PlayerInventory inventory)
    {
        var bag = AssetDatabase.LoadAssetAtPath<BagData>(DebugBagPath);
        if (bag != null && bag.item != null && inventory.TryAdd(bag.item))
            inventory.TryEquipBag(bag);

        var catalog = new Dictionary<string, ItemData>(StringComparer.Ordinal);
        foreach (string path in AssetDatabase.FindAssets("t:ItemData", new[] { ItemsPath })
                     .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal))
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item != null && item.icon != null && !string.IsNullOrEmpty(item.id))
                catalog.TryAdd(item.id, item);
        }

        var seeded = new HashSet<string>(StringComparer.Ordinal);
        if (bag?.item != null) seeded.Add(bag.item.id);
        // Pack the larger interactive items before small loot fills the open spaces.
        foreach (var (id, count) in TestItems)
        {
            if (!catalog.TryGetValue(id, out var item)) continue;
            for (int i = 0; i < count && inventory.TryAdd(item); i++)
                seeded.Add(id);
        }

        var extras = catalog.Values.Where(item => !seeded.Contains(item.id))
            .OrderBy(item => item.iconSize.x * item.iconSize.y).ThenBy(item => item.id, StringComparer.Ordinal)
            .ToArray();
        // Reserve one fitting item per remaining category, then fill gaps with distinct items.
        foreach (var category in extras.GroupBy(item => item.category))
        {
            if (inventory.Placements.Any(placement => placement.Item.category == category.Key)) continue;
            foreach (var item in category)
            {
                if (!inventory.TryAdd(item)) continue;
                seeded.Add(item.id);
                break;
            }
        }
        foreach (var item in extras)
            if (!seeded.Contains(item.id)) inventory.TryAdd(item);

        for (int slot = 0; slot < QuickItemIds.Length; slot++)
            foreach (var placement in inventory.Placements)
            {
                if (placement.Item.id != QuickItemIds[slot]) continue;
                inventory.TryAssignQuickSlot(placement.Id, slot);
                break;
            }
        inventory.SelectQuickSlot(0);
    }
}
#endif
