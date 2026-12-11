using System.Collections.Generic;
using UnityEngine;

public sealed partial class RaidLootSpawner
{
    private const float SampleSpacing = 0.50f;
    private const float FurnitureSampleSpacing = 0.25f;
    private const float ShelfSampling = 0.12f;
    private const int PlacementRetries = 4;

    private readonly struct LootCandidate
    {
        public readonly Model Model;
        public readonly RoomZone Room;
        public readonly int Surface;
        public readonly Vector3 Center;
        public readonly Quaternion Rotation;
        public readonly Bounds Space;
        public readonly Bounds Access;
        public readonly float MinimumFeetY;
        public readonly bool OnFurniture;
        public readonly bool RequiresPush;

        public LootCandidate(Model model, RoomZone room, int surface, Vector3 center,
            Quaternion rotation, Bounds space, Bounds access, float minimumFeetY, bool onFurniture, bool requiresPush)
        {
            Model = model;
            Room = room;
            Surface = surface;
            Center = center;
            Rotation = rotation;
            Space = space;
            Access = access;
            MinimumFeetY = minimumFeetY;
            OnFurniture = onFurniture;
            RequiresPush = requiresPush;
        }
    }

    private List<LootCandidate> GetLootCandidates(List<Surface> surfaces, List<Model> options)
    {
        var candidates = new List<LootCandidate>();
        if (playerBody == null) return candidates;

        var mansionHallExclusions = UsesMansionLootBudget ? GetMansionHallLootExclusions() : System.Array.Empty<Rect>();
        var random = new System.Random(1739);
        int surfaceIndex = 0;
        foreach (var surface in surfaces)
        {
            surfaceIndex++;
            if (surface.decorOnly || surface.room == null) continue;
            var bounds = surface.collider.bounds;
            var roomBounds = surface.room.GetComponent<Collider>().bounds;
            Vector3 min = Vector3.Max(bounds.min, roomBounds.min);
            Vector3 max = Vector3.Min(bounds.max, roomBounds.max);
            if (min.x >= max.x || min.z >= max.z) continue;

            bool onFurniture = !surface.floorSampleY.HasValue && !RaidLootStepRoute.IsFloor(surface.collider);
            var exclusions = surface.room.RoomId == MansionHallRoom ? mansionHallExclusions : System.Array.Empty<Rect>();
            float spacing = useFixedItemCounts && onFurniture ? FurnitureSampleSpacing : SampleSpacing;
            if (mansionAssortment && !onFurniture) spacing = 1.2f;
            int columns = Mathf.Clamp(Mathf.CeilToInt((max.x - min.x) / spacing), 2, 15);
            int rows = Mathf.Clamp(Mathf.CeilToInt((max.z - min.z) / spacing), 2, 15);
            int layers = surface.includeLowerShelves
                ? Mathf.Clamp(Mathf.CeilToInt(bounds.size.y / ShelfSampling), 1, 30) : 1;

            foreach (var model in options)
            {
                if (mansionAssortment && !(UsesMansionLootBudget
                        ? FitsBudgetedMansionRoom(surface.room, model.Item)
                        : FitsMansionRoom(surface.room.RoomId, model.Item))) continue;
                if (!useFixedItemCounts && model.Value > Mathf.Max(1, Mathf.Max(minimumLootValue, maximumLootValue)))
                    continue;
                for (int column = 0; column < columns; column++)
                for (int row = 0; row < rows; row++)
                {
                    var rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                    var half = RotatedExtents(rotation, model.Bounds.extents);
                    float insetX = half.x + EdgeClearance;
                    float insetZ = half.z + EdgeClearance;
                    if (min.x + insetX >= max.x - insetX || min.z + insetZ >= max.z - insetZ)
                        continue;

                    float u = (column + Mathf.Lerp(0.25f, 0.75f, (float)random.NextDouble())) / columns;
                    float v = (row + Mathf.Lerp(0.25f, 0.75f, (float)random.NextDouble())) / rows;
                    var above = new Vector3(Mathf.Lerp(min.x + insetX, max.x - insetX, u),
                        (surface.floorSampleY ?? bounds.max.y) + SurfaceTolerance,
                        Mathf.Lerp(min.z + insetZ, max.z - insetZ, v));

                    float lastSurfaceY = float.PositiveInfinity;
                    for (int layer = 0; layer < layers; layer++, above.y -= ShelfSampling)
                    {
                        float rayLength = surface.includeLowerShelves
                            ? above.y - bounds.min.y + SurfaceTolerance : SurfaceTolerance * 2f;
                        if (!surface.collider.Raycast(new Ray(above, Vector3.down), out var support, rayLength) ||
                            support.normal.y < 0.95f || Mathf.Abs(lastSurfaceY - support.point.y) < SurfaceTolerance)
                            continue;
                        lastSurfaceY = support.point.y;
                        AddLootCandidate(candidates, surface, surfaceIndex, model, rotation, support.point, onFurniture, exclusions);
                    }
                }

                // A routed shelf can have a narrow pickup window around its landing.
                // Sample that window in addition to the room-wide surface grid.
                foreach (var route in stepRoutes)
                {
                    if (route == null || route.Surface != surface.collider || route.Room != surface.room ||
                        !validRoutes.TryGetValue(route, out bool valid) || !valid) continue;
                    for (int x = -4; x <= 4; x++)
                    for (int z = -4; z <= 4; z++)
                    {
                        var above = route.LandingFeet + new Vector3(x * 0.06f, 0.025f, z * 0.06f);
                        if (!surface.collider.Raycast(new Ray(above, Vector3.down), out var support, 0.10f) ||
                            support.normal.y < 0.95f) continue;
                        var rotation = Quaternion.Euler(0f, ((x + z + 8) % 4) * 45f, 0f);
                        AddLootCandidate(candidates, surface, surfaceIndex, model, rotation, support.point, onFurniture, exclusions);
                    }
                }
            }
        }
        return candidates;
    }

