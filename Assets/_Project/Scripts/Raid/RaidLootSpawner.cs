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

        public Model(GameObject source, Vector3 scale, Bounds bounds)
        {
            Source = source;
            Scale = scale;
            Bounds = bounds;
        }
    }

    [SerializeField] private Surface[] surfaces = Array.Empty<Surface>();
    [SerializeField] private Loot[] items = Array.Empty<Loot>();
    [SerializeField] private RoomDecor[] roomDecor = Array.Empty<RoomDecor>();
    [SerializeField] private CharacterController playerBody;
    [SerializeField, Min(0)] private int itemCount = 8;
    [SerializeField, Tooltip("Use 0 for a different seed each raid.")]
    private int fixedSeed;

    private const float EdgeClearance = 0.018f;
    private const float SurfaceTolerance = 0.025f;
    private const float GroundClearance = 0.012f;
    private const int PreferredTypeAttempts = 48;
    private const int AttemptsPerLoot = 320;
    private const int AttemptsPerProp = 96;
    private const int SolidLayers = Physics.DefaultRaycastLayers;

    private static readonly float[] StandReachFractions = { 0.38f, 0.64f, 0.9f };

    private void Start() => Spawn(fixedSeed != 0 ? fixedSeed : Guid.NewGuid().GetHashCode());

    private void Spawn(int seed)
    {
        if (surfaces.Length == 0) return;

        Physics.SyncTransforms();
        var available = new List<Surface>();
        foreach (var surface in surfaces)
        {
            var collider = surface.collider;
            if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy) continue;
            available.Add(surface);
        }
        if (available.Count == 0) return;

        var options = new List<Model>();
        foreach (var item in items)
        {
            if (item.prefab == null || item.prefab.Item == null || item.scale <= 0f) continue;
            Vector3 scale = item.prefab.transform.localScale * item.scale;
            if (WorldItem.TryGetModelBounds(item.prefab.gameObject, scale, out var bounds))
                options.Add(new Model(item.prefab.gameObject, scale, bounds));
        }

        var random = new System.Random(seed);
        var occupied = new List<Bounds>();
        var lootAccess = new List<Bounds>();
        var planned = new List<(Model model, Vector3 position, Quaternion rotation)>();
        if (playerBody != null)
            PlanPlacements(random, itemCount, options, available.FindAll(surface => !surface.decorOnly),
                occupied, planned, lootAccess);
        if (planned.Count < itemCount)
            Debug.LogWarning($"Placed {planned.Count} of {itemCount} raid items (seed {seed}).", this);

        // Keep the space needed to reach a pickup clear when adding decorative objects.
        occupied.AddRange(lootAccess);
        foreach (var decor in roomDecor)
        {
            if (decor.room == null || decor.count == 0 || decor.props == null) continue;
            var roomSurfaces = available.FindAll(surface => surface.room == decor.room);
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
            instance.SetActive(true);
        }
    }

    private void PlanPlacements(System.Random random, int count, List<Model> options, List<Surface> available,
        List<Bounds> occupied, List<(Model model, Vector3 position, Quaternion rotation)> planned,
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
                var rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                var worldExtents = RotatedExtents(rotation, item.Bounds.extents);
                if (!TrySampleCenter(random, surface.collider, surface.collider.bounds, surface.includeLowerShelves,
                        rotation, item.Bounds.extents, worldExtents, out var center)) continue;

                var space = new Bounds(center, 2f * worldExtents + Vector3.one * EdgeClearance);
                if (occupied.Exists(existing => existing.Intersects(space)) ||
                    Physics.CheckBox(center, item.Bounds.extents, rotation, SolidLayers, QueryTriggerInteraction.Ignore))
                    continue;

                if (!decorative)
                {
                    if (!TryGetAccess(center, out var access)) continue;
                    lootAccess.Add(access);
                }
                planned.Add((item, center - rotation * item.Bounds.center, rotation));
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

    private bool TryGetAccess(Vector3 target, out Bounds access)
    {
        access = default;
        if (!playerBody.TryGetComponent(out PlayerInteractor pickup)) return false;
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
                    !IsStandingSurface(ground.collider)) continue;

                var feet = ground.point + Vector3.up * 0.03f;
                Vector3 capsuleBottom = feet + Vector3.up * radius;
                Vector3 capsuleTop = feet + Vector3.up * (height - radius);
                if (Physics.CheckCapsule(capsuleBottom, capsuleTop, radius, SolidLayers, QueryTriggerInteraction.Ignore))
                    continue;

                var origin = feet + Vector3.up * (height * 0.5f);
                if (!pickup.CanReachPickup(origin, target))
                {
                    float rise = target.y - origin.y + 0.06f;
                    if (rise <= 0f || rise >= jumpHeight ||
                        Physics.CapsuleCast(capsuleBottom, capsuleTop, radius, Vector3.up, rise, SolidLayers,
                            QueryTriggerInteraction.Ignore)) continue;
                    origin += Vector3.up * rise;
                    if (!pickup.CanReachPickup(origin, target)) continue;
                }

                access = new Bounds((origin + target) * 0.5f, Abs(origin - target) + Vector3.one * 0.05f);
                return true;
            }
        }
        return false;
    }

    private static bool IsStandingSurface(Collider ground)
    {
        if (ground.GetComponentInParent<ClimbableSurface>() != null) return true;
        for (var parent = ground.transform; parent != null; parent = parent.parent)
            if (parent.name == "Floor") return true;
        return false;
    }

    private static Vector3 RotatedExtents(Quaternion rotation, Vector3 extents) =>
        Abs(rotation * Vector3.right * extents.x) + Abs(rotation * Vector3.up * extents.y) +
        Abs(rotation * Vector3.forward * extents.z);

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
