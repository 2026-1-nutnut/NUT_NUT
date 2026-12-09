using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class RaidLootSpawner
{
    [SerializeField, Tooltip("Use the collector estate's room-specific assortment and guaranteed upstairs heirloom.")]
    private bool mansionAssortment;

    private const int MansionValuablePrice = 90;

    private static bool FitsMansionRoom(string room, ItemData item)
    {
        if (item == null) return false;
        if (item is RaidUtilityItemData) return room is "1F_Laundry" or "2F_Study";
        return item.id switch
        {
            "acorn" => room is "1F_Pantry" or "1F_Dining" or "2F_Study",
            "chestnut" or "mixed_nuts" => room is "1F_Pantry" or "1F_Dining",
            "cloth" or "cotton" or "nail" or "screw" or "metal_toolbox" => room == "1F_Laundry",
            "ceramic_teapot" or "vacuum_flask" => room == "1F_Dining",
            "jukebox" or "jack_in_the_box" => room is "1F_Salon" or "2F_Collection",
            "portable_radio" or "turntable" => room is "1F_Salon" or "2F_Bedroom",
            "mirror_ball" => room is "1F_Salon" or "2F_Dressing",
            "leather_notebook" or "game_console" => room is "2F_Study" or "2F_Bedroom",
            "gold_watch" or "ring" => room is "2F_Collection" or "2F_Dressing",
            _ => IsInteriorLoot(item) && room is "2F_Collection" or "2F_Bedroom"
        };
    }

    private bool PlanMansionLoot(System.Random random, List<LootCandidate> candidates, List<LootCandidate> placed)
    {
        placed.Clear();
        var provisions = new List<LootCandidate>();
        var deskPrizes = new List<LootCandidate>();
        var acorns = new List<LootCandidate>();
        var tools = new Dictionary<string, List<LootCandidate>>();
        var merchandise = new Dictionary<string, List<LootCandidate>>();
        var rooms = new Dictionary<RoomZone, List<LootCandidate>>();
        // The collector's most expensive painting stays a discovery across repeat raids.
        bool hasStarryNight = random.Next(3) == 0;
        foreach (var candidate in candidates)
        {
            var item = candidate.Model.Item;
            if (!hasStarryNight && item.id == "picture_frame_4") continue;
            if (RaidAcornSling.IsAcorn(item))
            {
                acorns.Add(candidate);
                continue;
            }
            var byType = item is RaidUtilityItemData ? tools : merchandise;
            if (!byType.TryGetValue(item.id, out var options)) byType[item.id] = options = new();
            options.Add(candidate);
            if (item is RaidUtilityItemData) continue;
            if (!rooms.TryGetValue(candidate.Room, out var inRoom)) rooms[candidate.Room] = inRoom = new();
            inRoom.Add(candidate);
            if (candidate.RequiresPush && item.id is "leather_notebook" or "game_console") deskPrizes.Add(candidate);
            if (candidate.Room.RoomId == "1F_Pantry" && item.id is "chestnut" or "mixed_nuts")
                provisions.Add(candidate);
        }

        // Reserve the stool landing, a collector's heirloom and a first-room reward before filling shelves.
        TryPlaceCountedItem(random, deskPrizes, placed, true);
        if (!merchandise.TryGetValue("gold_watch", out var watches) ||
            !TryPlaceCountedItem(random, watches, placed, true) ||
            !TryPlaceCountedItem(random, provisions, placed, true)) return false;

        var feet = playerBody.bounds.center;
        feet.y = playerBody.bounds.min.y;
        int ammo = random.Next(3, 5);
        for (int i = 0; i < ammo; i++)
            if (!TryPlaceCountedItem(random, acorns, placed, false, i == 0 ? feet : null)) return false;

        var utilityTypes = tools.Values.ToList();
        int toolCount = random.Next(2, 4);
        for (int i = 0; i < toolCount; i++)
            if (!TryPlaceRandomType(random, utilityTypes, placed, true)) break;

        var valuables = merchandise.Values.Where(options => options[0].Model.Value >= MansionValuablePrice &&
            !placed.Any(p => p.Model.Item == options[0].Model.Item)).ToList();
        int desiredValuables = random.Next(5, 7);
        int reservedValuables = placed.Count(p => p.Model.Value >= MansionValuablePrice);
        for (int i = reservedValuables; i < desiredValuables; i++)
            if (!TryPlaceRandomType(random, valuables, placed, true)) break;

        foreach (var room in rooms)
            if (!placed.Any(p => p.Room == room.Key))
                TryPlaceCountedItem(random, room.Value, placed, true);

        var seen = new HashSet<string>(placed.Select(p => p.Model.Item.id));
        var freshTypes = merchandise.Values.Where(options => !seen.Contains(options[0].Model.Item.id)).ToList();
        int desiredTypes = random.Next(18, 21);
        while (seen.Count < desiredTypes && TryPlaceRandomType(random, freshTypes, placed, true))
            seen.Add(placed[^1].Model.Item.id);

        // Extra household goods can repeat, but don't clone the same painting or give the player a row of watches.
        var household = merchandise.Values.Where(options => !IsInteriorLoot(options[0].Model.Item) &&
            options[0].Model.Value < MansionValuablePrice).ToList();
        int desiredCount = random.Next(24, 29);
        while (placed.Count < desiredCount && household.Count > 0)
            TryPlaceRandomType(random, household, placed, true);
        return true;
    }
}
