using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class RaidLootSpawner
{
    [SerializeField, Tooltip("Use the collector estate's room-specific assortment and guaranteed upstairs heirloom.")]
    private bool mansionAssortment;

    [SerializeField, Min(0), Tooltip("Exact total base value for the playable mansion. Zero uses the original assortment.")]
    private int mansionLootBudget;

    private const string MansionHallRoom = "1F_Hall";
    internal bool UsesMansionLootBudget => mansionAssortment && mansionLootBudget > 0;

    private Rect[] GetMansionHallLootExclusions()
    {
        var scene = gameObject.scene;
        var roots = scene.GetRootGameObjects();
        // Keep both stair flights clear and avoid putting hall loot in the overlapping foyer.
        return roots.SelectMany(root => root.GetComponentsInChildren<BoxCollider>())
            .Where(collider => collider.enabled && !collider.isTrigger && collider.name == "Stair Walk Surface")
            .Select(collider => LootFootprint(collider.bounds))
            .Concat(roots.SelectMany(root => root.GetComponentsInChildren<RoomZone>())
                .Where(room => room.Floor == 1 && room.RoomId != MansionHallRoom)
                .Select(room => LootFootprint(room.GetComponent<Collider>().bounds)))
            .ToArray();
    }

    private static Rect LootFootprint(Bounds bounds)
    {
        return Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);
    }

    private static bool FitsBudgetedMansionRoom(RoomZone room, ItemData item)
    {
        if (room.RoomId == MansionHallRoom)
            return item.id is "portable_radio" or "game_console" or "jukebox" or "turntable" or "mirror_ball" or "jack_in_the_box";

        if (item is RaidUtilityItemData)
            return room.RoomId is "1F_Foyer" or "1F_Study" or "1F_CaretakerBedroom" or "2F_WorkshopStorage";

        return item.id switch
        {
            "acorn" => room.RoomId is "1F_Foyer" or "1F_Pantry" or "1F_Dining" or "1F_Kitchen",
            "chestnut" or "mixed_nuts" => room.RoomId is "1F_Pantry" or "1F_Dining" or "1F_Kitchen",
            "cotton" or "cloth" => room.RoomId is "1F_CaretakerBedroom" or "1F_GuestRoom" or "2F_Dressing",
            "nail" or "screw" or "metal_toolbox" =>
                room.RoomId is "2F_WorkshopStorage" or "2F_PrivateStorage" or "2F_RestorationWorkshop",
            "ceramic_teapot" or "vacuum_flask" => room.RoomId is "1F_Dining" or "1F_Kitchen" or "1F_Study",
            "game_console" or "portable_radio" or "leather_notebook" =>
                room.RoomId is "1F_Study" or "2F_Bedroom" or "2F_SonBedroom" or "2F_FamilyLounge",
            "jukebox" or "turntable" or "mirror_ball" or "jack_in_the_box" =>
                room.RoomId is "1F_MusicLounge" or "2F_Gallery" or "2F_Collection" or "2F_FamilyLounge",
            "gold_watch" or "ring" =>
                room.RoomId is "1F_Study" or "2F_Gallery" or "2F_Collection" or "2F_Dressing" or "2F_Bedroom",
            _ => IsInteriorLoot(item) && room.RoomId is "2F_Gallery" or "2F_Collection" or "2F_RestorationWorkshop"
        };
    }

    private bool PlanBudgetedMansionLoot(System.Random random, List<LootCandidate> candidates,
        List<LootCandidate> placed, bool reserveQuestItems)
    {
        var optionsByItem = candidates.ToLookup(candidate => candidate.Model.Item.id);
        var acorns = optionsByItem["acorn"].ToList();
        var watches = optionsByItem["gold_watch"].ToList();
        var utilities = optionsByItem.Where(group => group.First().Model.Item is RaidUtilityItemData)
            .Select(group => group.ToList()).ToList();
        var merchandise = optionsByItem.Where(group => group.Key != "acorn" &&
            group.First().Model.Item is not RaidUtilityItemData && group.First().Model.Value > 0).ToList();
        var feet = playerBody.bounds.center;
        feet.y = playerBody.bounds.min.y;
        bool includeStarryNight = random.Next(3) == 0;

        for (int attempt = 0; attempt < PlacementRetries; attempt++)
        {
            placed.Clear();
            if (reserveQuestItems && !ReserveQuestLoot(random, candidates, placed)) continue;

            int ammo = placed.Count(item => RaidAcornSling.IsAcorn(item.Model.Item));
            for (; ammo < 3; ammo++)
                if (!TryPlaceCountedItem(random, acorns, placed, false, ammo == 0 ? feet : null)) break;
            if (ammo < 3) continue;

            if (!placed.Any(item => item.Model.Item.id == "gold_watch") &&
                !TryPlaceCountedItem(random, watches, placed, true)) continue;
            if (!placed.Any(item => item.Model.Item is RaidUtilityItemData))
                TryPlaceRandomType(random, new List<List<LootCandidate>>(utilities), placed, true);

            int remainingValue = mansionLootBudget - placed.Sum(item => item.Model.Value);
            if (remainingValue < 0) continue;
            var reservedCounts = placed.GroupBy(item => item.Model.Item.id)
                .ToDictionary(group => group.Key, group => group.Count());
            var copies = new List<(List<LootCandidate> Options, int Value)>();
            foreach (var group in merchandise.OrderBy(_ => random.Next()))
            {
                var options = group.Where(candidate => !placed.Any(item => LootOverlaps(item, candidate))).ToList();
                if (options.Count == 0) continue;
                int value = options[0].Model.Value;
                int limit = group.Key == "picture_frame_4"
                    ? (includeStarryNight || attempt == PlacementRetries - 1 ? 1 : 0)
                    : value switch
                    {
                        >= 150 => 5,
                        >= 120 => 4,
                        >= 90 => 3,
                        _ when value % 5 != 0 => 3,
                        _ => 1
                    };
                reservedCounts.TryGetValue(group.Key, out int reserved);
                for (int i = reserved; i < limit; i++) copies.Add((options, value));
            }

            var selected = SelectMansionMerchandise(copies, remainingValue);
            if (selected != null && selected.All(options => TryPlaceCountedItem(random, options, placed, true)))
                return true;
        }

        placed.Clear();
        return false;
    }

    private static List<List<LootCandidate>> SelectMansionMerchandise(
        List<(List<LootCandidate> Options, int Value)> copies, int budget)
    {
        // Among the exact totals available, prefer the plan with the fewest pickups.
        int unavailable = copies.Count + 1;
        var minimumCount = new int[copies.Count + 1, budget + 1];
        for (int value = 1; value <= budget; value++) minimumCount[0, value] = unavailable;
        for (int i = 1; i <= copies.Count; i++)
        {
            int price = copies[i - 1].Value;
            for (int value = 1; value <= budget; value++)
            {
                int withoutCopy = minimumCount[i - 1, value];
                int withCopy = price <= value ? minimumCount[i - 1, value - price] + 1 : unavailable;
                minimumCount[i, value] = Mathf.Min(withoutCopy, withCopy);
            }
        }
        if (minimumCount[copies.Count, budget] == unavailable) return null;

        var selected = new List<(List<LootCandidate> Options, int Value)>();
        for (int i = copies.Count; i > 0 && budget > 0; i--)
        {
            if (minimumCount[i, budget] == minimumCount[i - 1, budget]) continue;
            var copy = copies[i - 1];
            selected.Add(copy);
            budget -= copy.Value;
        }
        // Secure the larger display pieces before filling the remaining spots.
        return selected.OrderByDescending(copy => copy.Options[0].Model.Bounds.size.sqrMagnitude)
            .Select(copy => copy.Options).ToList();
    }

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
