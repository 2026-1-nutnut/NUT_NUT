using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-10), DisallowMultipleComponent]
public sealed partial class RaidLootSpawner : MonoBehaviour
{
    [Serializable]
    private struct Surface
    {
        public Collider collider;
        public RoomZone room;
        [Tooltip("Also sample levels below the top of open shelving.")]
        public bool includeLowerShelves;
        [Tooltip("Use this surface for room decor only.")]
        public bool decorOnly;
        [Tooltip("Reserved for loot, not random room decorations.")]
        public bool lootOnly;
        [NonSerialized] public float? floorSampleY;
    }

    [Serializable]
    private struct Loot
    {
        public WorldItem prefab;
        [Min(0.01f)] public float scale;
    }

    [Serializable]
    private struct RoomDecor
    {
        public RoomZone room;
        [Min(0)] public int count;
        public GameObject[] props;
    }

    private readonly struct Model
    {
        public readonly GameObject Source;
        public readonly Vector3 Scale;
        public readonly Bounds Bounds;
        public readonly ItemData Item;
        public int Value => Item != null ? Item.baseValue : 0;

        public Model(GameObject source, Vector3 scale, Bounds bounds, ItemData item = null)
        {
            Source = source;
            Scale = scale;
            Bounds = bounds;
            Item = item;
        }
    }

    [SerializeField] private Surface[] surfaces = Array.Empty<Surface>();
    [SerializeField] private Loot[] items = Array.Empty<Loot>();
    [SerializeField] private RoomDecor[] roomDecor = Array.Empty<RoomDecor>();
    [SerializeField] private CharacterController playerBody;
    [SerializeField] private RaidLootStepRoute[] stepRoutes = Array.Empty<RaidLootStepRoute>();
    private readonly Dictionary<RaidLootStepRoute, bool> validRoutes = new Dictionary<RaidLootStepRoute, bool>();
    [SerializeField, Tooltip("Use separate HouseRaid rules for acorns, raid utilities, furnishings and sale loot.")]
    private bool useFixedItemCounts;
    [SerializeField, Min(1), Tooltip("Minimum total ItemData.baseValue spawned per raid, before shop price changes.")]
    private int minimumLootValue = 500;
    [SerializeField, Min(1), Tooltip("Maximum total ItemData.baseValue for sale loot in HouseRaid, or all loot in legacy mode.")]
    private int maximumLootValue = 600;
    [SerializeField, Tooltip("Use 0 for a different seed each raid.")]
    private int fixedSeed;

    private const float EdgeClearance = 0.018f;
    private const float SurfaceTolerance = 0.025f;
    private const float GroundClearance = 0.012f;
    private const int PreferredTypeAttempts = 48;
    private const int AttemptsPerProp = 96;
    private const int SolidLayers = Physics.DefaultRaycastLayers;

    private static readonly float[] StandReachFractions = { 0.38f, 0.64f, 0.9f };
    private readonly RaycastHit[] visibilityHits = new RaycastHit[24];
    private static readonly Dictionary<string, int> InteriorSpawnCounts = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInteriorSpawnHistory() => InteriorSpawnCounts.Clear();

    private void Start()
    {
        Spawn(fixedSeed != 0 ? fixedSeed : Guid.NewGuid().GetHashCode());
    }