    private void AddLootCandidate(List<LootCandidate> candidates, Surface surface, int surfaceIndex,
        Model model, Quaternion rotation, Vector3 support, bool onFurniture, Rect[] exclusions)
    {
        if (!surface.room.Contains(support + Vector3.up * 0.04f) ||
            !TryGetSupportedCenter(surface.collider, support, rotation, model.Bounds.extents, out var center) ||
            Physics.CheckBox(center, model.Bounds.extents, rotation, SolidLayers, QueryTriggerInteraction.Ignore))
            return;

        var space = new Bounds(center, 2f * RotatedExtents(rotation, model.Bounds.extents) +
            Vector3.one * EdgeClearance);
        if (exclusions.Length != 0)
        {
            var footprint = LootFootprint(space);
            foreach (var exclusion in exclusions)
                if (exclusion.Overlaps(footprint)) return;
        }

        var visiblePoint = center + Vector3.up * (model.Bounds.extents.y * 0.55f);
        bool hasAccess = TryGetAccess(surface, support.y, center, visiblePoint, out var access, out float minimumFeetY);
        bool requiresPush = hasAccess && !float.IsNegativeInfinity(minimumFeetY);
        if (!hasAccess && (!useFixedItemCounts || !onFurniture ||
            !TryGetJumpAccess(surface, support, center, rotation, model.Bounds.extents, visiblePoint,
                out access, out minimumFeetY))) return;
        candidates.Add(new LootCandidate(model, surface.room, surfaceIndex, center, rotation, space, access,
            minimumFeetY, onFurniture, requiresPush));
    }

    private bool PlanLoot(System.Random random, List<LootCandidate> candidates, List<LootCandidate> placed)
    {
        if (mansionAssortment) return PlanMansionLoot(random, candidates, placed);
        if (useFixedItemCounts) return PlanHouseRaidLoot(random, candidates, placed);

        var starterAcorns = new List<LootCandidate>(2);
        if (GameManager.IsRaidScene(gameObject.scene.name) && playerBody != null)
            SelectStarterAcorns(candidates, starterAcorns);

        if (PlanLoot(random, candidates, placed, starterAcorns)) return true;
        if (starterAcorns.Count == 0) return false;
        starterAcorns.Clear();
        return PlanLoot(random, candidates, placed, starterAcorns);
    }

