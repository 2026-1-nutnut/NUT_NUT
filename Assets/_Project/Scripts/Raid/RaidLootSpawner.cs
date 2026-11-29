using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-10), DisallowMultipleComponent]
public sealed class RaidLootSpawner : MonoBehaviour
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
        public readonly int Value;

        public Model(GameObject source, Vector3 scale, Bounds bounds, int value = 0)
        {
            Source = source;
            Scale = scale;
            Bounds = bounds;
            Value = value;
        }
    }

    [SerializeField] private Surface[] surfaces = Array.Empty<Surface>();
    [SerializeField] private Loot[] items = Array.Empty<Loot>();
    [SerializeField] private RoomDecor[] roomDecor = Array.Empty<RoomDecor>();
    [SerializeField] private CharacterController playerBody;
    [SerializeField] private RaidLootStepRoute[] stepRoutes = Array.Empty<RaidLootStepRoute>();
    private readonly Dictionary<RaidLootStepRoute, bool> validRoutes = new Dictionary<RaidLootStepRoute, bool>();
    [SerializeField, Min(1), Tooltip("Minimum total ItemData.baseValue spawned per raid, before shop price changes.")]
    private int minimumLootValue = 500;
    [SerializeField, Min(1), Tooltip("Maximum total ItemData.baseValue spawned per raid. Item count is variable.")]
    private int maximumLootValue = 600;
    [SerializeField, Tooltip("Use 0 for a different seed each raid.")]
    private int fixedSeed;

    private const float EdgeClearance = 0.018f;
    private const float SurfaceTolerance = 0.025f;
    private const float GroundClearance = 0.012f;
    private const int PreferredTypeAttempts = 48;
    private const int AttemptsPerLoot = 320;
    private const int AttemptsPerProp = 96;
    private const int LootLayoutAttempts = 32;
    private const int SolidLayers = Physics.DefaultRaycastLayers;

    private static readonly float[] StandReachFractions = { 0.38f, 0.64f, 0.9f };

    private void Start()
    {
        surfaces = GetSpawnSurfaces();
        Spawn(fixedSeed != 0 ? fixedSeed : Guid.NewGuid().GetHashCode());
    }

    private Surface[] GetSpawnSurfaces()
    {
        if (playerBody == null || !playerBody.TryGetComponent(out PlayerController player)) return surfaces;
        Physics.SyncTransforms();
        var all = new List<Surface>(surfaces);
        foreach (var route in stepRoutes)
        {
            if (route == null || route.Surface == null) continue;
            int index = all.FindIndex(s => s.collider == route.Surface && s.room == route.Room);
            if (index < 0) continue;
            var destination = all[index];
            destination.decorOnly = false;
            // A raised rim can be above the usable tabletop (hall console).
            // Sample the checked landing level instead of only the rim top.
            if (route.LandingFeet.y + 0.025f < route.Surface.bounds.max.y)
                destination.includeLowerShelves = true;
            all[index] = destination;
        }
        foreach (var room in FindObjectsByType<RoomZone>(FindObjectsSortMode.None))
        {
            if (room.gameObject.scene != gameObject.scene) continue;
            var bounds = room.GetComponent<Collider>().bounds;
            float expectedFloor = bounds.min.y + 0.16f;
            bool hasSurface = all.Exists(s => s.room == room && !s.decorOnly && s.collider != null &&
                s.collider.bounds.max.y - expectedFloor <= player.JumpHeight - 0.035f && HasGroundPlacement(s));
            foreach (var route in stepRoutes)
                if (route != null && route.Room == room && route.Validate(playerBody, out _))
                    hasSurface = true;
            if (hasSurface) continue;
            Collider floor = null;
            foreach (float x in new[] { 0f, -0.35f, 0.35f })
            foreach (float z in new[] { 0f, -0.35f, 0.35f })
            {
                var above = new Vector3(bounds.center.x + bounds.extents.x * x,
                    expectedFloor + 0.4f, bounds.center.z + bounds.extents.z * z);
                foreach (var hit in Physics.RaycastAll(above, Vector3.down, 0.7f, SolidLayers,
                             QueryTriggerInteraction.Ignore))
                    if (hit.normal.y > 0.95f && RaidLootStepRoute.IsFloor(hit.collider) &&
                        hit.collider.bounds.size.y < 0.15f &&
                        RaidLootStepRoute.StandingSpace(hit.point + Vector3.up * 0.03f, playerBody, null) &&
                        HasGroundPlacement(new Surface { collider = hit.collider, room = room, lootOnly = true }))
                    { floor = hit.collider; break; }
                if (floor != null) break;
            }
            if (floor != null) all.Add(new Surface { collider = floor, room = room, lootOnly = true });
        }
        return all.ToArray();
    }

    private bool HasGroundPlacement(Surface candidate)
    {
        var random = new System.Random(511);
        foreach (var item in items)
        {
            if (item.prefab == null || item.scale <= 0f || !WorldItem.TryGetModelBounds(
                    item.prefab.gameObject, item.prefab.transform.localScale * item.scale, out var bounds)) continue;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                var rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                var world = RotatedExtents(rotation, bounds.extents);
                if (!TrySampleCenter(random, candidate.collider, candidate.collider.bounds, false,
                        rotation, bounds.extents, world, out var center) ||
                    Physics.CheckBox(center, bounds.extents, rotation, SolidLayers, QueryTriggerInteraction.Ignore))
                    continue;
                if (TryGetAccess(candidate, center.y - world.y - GroundClearance, center, out _, out _))
                    return true;
            }
        }
        return false;
    }

    private void Spawn(int seed)
    {
        if (surfaces.Length == 0) return;

        Physics.SyncTransforms();
        RefreshValidRoutes();
        var available = GetAvailableSurfaces(surfaces);
        if (available.Count == 0) return;

        var options = GetLootOptions();
        var random = new System.Random(seed);
        var occupied = new List<Bounds>();
        var lootAccess = new List<Bounds>();
        var planned = new List<(Model model, Vector3 position, Quaternion rotation, float minimumFeetY)>();
        if (playerBody == null || !PlanLoot(random, options, available, occupied, planned, lootAccess))
        {
            Debug.LogError($"Could not place raid loot worth {minimumLootValue}–{maximumLootValue} " +
                $"with the configured items and reachable space (seed {seed}).", this);
            return;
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
            PlanPlacements(random, decor.count, roomOptions, roomSurfaces, occupied, planned);
        }

        // Instantiate after planning so newly created colliders cannot affect the seeded queries.
        foreach (var placement in planned)
        {
            var instance = Instantiate(placement.model.Source, placement.position, placement.rotation, transform);
            instance.transform.localScale = placement.model.Scale;
            if (instance.TryGetComponent(out WorldItem worldItem))
                worldItem.RequireStandingHeight(placement.minimumFeetY);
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
            if (item.prefab == null || item.prefab.Item == null || item.scale <= 0f) continue;
            Vector3 scale = item.prefab.transform.localScale * item.scale;
            int value = item.prefab.Item.baseValue;
            if (value > 0 && WorldItem.TryGetModelBounds(item.prefab.gameObject, scale, out var bounds))
                options.Add(new Model(item.prefab.gameObject, scale, bounds, value));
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

        public SpawnPreviewPatch(Vector3 center, Vector2 size, Quaternion rotation, bool requiresPush)
        {
            Center = center;
            Size = size;
            Rotation = rotation;
            RequiresPush = requiresPush;
        }
    }

    public int CollectSpawnPreview(int sampleCount, List<SpawnPreviewPatch> output)
    {
        output.Clear();
        if (!isActiveAndEnabled || playerBody == null || sampleCount <= 0) return 0;

        validRoutes.Clear();
        var available = GetAvailableSurfaces(GetSpawnSurfaces());
        RefreshValidRoutes();
        var options = GetLootOptions();
        if (available.Count == 0 || options.Count == 0) return 0;

        var occupied = new List<Bounds>();
        var planned = new List<(Model model, Vector3 position, Quaternion rotation, float minimumFeetY)>();
        var access = new List<Bounds>();
        int layouts = 0;
        // A fixed gameplay seed has exactly one layout; otherwise preview a repeatable sample.
        int seeds = fixedSeed != 0 ? 1 : sampleCount;
        for (int seed = 0; seed < seeds; seed++)
        {
            if (!PlanLoot(new System.Random(fixedSeed != 0 ? fixedSeed : seed),
                    options, available, occupied, planned, access)) continue;

            layouts++;
            foreach (var placement in planned)
            {
                var bounds = placement.model.Bounds;
                var center = placement.position + placement.rotation * bounds.center;
                center.y -= bounds.extents.y + GroundClearance;
                output.Add(new SpawnPreviewPatch(center, new Vector2(bounds.size.x, bounds.size.z),
                    placement.rotation, !float.IsNegativeInfinity(placement.minimumFeetY)));
            }
        }
        return layouts;
    }
#endif

    private bool PlanLoot(System.Random random, List<Model> options, List<Surface> available,
        List<Bounds> occupied, List<(Model model, Vector3 position, Quaternion rotation, float minimumFeetY)> planned,
        List<Bounds> lootAccess)
    {
        int minimum = Mathf.Max(1, minimumLootValue);
        int maximum = Mathf.Max(minimum, maximumLootValue);
        var lootSurfaces = available.FindAll(s => !s.decorOnly && s.room != null);
        var elevatedFloors = new SortedSet<int>();
        foreach (var surface in lootSurfaces)
            if (HasStepRoute(surface)) elevatedFloors.Add(surface.room.Floor);

        // Unbounded value reachability also tracks whether enough items can
        // remain to reserve one reachable elevated pickup on each floor.
        var reachableCounts = new int[maximum + 1];
        for (int value = 1; value <= maximum; value++)
        {
            reachableCounts[value] = -1;
            foreach (var model in options)
                if (model.Value <= value && reachableCounts[value - model.Value] >= 0)
                    reachableCounts[value] = Mathf.Max(reachableCounts[value],
                        reachableCounts[value - model.Value] + 1);
        }
        if (!CanFinishLootValue(0, elevatedFloors.Count, minimum, maximum, reachableCounts)) return false;

        for (int attempt = 0; attempt < LootLayoutAttempts; attempt++)
        {
            occupied.Clear();
            planned.Clear();
            lootAccess.Clear();
            int total = 0;
            int remainingFloors = elevatedFloors.Count;
            bool complete = true;
            foreach (int floor in elevatedFloors)
            {
                remainingFloors--;
                var floorSurfaces = lootSurfaces.FindAll(s => s.room.Floor == floor && HasStepRoute(s));
                if (!PlanLootItem(random, options, floorSurfaces, occupied, planned, lootAccess,
                        ref total, remainingFloors, minimum, maximum, reachableCounts))
                { complete = false; break; }
            }
            while (complete && total < minimum)
                complete = PlanLootItem(random, options, lootSurfaces, occupied, planned, lootAccess,
                    ref total, 0, minimum, maximum, reachableCounts);
            if (complete && total >= minimum && total <= maximum) return true;
        }
        return false;
    }

    private bool PlanLootItem(System.Random random, List<Model> options, List<Surface> available,
        List<Bounds> occupied, List<(Model model, Vector3 position, Quaternion rotation, float minimumFeetY)> planned,
        List<Bounds> lootAccess, ref int total, int remainingFloors, int minimum, int maximum, int[] reachableCounts)
    {
        int currentTotal = total;
        var eligible = options.FindAll(model => model.Value <= maximum - currentTotal &&
            CanFinishLootValue(currentTotal + model.Value, remainingFloors, minimum, maximum, reachableCounts));
        int previousCount = planned.Count;
        PlanPlacements(random, 1, eligible, available, occupied, planned, lootAccess);
        if (planned.Count == previousCount) return false;
        total += planned[planned.Count - 1].model.Value;
        return true;
    }

    private static bool CanFinishLootValue(int total, int remainingItems, int minimum, int maximum,
        int[] reachableCounts)
    {
        for (int value = Mathf.Max(0, minimum - total); value <= maximum - total; value++)
            if (reachableCounts[value] >= remainingItems) return true;
        return false;
    }

    private bool HasStepRoute(Surface surface)
    {
        foreach (var route in stepRoutes)
            if (route != null && route.Surface == surface.collider && route.Room == surface.room &&
                validRoutes.TryGetValue(route, out bool valid) && valid) return true;
        return false;
    }

    private void PlanPlacements(System.Random random, int count, List<Model> options, List<Surface> available,
        List<Bounds> occupied, List<(Model model, Vector3 position, Quaternion rotation, float minimumFeetY)> planned,
        List<Bounds> lootAccess = null)
    {
        if (options.Count == 0 || available.Count == 0) return;
        bool decorative = lootAccess == null;
        int attempts = decorative ? AttemptsPerProp : AttemptsPerLoot;
        for (int i = 0; i < count && options.Count > 0; i++)
        {
            int preferred = random.Next(options.Count);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                // Give the type drawn for this slot time to find room before trying other types.
                int optionIndex = attempt < PreferredTypeAttempts ? preferred : random.Next(options.Count);
                var item = options[optionIndex];
                var surface = available[random.Next(available.Count)];
                if (!decorative && surface.room == null) continue;
                var rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                var worldExtents = RotatedExtents(rotation, item.Bounds.extents);
                if (!TrySampleCenter(random, surface.collider, surface.collider.bounds, surface.includeLowerShelves,
                        rotation, item.Bounds.extents, worldExtents, out var center)) continue;

                var space = new Bounds(center, 2f * worldExtents + Vector3.one * EdgeClearance);
                if (occupied.Exists(existing => existing.Intersects(space)) ||
                    Physics.CheckBox(center, item.Bounds.extents, rotation, SolidLayers, QueryTriggerInteraction.Ignore))
                    continue;

                float minimumFeetY = float.NegativeInfinity;
                if (!decorative)
                {
                    float surfaceY = center.y - worldExtents.y - GroundClearance;
                    if (!TryGetAccess(surface, surfaceY, center, out var access, out minimumFeetY)) continue;
                    lootAccess.Add(access);
                }
                planned.Add((item, center - rotation * item.Bounds.center, rotation, minimumFeetY));
                occupied.Add(space);
                if (decorative) options.RemoveAt(optionIndex);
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

        var right = rotation * Vector3.right * (extents.x + EdgeClearance);
        var forward = rotation * Vector3.forward * (extents.z + EdgeClearance);
        for (int x = -1; x <= 1; x += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            var corner = support.point + right * x + forward * z + Vector3.up * SurfaceTolerance;
            if (!surface.Raycast(new Ray(corner, Vector3.down), out var edge, 2f * SurfaceTolerance) ||
                edge.normal.y < 0.95f) return false;
        }

        center = support.point + Vector3.up * (extents.y + GroundClearance);
        return true;
    }

    private bool TryGetAccess(Surface surface, float surfaceY, Vector3 target,
        out Bounds access, out float minimumFeetY)
    {
        access = default;
        minimumFeetY = float.NegativeInfinity;
        if (!playerBody.TryGetComponent(out PlayerInteractor pickup)) return false;
        foreach (var route in stepRoutes)
            if (route != null && route.Surface == surface.collider && route.Room == surface.room &&
                validRoutes.TryGetValue(route, out bool valid) && valid &&
                route.TryAccess(target, playerBody, pickup, out access, out minimumFeetY, validated: true))
                return true;
        var scale = playerBody.transform.lossyScale;
        float radius = playerBody.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float height = Mathf.Max(playerBody.height * Mathf.Abs(scale.y), 2f * radius);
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
                if (!pickup.CanReachPickup(origin, target)) continue;

                access = new Bounds((origin + target) * 0.5f, Abs(origin - target) + Vector3.one * 0.05f);
                return true;
            }
        }
        return false;
    }

    private static Vector3 RotatedExtents(Quaternion rotation, Vector3 extents) =>
        Abs(rotation * Vector3.right * extents.x) + Abs(rotation * Vector3.up * extents.y) +
        Abs(rotation * Vector3.forward * extents.z);

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
