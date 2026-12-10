using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Builds the NPC NavMesh at runtime from the house colliders (both floors and the stairs), with a
// human-sized agent, and links every DoorPassage across its doorway. Runtime building keeps
// ProjectSettings untouched (no new agent type) and works with any house prefab.
[DefaultExecutionOrder(-100), DisallowMultipleComponent]
public sealed class HouseNavigation : MonoBehaviour
{
    [SerializeField, Tooltip("Roots whose colliders make up the walkable house.")]
    private Transform[] houseRoots = new Transform[0];
    [SerializeField, Tooltip("Solid geometry outside the house roots that must cut the walkable surface.")]
    private Transform[] obstacleRoots = new Transform[0];
    [SerializeField] private float agentRadius = 0.25f;
    [SerializeField] private float agentHeight = 1.75f;
    [SerializeField] private float agentClimb = 0.35f;
    [SerializeField] private float agentSlope = 40f;
    [SerializeField, Min(0f)] private float minRegionArea = 0.2f;
    [SerializeField] private bool buildOnAwake = true;

    private NavMeshDataInstance dataInstance;
    private readonly List<NavMeshLinkInstance> links = new List<NavMeshLinkInstance>();
    private readonly List<RoomZone> rooms = new List<RoomZone>();
    private readonly List<DoorPassage> doors = new List<DoorPassage>();
    private readonly List<ActivitySpot> spots = new List<ActivitySpot>();
    private readonly List<BoxCollider> stairs = new List<BoxCollider>();
    private NavMeshPath stairApproachPath;
    private readonly Vector3[] stairApproachCorners = new Vector3[32];
    private readonly List<TrackedProp> movableProps = new List<TrackedProp>();
    private NavMeshData builtData;
    private float nextPropCheck;
    private float firstPropChange = -1f;
    private float lastPropChange;
    private readonly RaycastHit[] doorwayHits = new RaycastHit[24];

    private sealed class TrackedProp
    {
        internal Pushable Prop;
        internal Vector3 Position;
        internal Quaternion Rotation;
        internal bool Active;
    }

    public static HouseNavigation Current { get; private set; }
    public bool IsBuilt { get; private set; }
    public int AgentTypeId { get; private set; }
    public IReadOnlyList<RoomZone> Rooms => rooms;
    public IReadOnlyList<DoorPassage> Doors => doors;
    public IReadOnlyList<ActivitySpot> Spots => spots;
    public string BuildReport { get; private set; } = "";
    public float AgentRadius => agentRadius;
    public float AgentHeight => agentHeight;
    internal int Revision { get; private set; }

    private void Awake()
    {
        Current = this;
        if (buildOnAwake) Build();
    }

    private void OnDestroy()
    {
        Clear();
        if (Current == this) Current = null;
    }

    private void Update()
    {
        if (!IsBuilt || Time.time < nextPropCheck) return;
        nextPropCheck = Time.time + 0.10f;
        foreach (var tracked in movableProps)
        {
            var prop = tracked.Prop;
            bool active = prop != null && prop.gameObject.activeInHierarchy;
            bool changed = tracked.Active != active || active &&
                ((prop.transform.position - tracked.Position).sqrMagnitude > 0.04f * 0.04f ||
                 Quaternion.Angle(tracked.Rotation, prop.transform.rotation) > 2f);
            if (!changed) continue;
            ReadPropPose(tracked);
            if (firstPropChange < 0f) firstPropChange = Time.time;
            lastPropChange = Time.time;
        }
        if (firstPropChange >= 0f && (Time.time - lastPropChange >= 0.20f || Time.time - firstPropChange >= 0.65f))
            Refresh();
    }

    private static void ReadPropPose(TrackedProp tracked)
    {
        tracked.Active = tracked.Prop != null && tracked.Prop.gameObject.activeInHierarchy;
        if (!tracked.Active) return;
        tracked.Position = tracked.Prop.transform.position;
        tracked.Rotation = tracked.Prop.transform.rotation;
    }

    public void Configure(Transform[] roots) => houseRoots = roots;

    public void Clear()
    {
        foreach (var l in links) NavMesh.RemoveLink(l);
        links.Clear();
        if (dataInstance.valid) dataInstance.Remove();
        if (builtData != null)
        {
            if (Application.isPlaying) Destroy(builtData);
            else DestroyImmediate(builtData);
        }
        builtData = null;
        IsBuilt = false;
    }