    private static bool ReserveQuestLoot(System.Random random, List<LootCandidate> candidates, List<LootCandidate> placed)
    {
        if (!RaidQuest_TEMP.HasPending) return true;
        int remainingRaids = Mathf.Max(1, 3 - RaidQuest_TEMP.Attempts);
        var reserved = new List<LootCandidate>();
        bool PlacePattern(RaidQuest_TEMP.QuestProgress state, string pattern, int required)
        {
            if (pattern == null) return true;
            int already = 0;
            foreach (var pair in state.Collected)
                if (RaidQuest_TEMP.Matches(pattern, pair.Key)) already += pair.Value;
            int quota = Mathf.CeilToInt(Mathf.Max(0, required - already) / (float)remainingRaids);
            foreach (var item in reserved)
                if (RaidQuest_TEMP.Matches(pattern, item.Model.Item.id)) quota--;
            var options = candidates.FindAll(c => RaidQuest_TEMP.Matches(pattern, c.Model.Item.id));
            for (int i = 0; i < quota; i++)
                if (!TryPlaceCountedItem(random, options, reserved, true)) return false;
            return true;
        }
        foreach (var state in RaidQuest_TEMP.Active)
        {
            if (state.Completed || state.Expired) continue;
            var quest = state.Quest;
            if (!PlacePattern(state, quest.Item, quest.Count) || !PlacePattern(state, quest.Item2, quest.Count2)) return false;
            if (quest.Hide && !reserved.Exists(c => c.Model.Item is RaidUtilityItemData
                { kind: RaidUtilityItemData.UtilityKind.HideBox }))
            {
                var hidingBoxes = candidates.FindAll(c => c.Model.Item is RaidUtilityItemData
                    { kind: RaidUtilityItemData.UtilityKind.HideBox });
                if (!TryPlaceCountedItem(random, hidingBoxes, reserved, false, preferFloor: true)) return false;
            }
        }

        foreach (var state in RaidQuest_TEMP.Active)
        {
            if (state.Completed || state.Expired) continue;
            var quest = state.Quest;
            int neededTypes = Mathf.Max(0, quest.Types - state.Collected.Count);
            int typeQuota = Mathf.CeilToInt(neededTypes / (float)remainingRaids);
            var fresh = new Dictionary<string, List<LootCandidate>>();
            foreach (var candidate in candidates)
            {
                var item = candidate.Model.Item;
                if (item == null || string.IsNullOrEmpty(item.id) || item is RaidUtilityItemData ||
                    state.Collected.ContainsKey(item.id)) continue;
                if (!fresh.TryGetValue(item.id, out var options)) fresh[item.id] = options = new List<LootCandidate>();
                options.Add(candidate);
            }
            var reservedTypes = new HashSet<string>();
            foreach (var item in reserved)
                if (item.Model.Item is not RaidUtilityItemData && !state.Collected.ContainsKey(item.Model.Item.id))
                    reservedTypes.Add(item.Model.Item.id);
            foreach (string id in reservedTypes) fresh.Remove(id);
            var choices = new List<List<LootCandidate>>(fresh.Values);
            while (reservedTypes.Count < typeQuota)
            {
                if (!TryPlaceRandomType(random, choices, reserved, true)) return false;
                reservedTypes.Add(reserved[reserved.Count - 1].Model.Item.id);
            }
            int totalQuota = Mathf.CeilToInt(Mathf.Max(0, quest.Total - state.CollectedTotal) / (float)remainingRaids);
            int count = 0;
            foreach (var item in reserved) if (item.Model.Item is not RaidUtilityItemData) count++;
            var allTypes = new Dictionary<string, List<LootCandidate>>();
            foreach (var candidate in candidates)
            {
                var item = candidate.Model.Item;
                if (item == null || string.IsNullOrEmpty(item.id) || item is RaidUtilityItemData) continue;
                if (!allTypes.TryGetValue(item.id, out var options)) allTypes[item.id] = options = new List<LootCandidate>();
                options.Add(candidate);
            }
            while (count < totalQuota)
            {
                if (choices.Count == 0) choices.AddRange(allTypes.Values);
                if (!TryPlaceRandomType(random, choices, reserved, false)) return false;
                count++;
            }
        }

        // Reserve quest items first, retaining only normal placements that do not obstruct them.
        var original = new List<LootCandidate>(placed);
        placed.Clear();
        placed.AddRange(reserved);
        foreach (var candidate in original)
        {
            bool overlap = false;
            foreach (var required in placed)
                if (LootOverlaps(candidate, required)) { overlap = true; break; }
            if (!overlap) placed.Add(candidate);
        }
        return true;
    }