    private Surface[] GetSpawnSurfaces()
    {
        var all = new List<Surface>(surfaces);
        foreach (var route in stepRoutes)
        {
            if (route == null || !validRoutes.TryGetValue(route, out bool valid) || !valid) continue;
            int index = all.FindIndex(s => s.collider == route.Surface && s.room == route.Room && !s.decorOnly);
            if (index < 0)
                index = all.FindIndex(s => s.collider == route.Surface && s.room == route.Room);
            var destination = index >= 0 ? all[index] : new Surface
                { collider = route.Surface, room = route.Room, lootOnly = true };
            destination.decorOnly = false;
            if (route.LandingFeet.y + SurfaceTolerance < route.Surface.bounds.max.y)
                destination.includeLowerShelves = true;
            if (index >= 0) all[index] = destination;
            else all.Add(destination);
        }

        // Include the floor of each room even when that room already has a tabletop or shelf.
        var rooms = FindObjectsByType<RoomZone>(FindObjectsSortMode.None);
        Array.Sort(rooms, (a, b) => string.CompareOrdinal(a.RoomId, b.RoomId));
        foreach (var room in rooms)
        {
            if (room.gameObject.scene != gameObject.scene) continue;
            var bounds = room.GetComponent<Collider>().bounds;
            float expectedFloor = bounds.min.y + 0.16f;
            var known = new HashSet<Collider>();
            foreach (var surface in all)
                if (surface.room == room && surface.collider != null) known.Add(surface.collider);
            for (int x = -2; x <= 2; x++)
            for (int z = -2; z <= 2; z++)
            {
                var above = new Vector3(bounds.center.x + bounds.extents.x * x * 0.36f,
                    expectedFloor + 0.25f, bounds.center.z + bounds.extents.z * z * 0.36f);
                var hits = Physics.RaycastAll(above, Vector3.down, 0.50f, SolidLayers,
                    QueryTriggerInteraction.Ignore);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var hit in hits)
                {
                    if (hit.normal.y < 0.95f || !RaidLootStepRoute.IsFloor(hit.collider) ||
                        !room.Contains(hit.point + Vector3.up * 0.04f)) continue;
                    if (known.Add(hit.collider)) all.Add(new Surface
                        { collider = hit.collider, room = room, lootOnly = true, floorSampleY = hit.point.y });
                    break;
                }
            }
        }
        return all.ToArray();
    }

    private void Spawn(int seed)
    {
        Physics.SyncTransforms();
        RefreshValidRoutes();
        var available = GetAvailableSurfaces(GetSpawnSurfaces());
        var candidates = GetLootCandidates(available, GetLootOptions());
        var random = new System.Random(seed);
        var loot = new List<LootCandidate>();
        bool needsQuestLoot = RaidQuest_TEMP.HasPending && RaidQuest_TEMP.InRaid;
        bool budgetedMansion = UsesMansionLootBudget;
        bool plannedLoot = budgetedMansion
            ? PlanBudgetedMansionLoot(random, candidates, loot, needsQuestLoot)
            : PlanLoot(random, candidates, loot);
        if (needsQuestLoot && (budgetedMansion
                ? !plannedLoot
                : !plannedLoot || !ReserveQuestLoot(random, candidates, loot)))
        {
            RaidQuest_TEMP.SpawnFailed = true;
            Debug.LogError("[RaidQuest] 퀘스트 필수 전리품을 배치하지 못했습니다. 퀘스트 진행이 보장되지 않습니다.", this);
            if (budgetedMansion) plannedLoot = PlanBudgetedMansionLoot(random, candidates, loot, false);
        }
        if (!plannedLoot)
        {
            string goal = budgetedMansion ? $"mansion loot worth {mansionLootBudget}"
                : useFixedItemCounts ? "HouseRaid ammo and utility pickups"
                : $"loot worth {minimumLootValue}–{maximumLootValue}";
            Debug.LogError($"Could not place {goal} with the configured items and reachable space (seed {seed}).", this);
            return;
        }

        var occupied = new List<Bounds>();
        var lootAccess = new List<Bounds>();
        var planned = new List<(Model model, Vector3 position, Quaternion rotation, float minimumFeetY)>();
        foreach (var item in loot)
        {
            planned.Add((item.Model, item.Center - item.Rotation * item.Model.Bounds.center,
                item.Rotation, item.MinimumFeetY));
            occupied.Add(item.Space);
            lootAccess.Add(item.Access);
        }

        // Keep the space needed to reach a pickup clear when adding decorative objects.
        occupied.AddRange(lootAccess);
        foreach (var decor in roomDecor)
        {
            if (decor.room == null || decor.count == 0 || decor.props == null) continue;
            var roomSurfaces = available.FindAll(surface => surface.room == decor.room && !surface.lootOnly);
            var roomOptions = new List<Model>(decor.props.Length);
            foreach (var prop in decor.props)
            {
                if (prop == null || prop.GetComponent<WorldItem>() != null) continue;
                Vector3 scale = prop.transform.lossyScale;
                if (WorldItem.TryGetModelBounds(prop, scale, out var bounds))
                    roomOptions.Add(new Model(prop, scale, bounds));
            }
            PlanDecorations(random, decor.count, roomOptions, roomSurfaces, occupied, planned);
        }

        // Instantiate after planning so newly created colliders cannot affect the seeded queries.
        foreach (var placement in planned)
        {
            var instance = Instantiate(placement.model.Source, placement.position, placement.rotation, transform);
            instance.transform.localScale = placement.model.Scale;
            if (instance.TryGetComponent(out WorldItem worldItem))
            {
                worldItem.RequireStandingHeight(placement.minimumFeetY);
                if (useFixedItemCounts && IsInteriorLoot(worldItem.Item))
                {
                    string id = worldItem.Item.id;
                    InteriorSpawnCounts.TryGetValue(id, out int count);
                    InteriorSpawnCounts[id] = count + 1;
                }
            }
            if (instance.TryGetComponent(out ItemWorldLabel_TEMP debugLabel))
                debugLabel.enabled = false;
            instance.SetActive(true);
        }
    }

    private void RefreshValidRoutes()
    {
        validRoutes.Clear();
        foreach (var route in stepRoutes)
            if (route != null) validRoutes[route] = route.Validate(playerBody, out _);
    }

    private static List<Surface> GetAvailableSurfaces(Surface[] candidates)
    {
        var available = new List<Surface>();
        foreach (var surface in candidates)
        {
            var collider = surface.collider;
            if (collider != null && collider.enabled && collider.gameObject.activeInHierarchy)
                available.Add(surface);
        }
        return available;
    }

    private List<Model> GetLootOptions()
    {
        var options = new List<Model>();
        foreach (var item in items)
        {
            if (item.prefab == null || item.prefab.Item == null || item.scale <= 0f ||
                (useFixedItemCounts && string.IsNullOrEmpty(item.prefab.Item.id))) continue;
            Vector3 scale = item.prefab.transform.localScale * item.scale;
            if ((useFixedItemCounts || item.prefab.Item.baseValue > 0) &&
                WorldItem.TryGetModelBounds(item.prefab.gameObject, scale, out var bounds))
                options.Add(new Model(item.prefab.gameObject, scale, bounds, item.prefab.Item));
        }
        return options;
    }