    public void Build() => BuildInternal(false);

    // Doors and moved props update only the affected NavMesh tiles, then refresh the door links.
    public void Refresh()
    {
        if (builtData == null || !dataInstance.valid) { BuildInternal(false); return; }
        BuildInternal(true);
    }

    private Bounds builtBounds;

    private void BuildInternal(bool incremental)
    {
        if (incremental)
        {
            foreach (var l in links) NavMesh.RemoveLink(l);
            links.Clear();
        }
        else Clear();
        Current = this;
        rooms.Clear(); doors.Clear(); spots.Clear(); stairs.Clear();
        GetComponentsInChildren(true, rooms);
        foreach (var r in rooms) r.Collect();
        foreach (var r in rooms) spots.AddRange(r.Spots);
        foreach (var root in houseRoots)
        {
            if (root == null) continue;
            doors.AddRange(root.GetComponentsInChildren<DoorPassage>(true));
            foreach (var ramp in root.GetComponentsInChildren<BoxCollider>(true))
                if (ramp.name == "Stair Walk Surface") stairs.Add(ramp);
        }
        doors.AddRange(GetComponentsInChildren<DoorPassage>(true));

        movableProps.Clear();
        foreach (var prop in FindObjectsByType<Pushable>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            if (prop.gameObject.scene != gameObject.scene) continue;
            var tracked = new TrackedProp { Prop = prop };
            ReadPropPose(tracked);
            movableProps.Add(tracked);
        }
        firstPropChange = -1f;

        // Human-sized build settings based on the default agent type (id 0); nothing is saved to the project.
        var settings = NavMesh.GetSettingsByID(0);
        AgentTypeId = settings.agentTypeID;
        settings.agentRadius = agentRadius;
        settings.agentHeight = agentHeight;
        settings.agentClimb = agentClimb;
        settings.agentSlope = agentSlope;
        settings.overrideVoxelSize = true;
        settings.voxelSize = agentRadius / 3f;
        // Furniture splits small rooms (bathrooms) into pieces under the default 2 m² region limit,
        // which Recast would discard; keep small walkable pockets.
        settings.minRegionArea = minRegionArea;
        // Small tiles (~4 m) so a door change only rebuilds the tiles around that door.
        settings.overrideTileSize = true;
        settings.tileSize = 48;

        var sources = new List<NavMeshBuildSource>();
        var bounds = new Bounds();
        bool hasBounds = false;
        var markups = new List<NavMeshBuildMarkup>();
        foreach (var root in houseRoots)
        {
            if (root == null) continue;
            var found = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(root, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, found);
            sources.AddRange(found);
            foreach (var c in root.GetComponentsInChildren<Collider>())
            {
                if (!hasBounds) { bounds = c.bounds; hasBounds = true; } else bounds.Encapsulate(c.bounds);
            }
        }
        // Drop trigger volumes, the NPC itself, and thin floor decor (rugs, mats): they are walkable anyway and
        // their edges split the floor into disconnected islands.
        sources.RemoveAll(s => s.component is Collider col &&
                               (col.isTrigger || col.GetComponentInParent<NpcBrain>() != null ||
                                col.GetComponentInParent<Pushable>() != null || IsInObstacleRoots(col.transform) || IsThinDecor(col)));
        int obstacleArea = NavMesh.GetAreaFromName("Not Walkable");
        foreach (var root in obstacleRoots)
            if (root != null) CollectObstacleSources(root, obstacleArea, markups, sources);
        foreach (var tracked in movableProps)
            if (tracked.Active) CollectObstacleSources(tracked.Prop.transform, obstacleArea, markups, sources);
        bounds.Expand(1f);

        if (incremental)
        {
            // Same bounds as the first build: a swinging leaf must not grow the bounds and force a full rebuild.
            if (!NavMeshBuilder.UpdateNavMeshData(builtData, settings, sources, builtBounds))
            {
                BuildInternal(false);
                return;
            }
        }
        else
        {
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data == null) { BuildReport = "NavMesh build failed"; return; }
            builtData = data;
            builtBounds = bounds;
            dataInstance = NavMesh.AddNavMeshData(data);
        }