    private bool PlanHouseRaidLoot(System.Random random, List<LootCandidate> candidates, List<LootCandidate> placed)
    {
        var acorns = new List<LootCandidate>();
        var utilities = new Dictionary<string, List<LootCandidate>>();
        var interiors = new Dictionary<string, List<LootCandidate>>();
        var saleLoot = new Dictionary<string, List<LootCandidate>>();
        foreach (var candidate in candidates)
        {
            var item = candidate.Model.Item;
            if (RaidAcornSling.IsAcorn(item))
            {
                acorns.Add(candidate);
                continue;
            }

            var byType = item is RaidUtilityItemData ? utilities : IsInteriorLoot(item) ? interiors : saleLoot;
            if (byType == saleLoot && (candidate.Model.Value <= 0 || candidate.Model.Value > maximumLootValue))
                continue;
            if (!byType.TryGetValue(item.id, out var options))
            {
                options = new List<LootCandidate>();
                byType.Add(item.id, options);
            }
            options.Add(candidate);
        }

        placed.Clear();
        int acornCount = random.Next(2, 5);
        int utilityCount = random.Next(2, 5);
        bool spawnInterior = random.Next(2) == 0;
        if (utilities.Count == 0 || acorns.Count < acornCount) return false;

        var bounds = playerBody.bounds;
        var spawnFeet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        var unusedUtilities = new List<List<LootCandidate>>(utilities.Count);
        for (int attempt = 0; attempt < PlacementRetries; attempt++)
        {
            placed.Clear();
            for (int i = 0; i < acornCount; i++)
                if (!TryPlaceCountedItem(random, acorns, placed, preferFurniture: false,
                        spawnFeet: i == 0 ? spawnFeet : null))
                    break;
            if (placed.Count != acornCount) continue;

            unusedUtilities.Clear();
            for (int i = 0; i < utilityCount; i++)
            {
                if (unusedUtilities.Count == 0) unusedUtilities.AddRange(utilities.Values);
                if (!TryPlaceRandomType(random, unusedUtilities, placed, removeOnSuccess: true)) break;
            }
            if (placed.Count != acornCount + utilityCount) continue;

            if (spawnInterior) PlaceInterior(random, interiors, placed);
            PlaceSaleLoot(random, saleLoot, placed);
            return true;
        }
        placed.Clear();
        return false;
    }

    private static bool IsInteriorLoot(ItemData item) =>
        item.category == ItemCategory.Interior && item is not RaidUtilityItemData;

    private static void PlaceInterior(System.Random random, Dictionary<string, List<LootCandidate>> interiors,
        List<LootCandidate> placed)
    {
        var bySpawnCount = new SortedDictionary<int, List<List<LootCandidate>>>();
        foreach (var entry in interiors)
        {
            InteriorSpawnCounts.TryGetValue(entry.Key, out int count);
            if (!bySpawnCount.TryGetValue(count, out var types))
            {
                types = new List<List<LootCandidate>>();
                bySpawnCount.Add(count, types);
            }
            types.Add(entry.Value);
        }
        foreach (var types in bySpawnCount.Values)
            if (TryPlaceRandomType(random, types, placed, removeOnSuccess: false)) return;
    }

    private void PlaceSaleLoot(System.Random random, Dictionary<string, List<LootCandidate>> saleLoot,
        List<LootCandidate> placed)
    {
        int remaining = maximumLootValue;
        var affordable = new List<List<LootCandidate>>(saleLoot.Values);
        while (affordable.Count > 0)
        {
            affordable.RemoveAll(options => options[0].Model.Value > remaining);
            if (!TryPlaceRandomType(random, affordable, placed, removeOnSuccess: false)) break;
            remaining -= placed[^1].Model.Value;
        }
    }

    private static bool TryPlaceRandomType(System.Random random, List<List<LootCandidate>> types,
        List<LootCandidate> placed, bool removeOnSuccess)
    {
        while (types.Count > 0)
        {
            int index = random.Next(types.Count);
            bool isHideBox = types[index][0].Model.Item is
                RaidUtilityItemData { kind: RaidUtilityItemData.UtilityKind.HideBox };
            if (TryPlaceCountedItem(random, types[index], placed, preferFurniture: !isHideBox,
                    preferFloor: isHideBox))
            {
                if (removeOnSuccess) types.RemoveAt(index);
                return true;
            }
            types.RemoveAt(index);
        }
        return false;
    }

