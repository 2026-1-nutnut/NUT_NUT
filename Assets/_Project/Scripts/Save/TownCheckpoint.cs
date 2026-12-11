using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

[Serializable]
internal sealed class SavedStack
{
    public string item;
    public long id;
    public Vector2Int cell, size;
    public bool rotated;
    public int count, uses;
    public float cooldown;
    public Vector3[] worldSizes;

    internal static SavedStack Capture(InventoryPlacement? slot, SaveCatalog assets)
    {
        if (!slot.HasValue) return new SavedStack();
        var p = slot.Value;
        return new SavedStack { item = assets.Key(p.Item), id = p.Id, cell = p.Position, size = p.Size,
            rotated = p.IsRotated, count = p.Count, uses = p.RemainingUses, cooldown = p.CooldownRemaining,
            worldSizes = Enumerable.Range(0, p.Count).Select(i => p.WorldSizeAt(i) ?? Vector3.zero).ToArray() };
    }

    internal InventoryPlacement? Read(SaveCatalog assets)
    {
        if (string.IsNullOrEmpty(item)) return null;
        if (id < 0 || id == long.MaxValue || count < 1 || count > 5 || size.x < 1 || size.y < 1 ||
            worldSizes == null || worldSizes.Length != count) throw new InvalidDataException("가방 데이터 오류");
        var sizes = Array.ConvertAll(worldSizes, s => s == Vector3.zero ? (Vector3?)null : s);
        return new InventoryPlacement(id, assets.Resolve<ItemData>(item), cell, size, rotated, count, uses,
            sizes, cooldown > 0 ? Time.timeAsDouble + cooldown : 0d);
    }
}

[Serializable]
internal sealed class TownCheckpoint
{
    [Serializable] internal struct Counter { public string key; public int value; }
    [Serializable] internal struct Stored { public string item; public Vector2Int cell; public int count; public bool rotated; }
    [Serializable] internal struct Furniture
    {
        public string scene, prefab;
        public Vector3 position, scale;
        public Quaternion rotation;
        public Bounds bounds;
        public int uses;
        public float cooldown;
    }

    public int version, day, acorns, extraRows, selectedSlot;
    public int treeAcornsHarvested;
    public Vector3[] fallenTreeAcorns;
    public int fishingCasts;
    public bool fishingAndTreesUnlocked;
    public CasinoPlayDay casino;
    public bool tutorialCompleted;
    public int tutorialNextLine;
    public DayPhase phase;
    public string bag;
    public SavedStack pouch, shoes, wornBag;
    public SavedStack[] items;
    public long[] shortcuts;
    public Counter[] upgrades, purchases;
    public Stored[] storage;
    public Furniture[] decorations;

    internal static SaveCatalog Catalog => Resources.Load<SaveCatalog>("TownSaveCatalog");
    internal static Counter[] Counters(IEnumerable<KeyValuePair<string, int>> values) =>
        values.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new Counter { key = p.Key, value = p.Value }).ToArray();

    internal static TownCheckpoint Capture(GameManager game, PlayerInventory player)
    {
        var catalog = Catalog;
        var store = NestStorageProvider.Current;
        var save = new TownCheckpoint { version = 3, day = game.CurrentDay, phase = game.CurrentPhase,
            treeAcornsHarvested = TownTreeHarvest.CountOn(game.CurrentDay),
            fallenTreeAcorns = TownTreeHarvest.DropsOn(game.CurrentDay),
            fishingCasts = FishingDay.UsedOn(game.CurrentDay),
            fishingAndTreesUnlocked = TownUnlocks.FishingAndTrees,
            casino = CasinoPlayDay.Capture(game.CurrentDay),
            tutorialCompleted = TownIntroCutscene.Completed, tutorialNextLine = TownIntroCutscene.NextLine,
            extraRows = store.Rows - NestStorageProvider.BaseRows,
            upgrades = Counters(NestStateProvider.Current.Levels),
            purchases = ShopState.Day == game.CurrentDay ? Counters(ShopState.Purchases) : Array.Empty<Counter>(),
            storage = store.Items.Select(s => new Stored { item = catalog.Key(s.item), cell = s.origin,
                count = s.count, rotated = s.rotated }).ToArray(),
            decorations = NestInteriorPlacement.SaveDecorations(catalog) };
        player.WriteCheckpoint(save, catalog);
        return save;
    }

    internal static TownCheckpoint Parse(string json)
    {
        if (string.IsNullOrEmpty(json) || json.Length > 2_000_000) throw new InvalidDataException("세이브 크기 오류");
        var s = JsonUtility.FromJson<TownCheckpoint>(json);
        if (s == null || s.version is not (1 or 2 or 3) || s.tutorialNextLine < 0 || s.day < 1 || s.day == int.MaxValue ||
            (s.version == 3 && (s.casino == null || !s.casino.ValidFor(s.day))) ||
            s.phase is not (DayPhase.MorningNest or DayPhase.EveningSort) || s.items == null ||
            s.treeAcornsHarvested < 0 || s.treeAcornsHarvested > TownTreeHarvest.DailyLimit ||
            (s.fallenTreeAcorns != null && (s.fallenTreeAcorns.Length > s.treeAcornsHarvested ||
                s.fallenTreeAcorns.Any(p => !float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z)))) ||
            s.storage == null || s.upgrades == null || s.purchases == null || s.decorations == null ||
            s.shortcuts?.Length != PlayerInventory.QuickSlotCount || s.acorns < 0 || s.extraRows < 0 || s.extraRows > 1000 ||
            s.fishingCasts < 0 || s.fishingCasts > FishingDay.Limit)
            throw new InvalidDataException("지원하지 않거나 손상된 세이브입니다.");
        if (s.version == 1)
            s.tutorialCompleted = s.day > 1 || s.phase == DayPhase.EveningSort;
        if (s.version < 3) s.casino = null;
        // Older saves omitted the unlock flag but may record use of either activity.
        s.fishingAndTreesUnlocked |= s.treeAcornsHarvested > 0 || s.fishingCasts > 0;
        return s;
    }

    // Resolve and validate every section before changing any live game state.
    internal Action Prepare(PlayerInventory player)
    {
        var assets = Catalog;
        var restoreInventory = player.PrepareCheckpoint(this, assets);
        var store = new NestStorage(NestStorageProvider.Columns, NestStorageProvider.BaseRows);
        store.SetExtraRows(extraRows);
        foreach (var s in storage)
        {
            var item = assets.Resolve<ItemData>(s.item);
            if (s.count < 1 || !store.CanPlace(item, s.cell, s.rotated) ||
                store.TryPlace(item, s.count, s.cell, s.rotated) != s.count) throw new InvalidDataException("창고 데이터 오류");
        }
        var nest = new NestState();
        foreach (var level in upgrades)
        {
            if (string.IsNullOrEmpty(level.key) || level.value < 0) throw new InvalidDataException("둥지 데이터 오류");
            nest.SetLevel(level.key, level.value);
        }
        var furniture = NestInteriorPlacement.PrepareDecorations(decorations, assets);
        return () => {
            TownTreeHarvest.Restore(day, treeAcornsHarvested, fallenTreeAcorns);
            restoreInventory();
            NestStorageProvider.Restore(store);
            NestStateProvider.Restore(nest);
            ShopState.Restore(day, purchases);
            FishingDay.Restore(day, fishingCasts);
            TownUnlocks.RestoreProgress(fishingAndTreesUnlocked);
            CasinoPlayDay.Restore(day, casino);
            furniture();
            TownIntroCutscene.RestoreProgress(tutorialCompleted, tutorialNextLine);
        };
    }
}