#if UNITY_EDITOR
    public readonly struct SpawnPreviewPatch
    {
        public readonly Vector3 Center;
        public readonly Vector2 Size;
        public readonly Quaternion Rotation;
        public readonly bool RequiresPush;
        public readonly int Seed;
        public readonly int Value;
        public readonly string RoomId;
        public readonly int Floor;
        public readonly string ItemId;

        public SpawnPreviewPatch(Vector3 center, Vector2 size, Quaternion rotation, bool requiresPush,
            int seed, int value, string roomId, int floor, string itemId = null)
        {
            Center = center;
            Size = size;
            Rotation = rotation;
            RequiresPush = requiresPush;
            Seed = seed;
            Value = value;
            RoomId = roomId;
            Floor = floor;
            ItemId = itemId;
        }
    }

    public int CollectSpawnPreview(int sampleCount, List<SpawnPreviewPatch> output)
    {
        output.Clear();
        if (!isActiveAndEnabled || playerBody == null || sampleCount <= 0) return 0;

        Physics.SyncTransforms();
        RefreshValidRoutes();
        var candidates = GetLootCandidates(GetAvailableSurfaces(GetSpawnSurfaces()), GetLootOptions());
        var placed = new List<LootCandidate>();
        int layouts = 0;
        int seeds = fixedSeed != 0 ? 1 : sampleCount;
        for (int index = 0; index < seeds; index++)
        {
            int seed = fixedSeed != 0 ? fixedSeed : index;
            var random = new System.Random(seed);
            bool success = UsesMansionLootBudget
                ? PlanBudgetedMansionLoot(random, candidates, placed, false)
                : PlanLoot(random, candidates, placed);
            if (!success) continue;
            layouts++;
            foreach (var item in placed)
            {
                var bounds = item.Model.Bounds;
                var center = item.Center - Vector3.up * (bounds.extents.y + GroundClearance);
                output.Add(new SpawnPreviewPatch(center, new Vector2(bounds.size.x, bounds.size.z),
                      item.Rotation, item.RequiresPush, seed, item.Model.Value, item.Room.RoomId, item.Room.Floor,
                      item.Model.Item.id));
            }
        }
        return layouts;
    }
