using System.Collections.Generic;
using UnityEngine;

public sealed partial class RaidLootSpawner
{
    private const float SampleSpacing = 0.50f;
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

        public LootCandidate(Model model, RoomZone room, int surface, Vector3 center,
            Quaternion rotation, Bounds space, Bounds access, float minimumFeetY)
        {
            Model = model;
            Room = room;
            Surface = surface;
            Center = center;
            Rotation = rotation;
            Space = space;
            Access = access;
            MinimumFeetY = minimumFeetY;
        }

        public bool RequiresPush => !float.IsNegativeInfinity(MinimumFeetY);
    }

    private List<LootCandidate> GetLootCandidates(List<Surface> surfaces, List<Model> options)
    {
        var candidates = new List<LootCandidate>();
        if (playerBody == null) return candidates;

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

            int columns = Mathf.Clamp(Mathf.CeilToInt((max.x - min.x) / SampleSpacing), 2, 15);
            int rows = Mathf.Clamp(Mathf.CeilToInt((max.z - min.z) / SampleSpacing), 2, 15);
            int layers = surface.includeLowerShelves
                ? Mathf.Clamp(Mathf.CeilToInt(bounds.size.y / ShelfSampling), 1, 30) : 1;

            foreach (var model in options)
            {
                if (model.Value > Mathf.Max(1, Mathf.Max(minimumLootValue, maximumLootValue))) continue;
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
                        AddLootCandidate(candidates, surface, surfaceIndex, model, rotation, support.point);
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
                        AddLootCandidate(candidates, surface, surfaceIndex, model, rotation, support.point);
                    }
                }
            }
        }
        return candidates;
    }

    private void AddLootCandidate(List<LootCandidate> candidates, Surface surface, int surfaceIndex,
        Model model, Quaternion rotation, Vector3 support)
    {
        if (!surface.room.Contains(support + Vector3.up * 0.04f) ||
            !TryGetSupportedCenter(surface.collider, support, rotation, model.Bounds.extents, out var center) ||
            Physics.CheckBox(center, model.Bounds.extents, rotation, SolidLayers, QueryTriggerInteraction.Ignore))
            return;

        var visiblePoint = center + Vector3.up * (model.Bounds.extents.y * 0.55f);
        if (!TryGetAccess(surface, support.y, center, visiblePoint, out var access, out float minimumFeetY)) return;
        var space = new Bounds(center, 2f * RotatedExtents(rotation, model.Bounds.extents) +
            Vector3.one * EdgeClearance);
        candidates.Add(new LootCandidate(model, surface.room, surfaceIndex, center, rotation, space, access,
            minimumFeetY));
    }

    private bool PlanLoot(System.Random random, List<LootCandidate> candidates, List<LootCandidate> placed)
    {
        var starterAcorns = new List<LootCandidate>(2);
        if (gameObject.scene.name == GameManager.DefaultRaidSceneName && playerBody != null)
            SelectStarterAcorns(candidates, starterAcorns);

        if (PlanLoot(random, candidates, placed, starterAcorns)) return true;
        if (starterAcorns.Count == 0) return false;
        starterAcorns.Clear();
        return PlanLoot(random, candidates, placed, starterAcorns);
    }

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
                    !candidate.Model.Source.TryGetComponent<WorldItem>(out var item) || !RaidAcornSling.IsAcorn(item.Item))
                    continue;
                if (selected.Count > 0 && (selected[0].Space.Intersects(candidate.Space) ||
                    selected[0].Access.Intersects(candidate.Space) || candidate.Access.Intersects(selected[0].Space)))
                    continue;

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
                if (existing.Space.Intersects(candidate.Space) || existing.Access.Intersects(candidate.Space) ||
                    candidate.Access.Intersects(existing.Space))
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