        int linked = 0;
        foreach (var d in doors)
        {
            d.Cache(true);
            if (!FindLinkEnd(d, true, out var a) || !FindLinkEnd(d, false, out var b))
                continue;
            d.SetLinkEnds(a.position, b.position);
            d.ResolveRooms(rooms);
            // An open leaf is now an obstacle beside the doorway. Prefer its real
            // walkable corridor to a straight link that might intersect that leaf.
            if (d.IsOpen)
            {
                var openPath = new NavMeshPath();
                if (NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, openPath) &&
                    openPath.status == NavMeshPathStatus.PathComplete)
                {
                    float length = 0f;
                    for (int i = 1; i < openPath.corners.Length; i++)
                        length += Vector3.Distance(openPath.corners[i - 1], openPath.corners[i]);
                    if (length < Vector3.Distance(a.position, b.position) + 2f) continue;
                }
            }
            // Links are shortcuts across door leaves, so the surface alone cannot veto a moved prop there.
            if (ObstacleBlocksLink(a.position, b.position)) continue;
            var link = new NavMeshLinkData
            {
                startPosition = a.position, endPosition = b.position, width = 0.6f, costModifier = -1f,
                bidirectional = true, area = 0, agentTypeID = AgentTypeId
            };
            var inst = NavMesh.AddLink(link);
            if (NavMesh.IsLinkValid(inst)) { links.Add(inst); linked++; }
        }

        var tri = NavMesh.CalculateTriangulation();
        IsBuilt = true;
        Revision++;
        BuildReport = $"navmesh {tri.indices.Length / 3} tris, sources {sources.Count}, rooms {rooms.Count}, spots {spots.Count}, doors {doors.Count} (linked {linked}), movable props {movableProps.Count}";
    }

    private static void CollectObstacleSources(Transform root, int area, List<NavMeshBuildMarkup> markups,
        List<NavMeshBuildSource> destination)
    {
        var found = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(root, ~0, NavMeshCollectGeometry.PhysicsColliders, area, markups, found);
        foreach (var source in found)
            if (source.component is Collider col && !col.isTrigger) destination.Add(source);
    }

    private bool IsInObstacleRoots(Transform item)
    {
        foreach (var root in obstacleRoots)
            if (root != null && item.IsChildOf(root)) return true;
        return false;
    }

    private bool ObstacleBlocksLink(Vector3 start, Vector3 end)
    {
        var delta = end - start;
        float length = delta.magnitude;
        if (length <= 0.001f) return false;
        float radius = Mathf.Max(0.1f, agentRadius - 0.025f);
        int count = Physics.CapsuleCastNonAlloc(start + Vector3.up * (radius + 0.36f),
            start + Vector3.up * (agentHeight - radius), radius, delta / length, doorwayHits, length,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == doorwayHits.Length) return true;
        for (int i = 0; i < count; i++)
        {
            var collider = doorwayHits[i].collider;
            if (collider.GetComponentInParent<Pushable>() != null || IsInObstacleRoots(collider.transform)) return true;
        }
        return false;
    }

    private static readonly string[] StructuralGroups = { "Floor", "Struct", "Shell", "Ceilings", "Stair", "Stairwell Enclosure" };

    [SerializeField, Tooltip("Props smaller than this footprint (and lower than clutterMaxHeight) do not block the NPC.")]
    private float clutterMaxFootprint = 1.0f;
    [SerializeField] private float clutterMaxHeight = 1.3f;

    // Rugs/mats (flat) and small clutter (toys, buckets, brooms) are left out of the NavMesh: the rugs are
    // walkable anyway and the clutter would otherwise cut rooms off from their doors.
    private bool IsThinDecor(Collider col)
    {
        if (IsInObstacleRoots(col.transform) || col.GetComponentInParent<Pushable>() != null) return false;
        for (var t = col.transform; t != null; t = t.parent)
            if (System.Array.IndexOf(StructuralGroups, t.name) >= 0) return false;
        if (col.GetComponentInParent<RaidDoor>() != null || col.GetComponentInParent<ClimbableSurface>() != null) return false;
        var s = col.bounds.size;
        if (s.y < 0.06f) return true;
        return s.x < clutterMaxFootprint && s.z < clutterMaxFootprint && s.y < clutterMaxHeight;
    }

    // Closest point to the door on its side that sits on the NavMesh, searching 0.6-1.4 m out.
    private static bool FindLinkEnd(DoorPassage door, bool positive, out NavMeshHit best)
    {
        best = default;
        float bestError = float.MaxValue;
        var normal = positive ? door.Normal : -door.Normal;
        var lateral = Vector3.Cross(Vector3.up, door.Normal);
        foreach (float distance in new[] { 0.9f, 0.75f, 1.05f, 0.6f, 1.2f, 1.4f })
        {
            foreach (float side in new[] { 0f, 0.2f, -0.2f })
            {
                var probe = door.Center + normal * distance + lateral * side;
                if (!NavMesh.SamplePosition(probe, out var hit, 0.2f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(hit.position.y - door.Center.y) > 0.25f ||
                    Vector3.Dot(hit.position - door.Center, normal) < 0.25f) continue;
                float error = (hit.position - probe).magnitude + Mathf.Abs(distance - 0.9f) * 0.2f + Mathf.Abs(side) * 0.3f;
                if (error < bestError) { bestError = error; best = hit; }
            }
            if (bestError < 0.05f) break;
        }
        return bestError < float.MaxValue;
    }

    public RoomZone RoomAt(Vector3 point)
    {
        var p = point + Vector3.up * 0.5f;
        RoomZone best = null;
        foreach (var r in rooms)
        {
            if (!r.Contains(p)) continue;
            if (best == null || (best.IsHall && !r.IsHall)) best = r; // a room wins over an overlapping hall
        }
        return best;
    }

    public DoorPassage DoorNear(Vector3 a, Vector3 b, float tolerance = 0.35f)
    {
        foreach (var d in doors)
        {
            var p = d.EndPoint(true); var n = d.EndPoint(false);
            if ((Flat(a - p) < tolerance && Flat(b - n) < tolerance) || (Flat(a - n) < tolerance && Flat(b - p) < tolerance))
                return d;
        }
        return null;
    }

    internal DoorPassage DoorOnSegment(Vector3 from, Vector3 to)
    {
        foreach (var door in doors)
        {
            if (Mathf.Abs(from.y - door.Center.y) > 0.35f ||
                Vector3.ProjectOnPlane(from - door.Center, Vector3.up).sqrMagnitude > 2.25f) continue;
            float a = Vector3.Dot(from - door.Center, door.Normal);
            float b = Vector3.Dot(to - door.Center, door.Normal);
            if (a * b > 0f || Mathf.Abs(a - b) < 0.001f) continue;
            var crossing = Vector3.Lerp(from, to, Mathf.Clamp01(a / (a - b)));
            var lateral = Vector3.ProjectOnPlane(crossing - door.Center, Vector3.up);
            if (lateral.sqrMagnitude <= 0.5f * 0.5f) return door;
        }
        return null;
    }

    // Routes a floor change through the bottom and top of the stair flight. A point already on the flight is
    // used as its own entry/exit: forcing it through the far landing made the NPC overshoot and turn back
    // (and, with the chase repathing every 0.35 s, flip between landings without ever climbing).
    internal bool TryGetStairRoute(Vector3 from, Vector3 to, out Vector3 entry, out Vector3 exit)
    {
        entry = exit = default;
        float bestDistance = float.PositiveInfinity;
        float rise = Mathf.Abs(from.y - to.y);
        bool selectedOccupiedFlight = false;
        foreach (var ramp in stairs)
        {
            if (ramp == null || !ramp.enabled || !ramp.gameObject.activeInHierarchy) continue;
            bool fromOn = OnStairs(ramp, from);
            bool toOn = OnStairs(ramp, to);
            if (fromOn && toOn) return false;
            bool occupiedFlight = fromOn || toOn;
            if (rise < (occupiedFlight ? 0.4f : 1.3f) || selectedOccupiedFlight && !occupiedFlight) continue;
            var half = ramp.size * 0.5f;
            var lower = ramp.transform.TransformPoint(ramp.center + new Vector3(0, half.y, -half.z));
            var upper = ramp.transform.TransformPoint(ramp.center + new Vector3(0, half.y, half.z));
            var forward = Vector3.ProjectOnPlane(upper - lower, Vector3.up).normalized;
            lower -= forward * 0.5f;
            upper += forward * 0.6f;
            if (!NavMesh.SamplePosition(lower, out var a, 0.4f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(upper, out var b, 0.4f, NavMesh.AllAreas)) continue;
            bool ascending = from.y < to.y;
            var candidateEntry = fromOn ? from : (ascending ? a.position : b.position);
            // Already at the landing: start from here instead of returning to the point just crossed.
            if (!fromOn && Flat(candidateEntry - from) < 1f && Mathf.Abs(candidateEntry.y - from.y) < 0.4f)
                candidateEntry = from;
            var candidateExit = toOn ? to : (ascending ? b.position : a.position);
            if (stairs.Count == 1)
            {
                entry = candidateEntry;
                exit = candidateExit;
                return true;
            }

            // A nearby service stair can be behind a wall. Compare walkable approaches to both
            // landings, and stay on the occupied flight when replanning a chase mid-climb.
            float distance = StairApproachLength(from, candidateEntry) +
                             Vector3.Distance(candidateEntry, candidateExit) +
                             StairApproachLength(candidateExit, to);
            if (float.IsInfinity(distance) || occupiedFlight == selectedOccupiedFlight && distance >= bestDistance) continue;
            entry = candidateEntry;
            exit = candidateExit;
            bestDistance = distance;
            selectedOccupiedFlight = occupiedFlight;
        }
        return !float.IsInfinity(bestDistance);
    }

    private float StairApproachLength(Vector3 from, Vector3 to)
    {
        if ((from - to).sqrMagnitude < 0.0001f) return 0f;
        stairApproachPath ??= new NavMeshPath();
        if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, stairApproachPath) ||
            stairApproachPath.status != NavMeshPathStatus.PathComplete) return float.PositiveInfinity;
        int count = stairApproachPath.GetCornersNonAlloc(stairApproachCorners);
        var corners = count < stairApproachCorners.Length ? stairApproachCorners : stairApproachPath.corners;
        if (count == stairApproachCorners.Length) count = corners.Length;
        float length = 0f;
        for (int i = 1; i < count; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    internal int StairTravelDirection(Vector3 from, Vector3 to)
    {
        var movement = to - from;
        if (Mathf.Abs(movement.y) < 0.0005f || movement.sqrMagnitude > 0.25f) return 0;

        foreach (var ramp in stairs)
        {
            if (ramp == null || !ramp.enabled || !ramp.gameObject.activeInHierarchy ||
                (!OnStairs(ramp, from) && !OnStairs(ramp, to))) continue;

            var uphill = Vector3.ProjectOnPlane(ramp.transform.forward, Vector3.up);
            float along = Vector3.Dot(movement, uphill);
            if (along * movement.y > 0f) return movement.y > 0f ? 1 : -1;
        }
        return 0;
    }

    private static bool OnStairs(BoxCollider ramp, Vector3 point)
    {
        var local = ramp.transform.InverseTransformPoint(point) - ramp.center;
        var half = ramp.size * 0.5f;
        var scale = ramp.transform.lossyScale;
        float marginX = 0.3f / Mathf.Max(0.001f, Mathf.Abs(scale.x));
        float marginZ = 0.25f / Mathf.Max(0.001f, Mathf.Abs(scale.z));
        if (Mathf.Abs(local.x) > half.x + marginX || Mathf.Abs(local.z) > half.z + marginZ) return false;
        var lowest = ramp.bounds.min.y;
        var highest = ramp.bounds.max.y;
        return point.y > lowest + 0.25f && point.y < highest - 0.25f;
    }

    private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    // Walls, floors/ceilings and door leaves damp sound; furniture and clutter do not.
    internal bool BlocksSound(Collider collider)
    {
        if (collider == null || collider.isTrigger) return false;
        if (collider.GetComponentInParent<NpcBrain>() != null || collider.GetComponentInParent<PlayerController>() != null)
            return false;
        if (collider.GetComponentInParent<RaidDoor>() != null) return true;
        for (var t = collider.transform; t != null; t = t.parent)
            if (System.Array.IndexOf(StructuralGroups, t.name) >= 0) return t.name != "Stair";
        return false;
    }

    internal bool BlocksMovement(Collider collider)
    {
        if (collider == null || collider.isTrigger || collider.GetComponentInParent<NpcBrain>() != null)
            return false;
        if (collider.GetComponentInParent<PlayerController>() != null)
            return false;
        return !IsThinDecor(collider);
    }
}