#endif

    private void PlanDecorations(System.Random random, int count, List<Model> options, List<Surface> available,
        List<Bounds> occupied, List<(Model model, Vector3 position, Quaternion rotation, float minimumFeetY)> planned)
    {
        if (options.Count == 0 || available.Count == 0) return;
        for (int i = 0; i < count && options.Count > 0; i++)
        {
            int preferred = random.Next(options.Count);
            for (int attempt = 0; attempt < AttemptsPerProp; attempt++)
            {
                int optionIndex = attempt < PreferredTypeAttempts ? preferred : random.Next(options.Count);
                var item = options[optionIndex];
                var surface = available[random.Next(available.Count)];
                var rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                var worldExtents = RotatedExtents(rotation, item.Bounds.extents);
                if (!TrySampleCenter(random, surface.collider, surface.collider.bounds, surface.includeLowerShelves,
                        rotation, item.Bounds.extents, worldExtents, out var center)) continue;

                var space = new Bounds(center, 2f * worldExtents + Vector3.one * EdgeClearance);
                if (occupied.Exists(existing => existing.Intersects(space)) ||
                    Physics.CheckBox(center, item.Bounds.extents, rotation, SolidLayers, QueryTriggerInteraction.Ignore))
                    continue;

                planned.Add((item, center - rotation * item.Bounds.center, rotation, float.NegativeInfinity));
                occupied.Add(space);
                options.RemoveAt(optionIndex);
                break;
            }
        }
    }

    private static bool TrySampleCenter(System.Random random, Collider surface, Bounds surfaceBounds, bool lowerShelves,
        Quaternion rotation, Vector3 extents, Vector3 worldExtents, out Vector3 center)
    {
        center = default;
        float insetX = worldExtents.x + EdgeClearance;
        float insetZ = worldExtents.z + EdgeClearance;
        if (insetX >= surfaceBounds.extents.x || insetZ >= surfaceBounds.extents.z) return false;

        var above = new Vector3(
            Mathf.Lerp(surfaceBounds.min.x + insetX, surfaceBounds.max.x - insetX, (float)random.NextDouble()),
            surfaceBounds.max.y + SurfaceTolerance,
            Mathf.Lerp(surfaceBounds.min.z + insetZ, surfaceBounds.max.z - insetZ, (float)random.NextDouble()));
        if (lowerShelves)
            above.y = Mathf.Lerp(surfaceBounds.min.y + 2f * extents.y, above.y, (float)random.NextDouble());

        if (!surface.Raycast(new Ray(above, Vector3.down), out var support, SurfaceTolerance * 2f +
                (lowerShelves ? surfaceBounds.size.y : 0f)) || support.normal.y < 0.95f) return false;

        return TryGetSupportedCenter(surface, support.point, rotation, extents, out center);
    }

    private static bool TryGetSupportedCenter(Collider surface, Vector3 support, Quaternion rotation,
        Vector3 extents, out Vector3 center)
    {
        center = default;
        var right = rotation * Vector3.right * (extents.x + EdgeClearance);
        var forward = rotation * Vector3.forward * (extents.z + EdgeClearance);
        for (int x = -1; x <= 1; x += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            var corner = support + right * x + forward * z + Vector3.up * SurfaceTolerance;
            if (!surface.Raycast(new Ray(corner, Vector3.down), out var edge, 2f * SurfaceTolerance) ||
                edge.normal.y < 0.95f || Mathf.Abs(edge.point.y - support.y) > 0.012f) return false;
        }

        center = support + Vector3.up * (extents.y + GroundClearance);
        return true;
    }

    private bool TryGetAccess(Surface surface, float surfaceY, Vector3 target, Vector3 visiblePoint,
        out Bounds access, out float minimumFeetY)
    {
        access = default;
        minimumFeetY = float.NegativeInfinity;
        if (!playerBody.TryGetComponent(out PlayerInteractor pickup)) return false;
        var scale = playerBody.transform.lossyScale;
        float radius = playerBody.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float height = Mathf.Max(playerBody.height * Mathf.Abs(scale.y), 2f * radius);
        foreach (var route in stepRoutes)
        {
            if (route == null || route.Surface != surface.collider || route.Room != surface.room ||
                !validRoutes.TryGetValue(route, out bool valid) || !valid ||
                !route.TryAccess(target, playerBody, pickup, out var routeAccess, out float routeMinimum,
                    validated: true) || !CanSeeLoot(route.LandingFeet + Vector3.up * (height * 0.8f), visiblePoint))
                continue;
            access = routeAccess;
            access.Encapsulate(visiblePoint);
            minimumFeetY = routeMinimum;
            return true;
        }
        float jumpHeight = playerBody.TryGetComponent(out PlayerController player) ? player.JumpHeight : 0f;
        float groundSearchDepth = pickup.PickupReach + jumpHeight + height * 0.5f + 0.08f;
        for (int i = 0; i < 8; i++)
        {
            var direction = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            foreach (float reachFraction in StandReachFractions)
            {
                var above = target + direction * (reachFraction * pickup.PickupReach) + Vector3.up * 0.08f;
                if (!Physics.Raycast(above, Vector3.down, out var ground, groundSearchDepth, SolidLayers,
                        QueryTriggerInteraction.Ignore) || ground.normal.y < 0.75f ||
                    !RaidLootStepRoute.IsFloor(ground.collider)) continue;

                // Above a normal jump, require a validated movable-step route.
                // A long pickup radius must not bypass the climbing puzzle.
                if (surfaceY - ground.point.y > jumpHeight - 0.035f) continue;

                var feet = ground.point + Vector3.up * 0.03f;
                Vector3 capsuleBottom = feet + Vector3.up * radius;
                Vector3 capsuleTop = feet + Vector3.up * (height - radius);
                if (Physics.CheckCapsule(capsuleBottom, capsuleTop, radius, SolidLayers, QueryTriggerInteraction.Ignore))
                    continue;

                var origin = feet + Vector3.up * (height * 0.5f);
                // Pickup holds last up to five seconds: an instant at the jump
                // apex is not a usable standing/pickup position.
                var eyes = feet + Vector3.up * (height * 0.8f);
                if (!pickup.CanReachPickup(origin, target) || !CanSeeLoot(eyes, visiblePoint)) continue;

                // Leave a short clear way into the standing position, not just enough room to teleport there.
                float approach = Mathf.Max(0.16f, radius * 1.7f);
                if (Physics.CapsuleCast(capsuleBottom, capsuleTop, radius, direction, approach,
                        SolidLayers, QueryTriggerInteraction.Ignore)) continue;
                var approachFeet = feet + direction * approach;
                if (!Physics.Raycast(approachFeet + Vector3.up * 0.025f, Vector3.down, 0.12f,
                        SolidLayers, QueryTriggerInteraction.Ignore)) continue;

                access = new Bounds(origin, new Vector3(radius * 2f, height, radius * 2f));
                access.Encapsulate(origin + direction * approach + Vector3.one * radius);
                access.Encapsulate(origin + direction * approach - Vector3.one * radius);
                access.Encapsulate(visiblePoint);
                access.Expand(0.025f);
                return true;
            }
        }
        return false;
    }

    private bool TryGetJumpAccess(Surface surface, Vector3 support, Vector3 center, Quaternion rotation,
        Vector3 itemExtents, Vector3 visiblePoint, out Bounds access, out float minimumFeetY)
    {
        access = default;
        minimumFeetY = float.NegativeInfinity;
        if (!playerBody.TryGetComponent(out PlayerController player) ||
            !playerBody.TryGetComponent(out PlayerInteractor pickup) ||
            support.y - surface.room.GetComponent<Collider>().bounds.min.y > player.JumpHeight + 0.19f)
            return false;

        var scale = playerBody.transform.lossyScale;
        float radius = playerBody.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float height = Mathf.Max(playerBody.height * Mathf.Abs(scale.y), 2f * radius);
        var surfaceBounds = surface.collider.bounds;
        var inverse = Quaternion.Inverse(rotation);
        var itemBounds = new Bounds(Vector3.zero, itemExtents * 2f);
        for (int i = 0; i < 8; i++)
        {
            var direction = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            var localDirection = inverse * direction;
            float reachX = Mathf.Abs(localDirection.x) < 0.001f ? float.PositiveInfinity :
                itemExtents.x / Mathf.Abs(localDirection.x);
            float reachZ = Mathf.Abs(localDirection.z) < 0.001f ? float.PositiveInfinity :
                itemExtents.z / Mathf.Abs(localDirection.z);
            var landing = support + direction * (Mathf.Min(reachX, reachZ) + radius + 0.016f);
            if (!TryGetSupportedCenter(surface.collider, landing, Quaternion.identity,
                    new Vector3(radius * 0.8f, 0f, radius * 0.8f), out _)) continue;
            landing.y += 0.03f;
            if (!RaidLootStepRoute.StandingSpace(landing, playerBody, null)) continue;
            var origin = landing + Vector3.up * (height * 0.5f);
            var contact = center + rotation * itemBounds.ClosestPoint(inverse * (origin - center));
            if (!pickup.CanReachPickup(origin, contact) ||
                !CanSeeLoot(landing + Vector3.up * (height * 0.8f), visiblePoint)) continue;

            // Start the jump from the floor just beyond the landing side of the furniture.
            float exitX = Mathf.Abs(direction.x) < 0.001f ? float.PositiveInfinity :
                ((direction.x > 0f ? surfaceBounds.max.x : surfaceBounds.min.x) - landing.x) / direction.x;
            float exitZ = Mathf.Abs(direction.z) < 0.001f ? float.PositiveInfinity :
                ((direction.z > 0f ? surfaceBounds.max.z : surfaceBounds.min.z) - landing.z) / direction.z;
            var above = landing + direction * (Mathf.Min(exitX, exitZ) + radius + 0.14f) + Vector3.up * 0.05f;
            if (!Physics.Raycast(above, Vector3.down, out var ground, player.JumpHeight + 0.12f,
                    SolidLayers, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.95f ||
                !RaidLootStepRoute.IsFloor(ground.collider)) continue;
            var takeoff = ground.point + Vector3.up * 0.03f;
            if (!surface.room.Contains(takeoff) || landing.y - takeoff.y > player.JumpHeight - 0.035f ||
                !RaidLootStepRoute.StandingSpace(takeoff, playerBody, null) ||
                !RaidLootStepRoute.JumpClear(takeoff, landing, playerBody, player, null, surface.collider)) continue;

            access = new Bounds(landing, Vector3.zero);
            access.Encapsulate(takeoff);
            access.Encapsulate(takeoff + Vector3.up * (player.JumpHeight + height));
            access.Encapsulate(visiblePoint);
            access.Expand(new Vector3(radius * 2f, 0.025f, radius * 2f));
            minimumFeetY = landing.y - 0.05f;
            return true;
        }
        return false;
    }

    private bool CanSeeLoot(Vector3 eyes, Vector3 target)
    {
        Vector3 offset = target - eyes;
        float distance = offset.magnitude;
        if (distance < 0.001f) return true;
        int hits = Physics.RaycastNonAlloc(eyes, offset / distance, visibilityHits, distance,
            SolidLayers, QueryTriggerInteraction.Ignore);
        if (hits == visibilityHits.Length) return false;
        for (int i = 0; i < hits; i++)
            if (!visibilityHits[i].collider.transform.IsChildOf(playerBody.transform)) return false;
        return true;
    }

    private static Vector3 RotatedExtents(Quaternion rotation, Vector3 extents) =>
        Abs(rotation * Vector3.right * extents.x) + Abs(rotation * Vector3.up * extents.y) +
        Abs(rotation * Vector3.forward * extents.z);

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
