using System.Collections.Generic;
using UnityEngine;

public sealed partial class RaidLootSpawner
{
    [SerializeField, Tooltip("Use the collector estate's room-specific assortment and guaranteed upstairs heirloom.")]
    private bool mansionAssortment;

    private static bool FitsMansionRoom(string room, ItemData item)
    {
        if (item == null) return false;
        if (item is RaidUtilityItemData) return room is "1F_Laundry" or "2F_Study";
        return item.id switch
        {
            "acorn" => room is "1F_Pantry" or "1F_Dining" or "2F_Study",
            "chestnut" or "mixed_nuts" => room is "1F_Pantry" or "1F_Dining",
            "cloth" or "cotton" or "nail" or "screw" => room == "1F_Laundry",
            "ceramic_teapot" or "vacuum_flask" => room == "1F_Dining",
            "portable_radio" or "jack_in_the_box" => room == "1F_Salon",
            "leather_notebook" or "game_console" => room == "2F_Study",
            "gold_watch" or "ring" => room is "2F_Collection" or "2F_Dressing",
            _ => IsInteriorLoot(item) && room is "2F_Collection" or "2F_Bedroom"
        };
    }

    private bool PlanMansionLoot(System.Random random, List<LootCandidate> candidates, List<LootCandidate> placed)
    {
        placed.Clear();
        var heirlooms = new List<LootCandidate>();
        var provisions = new List<LootCandidate>();
        var deskPrizes = new List<LootCandidate>();
        var acorns = new List<LootCandidate>();
        var utilities = new Dictionary<string, List<LootCandidate>>();
        var furnishings = new Dictionary<string, List<LootCandidate>>();
        var sale = new Dictionary<string, List<LootCandidate>>();

        foreach (var candidate in candidates)
        {
            var item = candidate.Model.Item;
            if (item.id == "gold_watch") heirlooms.Add(candidate);
            if (candidate.RequiresPush && item.id is "leather_notebook" or "game_console")
                deskPrizes.Add(candidate);
            if (item.id is "chestnut" or "mixed_nuts" && candidate.Room.RoomId == "1F_Pantry")
                provisions.Add(candidate);
            if (RaidAcornSling.IsAcorn(item))
            {
                acorns.Add(candidate);
                continue;
            }
            var group = item is RaidUtilityItemData ? utilities : IsInteriorLoot(item) ? furnishings : sale;
            if (!group.TryGetValue(item.id, out var options)) group[item.id] = options = new();
            options.Add(candidate);
        }

        // Reserve the reason to visit the dangerous wing and an attainable first-room reward
        // before placing anything optional. Prefer the reachable top of furniture at the vault.
        if (!TryPlaceCountedItem(random, heirlooms, placed, true) ||
            !TryPlaceCountedItem(random, provisions, placed, true)) return false;
        // Reserve the space to push the stool before optional pickups can block the puzzle.
        if (TryPlaceCountedItem(random, deskPrizes, placed, true))
            sale.Remove(placed[placed.Count - 1].Model.Item.id);
        var feet = playerBody.bounds.center;
        feet.y = playerBody.bounds.min.y;
        int ammo = random.Next(2, 5);
        for (int i = 0; i < ammo; i++)
            if (!TryPlaceCountedItem(random, acorns, placed, false, i == 0 ? feet : null)) return false;

        var tools = new List<List<LootCandidate>>(utilities.Values);
        int utilityCount = random.Next(2, 5);
        for (int i = 0; i < utilityCount; i++)
        {
            if (tools.Count == 0) tools.AddRange(utilities.Values);
            if (!TryPlaceRandomType(random, tools, placed, true)) return false;
        }
        if (random.Next(2) == 0) PlaceInterior(random, furnishings, placed);
        sale.Remove("gold_watch");
        var merchandise = new List<List<LootCandidate>>(sale.Values);
        int count = random.Next(6, 10);
        for (int i = 0; i < count && merchandise.Count > 0; i++)
            if (!TryPlaceRandomType(random, merchandise, placed, true)) break;
        return true;
    }
}