    private static bool TryPlaceCountedItem(System.Random random, List<LootCandidate> options,
        List<LootCandidate> placed, bool preferFurniture, Vector3? spawnFeet = null, bool preferFloor = false)
    {
        int selected = -1;
        (bool preferred, bool newFloor, bool newRoom, bool newSurface, double variation) best = default;
        for (int i = 0; i < options.Count; i++)
        {
            var candidate = options[i];
            bool blocked = false;
            bool newFloor = true;
            bool newRoom = true;
            bool newSurface = true;
            var surface = SurfaceLevel(candidate);
            foreach (var existing in placed)
            {
                if (LootOverlaps(existing, candidate))
                {
                    blocked = true;
                    break;
                }
                newFloor &= existing.Room.Floor != candidate.Room.Floor;
                newRoom &= existing.Room != candidate.Room;
                newSurface &= SurfaceLevel(existing) != surface;
            }
            if (blocked) continue;

            bool preferred = candidate.OnFurniture ? preferFurniture : preferFloor;
            if (spawnFeet.HasValue)
            {
                var offset = candidate.Center - spawnFeet.Value;
                float distance = offset.sqrMagnitude;
                preferred = !candidate.RequiresPush && Mathf.Abs(offset.y) <= 0.28f &&
                    distance >= 0.20f && distance <= 36f;
            }
            var score = (preferred, newFloor, newRoom, newSurface, random.NextDouble());
            if (selected >= 0 && score.CompareTo(best) <= 0) continue;
            best = score;
            selected = i;
        }
        if (selected < 0) return false;
        placed.Add(options[selected]);
        return true;
    }

    private static bool LootOverlaps(LootCandidate a, LootCandidate b) =>
        a.Space.Intersects(b.Space) || a.Access.Intersects(b.Space) || b.Access.Intersects(a.Space);

    private void SelectStarterAcorns(List<LootCandidate> candidates, List<LootCandidate> selected)
    {
        Bounds playerBounds = playerBody.bounds;
        Vector3 feet = new Vector3(playerBounds.center.x, playerBounds.min.y, playerBounds.center.z);
        for (int i = 0; i < 2; i++)
        {
            int best = -1;
            float bestScore = float.PositiveInfinity;
            for (int j = 0; j < candidates.Count; j++)
            {
                var candidate = candidates[j];
                Vector3 offset = candidate.Center - feet;
                float distance = offset.sqrMagnitude;
                if (candidate.RequiresPush || Mathf.Abs(offset.y) > 0.28f || distance < 0.20f || distance > 36f ||
                    !RaidAcornSling.IsAcorn(candidate.Model.Item))
                    continue;
                if (selected.Count > 0 && LootOverlaps(selected[0], candidate)) continue;

                float score = distance + (candidate.Room.Contains(playerBounds.center) ? 0f : 16f);
                if (score >= bestScore) continue;
                best = j;
                bestScore = score;
            }
            if (best < 0) break;
            selected.Add(candidates[best]);
        }
    }

    private bool PlanLoot(System.Random random, List<LootCandidate> candidates, List<LootCandidate> placed,
        List<LootCandidate> starterAcorns)
    {
        placed.Clear();
        if (candidates.Count == 0) return false;
        int minimum = Mathf.Max(1, minimumLootValue);
        int maximum = Mathf.Max(minimum, maximumLootValue);
        var values = new HashSet<int>();
        var rooms = new HashSet<RoomZone>();
        var floors = new HashSet<int>();
        var pushFloors = new HashSet<int>();
        foreach (var candidate in candidates)
        {
            values.Add(candidate.Model.Value);
            rooms.Add(candidate.Room);
            floors.Add(candidate.Room.Floor);
            if (candidate.RequiresPush) pushFloors.Add(candidate.Room.Floor);
        }

        // For each exact total, record the most slots that can be bought with available item values.
        var reachableCounts = new int[maximum + 1];
        int maxSlots = 0;
        for (int value = 1; value <= maximum; value++)
        {
            reachableCounts[value] = -1;
            foreach (int itemValue in values)
                if (itemValue <= value && reachableCounts[value - itemValue] >= 0)
                    reachableCounts[value] = Mathf.Max(reachableCounts[value], reachableCounts[value - itemValue] + 1);
            if (value >= minimum) maxSlots = Mathf.Max(maxSlots, reachableCounts[value]);
        }

        var floorCounts = new Dictionary<int, int>();
        var roomCounts = new Dictionary<RoomZone, int>();
        var usedSurfaces = new HashSet<(int index, int height)>();
        var affordable = new HashSet<int>();
        var variation = new float[candidates.Count];
        int starterValue = 0;
        foreach (var acorn in starterAcorns) starterValue += acorn.Model.Value;
        // Prioritize covering floors, then try the highest room coverage that the budget supports.
        // Different seeded choices are retried before giving up coverage in a constrained layout.
        for (int floorGoal = Mathf.Min(maxSlots, floors.Count); floorGoal > 0; floorGoal--)
        for (int roomGoal = Mathf.Min(maxSlots, rooms.Count); roomGoal >= floorGoal; roomGoal--)
        for (int attempt = 0; attempt < PlacementRetries; attempt++)
        {
            placed.Clear();
            placed.AddRange(starterAcorns);
            floorCounts.Clear();
            roomCounts.Clear();
            usedSurfaces.Clear();
            for (int i = 0; i < variation.Length; i++)
                variation[i] = (float)random.NextDouble() * 0.45f;

            int total = starterValue;
            while (total < minimum || roomCounts.Count < roomGoal || floorCounts.Count < floorGoal)
            {
                int futureSlots = Mathf.Max(0, Mathf.Max(roomGoal - roomCounts.Count, floorGoal - floorCounts.Count) - 1);
                affordable.Clear();
                foreach (int value in values)
                    if (CanFinishLootValue(total + value, futureSlots, minimum, maximum, reachableCounts))
                        affordable.Add(value);

                int selected = PickLootCandidate(candidates, placed, floorCounts, roomCounts, usedSurfaces,
                    affordable, pushFloors, variation, floorCounts.Count < floorGoal,
                    roomCounts.Count < roomGoal);
                if (selected < 0) break;

                var next = candidates[selected];
                placed.Add(next);
                total += next.Model.Value;
                floorCounts.TryGetValue(next.Room.Floor, out int floorUses);
                floorCounts[next.Room.Floor] = floorUses + 1;
                roomCounts.TryGetValue(next.Room, out int roomUses);
                roomCounts[next.Room] = roomUses + 1;
                usedSurfaces.Add(SurfaceLevel(next));
            }
            if (total >= minimum && total <= maximum &&
                roomCounts.Count >= roomGoal && floorCounts.Count >= floorGoal)
                return true;
        }
        placed.Clear();
        return false;
    }

    private static int PickLootCandidate(List<LootCandidate> candidates, List<LootCandidate> placed,
        Dictionary<int, int> floorCounts, Dictionary<RoomZone, int> roomCounts,
        HashSet<(int index, int height)> usedSurfaces, HashSet<int> affordable, HashSet<int> pushFloors,
        float[] variation, bool needFloor, bool needRoom)
    {
        int selected = -1;
        (int rooms, int floors, int surfaces, float spread) best = default;
        for (int i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            if (!affordable.Contains(candidate.Model.Value)) continue;
            floorCounts.TryGetValue(candidate.Room.Floor, out int floorUses);
            roomCounts.TryGetValue(candidate.Room, out int roomUses);
            if ((needFloor && floorUses > 0) || (needRoom && roomUses > 0)) continue;
            if (floorUses == 0 && pushFloors.Contains(candidate.Room.Floor) && !candidate.RequiresPush) continue;

            float nearest = 4f;
            bool blocked = false;
            foreach (var existing in placed)
            {
                if (LootOverlaps(existing, candidate))
                {
                    blocked = true;
                    break;
                }
                if (existing.Room.Floor != candidate.Room.Floor) continue;
                var between = candidate.Center - existing.Center;
                nearest = Mathf.Min(nearest, between.x * between.x + between.z * between.z);
            }
            if (blocked) continue;

            // Negative counters favor unvisited rooms and surfaces. Within an equal group,
            // select the point farthest from its nearest neighbor, with a seeded variation.
            var score = (-roomUses, -floorUses, usedSurfaces.Contains(SurfaceLevel(candidate)) ? -1 : 0,
                nearest + variation[i]);
            if (selected >= 0 && score.CompareTo(best) <= 0) continue;
            selected = i;
            best = score;
        }
        return selected;
    }

    private static (int index, int height) SurfaceLevel(LootCandidate item) =>
        (item.Surface, Mathf.RoundToInt((item.Space.min.y - GroundClearance) / ShelfSampling));

    private static bool CanFinishLootValue(int total, int remainingItems, int minimum, int maximum,
        int[] reachableCounts)
    {
        for (int value = Mathf.Max(0, minimum - total); value <= maximum - total; value++)
            if (reachableCounts[value] >= remainingItems) return true;
        return false;
    }
}
