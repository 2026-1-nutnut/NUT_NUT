using System;
using System.Collections.Generic;
using UnityEngine;

// A checked, same-scene route: push a household object to the dock, jump onto
// its usable seat/top, then land on the furniture holding the loot.
[DisallowMultipleComponent]
public sealed class RaidLootStepRoute : MonoBehaviour
{
    [SerializeField] private Collider surface;
    [SerializeField] private Pushable step;
    [SerializeField] private RoomZone room;
    [SerializeField] private Vector3 dockPosition;
    [SerializeField] private Vector3 landingFeet;
    [SerializeField] private Vector3 takeoffFeet;
    [SerializeField, Tooltip("Optional points where the player changes the direction of the push.")]
    private Vector3[] pushWaypoints = Array.Empty<Vector3>();

    public Collider Surface => surface;
    public Pushable Step => step;
    public RoomZone Room => room;
    public Vector3 DockPosition => dockPosition;
    public Vector3 LandingFeet => landingFeet;
    public Vector3 TakeoffFeet => takeoffFeet;
    public IReadOnlyList<Vector3> PushWaypoints => pushWaypoints;
    public Vector3 StepFeet => step == null ? dockPosition :
        dockPosition + step.StepShape.bounds.center - step.transform.position +
        Vector3.up * (step.StepShape.bounds.extents.y + 0.03f);

    public void Configure(Collider destination, Pushable movable, RoomZone zone,
        Vector3 dock, Vector3 landing, Vector3 takeoff, Vector3[] waypoints = null)
    {
        surface = destination;
        step = movable;
        room = zone;
        dockPosition = dock;
        landingFeet = landing;
        takeoffFeet = takeoff;
        pushWaypoints = waypoints ?? Array.Empty<Vector3>();
    }

    public bool Validate(CharacterController body, out string reason)
    {
        reason = "Missing route reference";
        if (!isActiveAndEnabled || surface == null || step == null || room == null || body == null ||
            !surface.enabled || !step.CanPush || step.StepShape == null ||
            !body.TryGetComponent(out PlayerController player)) return false;
        if (surface.gameObject.scene != gameObject.scene || step.gameObject.scene != gameObject.scene)
            return false;

        if (!TryFloor(dockPosition + Vector3.up * 0.2f, step, out var floor))
        { reason = "No level floor at dock"; return false; }
        var stepFeet = StepFeet;
        float firstRise = stepFeet.y - 0.03f - floor.y;
        float secondRise = landingFeet.y - stepFeet.y;
        if (firstRise < 0.08f || firstRise > player.JumpHeight - 0.035f ||
            secondRise < 0.06f || secondRise > player.JumpHeight - 0.035f)
        { reason = "Jump height budget"; return false; }
        var initialTop = step.StepShape.bounds.center +
            Vector3.up * (step.StepShape.bounds.extents.y + 0.03f);
        if (PlanarDistance(initialTop, landingFeet) <= player.JumpHorizontalRange(secondRise) + 0.08f)
        { reason = "Step is already within jumping distance; no push needed"; return false; }
        if (!room.Contains(dockPosition + Vector3.up * 0.1f) || !room.Contains(takeoffFeet) ||
            !room.Contains(landingFeet))
        { reason = "Route leaves its room"; return false; }
        if (!surface.Raycast(new Ray(landingFeet + Vector3.up * 0.025f, Vector3.down), out var ground, 0.10f) ||
            ground.normal.y < 0.95f)
        { reason = "Landing has no supporting surface"; return false; }
        if (!StandingSpace(landingFeet, body, step) || !StandingSpace(takeoffFeet, body, step))
        { reason = "No standing/head space"; return false; }
        if (!JumpClear(takeoffFeet, stepFeet, body, player, step, null) ||
            !JumpClear(stepFeet, landingFeet, body, player, step, surface))
        { reason = "Jump arc or landing blocked"; return false; }
        if (!PushLaneClear(body, floor.y))
        { reason = "Push corridor blocked or unsupported"; return false; }
        if (HasFixedBypass(body, player, floor.y, out string bypass))
        { reason = "Fixed furniture bypass: " + bypass; return false; }
        reason = "OK";
        return true;
    }

    internal bool TryAccess(Vector3 target, CharacterController body, PlayerInteractor pickup,
        out Bounds reservation, out float minimumFeetY, bool validated = false)
    {
        reservation = default;
        minimumFeetY = float.NegativeInfinity;
        if ((!validated && !Validate(body, out _)) || !pickup.CanReachPickup(
                landingFeet + Vector3.up * (BodyHeight(body) * 0.5f), target)) return false;
        minimumFeetY = landingFeet.y - 0.05f;
        reservation = new Bounds(step.transform.position, Vector3.zero);
        foreach (var waypoint in pushWaypoints)
            reservation.Encapsulate(waypoint);
        reservation.Encapsulate(dockPosition);
        reservation.Encapsulate(landingFeet);
        reservation.Encapsulate(takeoffFeet);
        reservation.Encapsulate(landingFeet + Vector3.up *
            (body.GetComponent<PlayerController>().JumpHeight + BodyHeight(body) + 0.05f));
        reservation.Expand(new Vector3(0.95f, 0.1f, 0.95f));
        return true;
    }

    private bool PushLaneClear(CharacterController body, float floorY)
    {
        Vector3 start = step.transform.position;
        foreach (var waypoint in pushWaypoints)
        {
            if (!room.Contains(waypoint + Vector3.up * 0.1f) ||
                !PushSegmentClear(start, waypoint, body, floorY)) return false;
            start = waypoint;
        }
        return PushSegmentClear(start, dockPosition, body, floorY);
    }

    private bool PushSegmentClear(Vector3 start, Vector3 end, CharacterController body, float floorY)
    {
        Vector3 offset = end - start;
        if (Mathf.Abs(offset.y) > 0.05f) return false;
        float distance = offset.magnitude;
        if (distance < 0.4f) return false;
        Vector3 direction = offset / distance;
        var rb = step.GetComponent<Rigidbody>();
        if (!step.CanFollowPushSegment(start - step.transform.position, offset, body.transform)) return false;
        var bounds = step.StepShape.bounds;
        float back = Mathf.Abs(direction.x) * bounds.extents.x +
                     Mathf.Abs(direction.z) * bounds.extents.z + BodyRadius(body) + 0.045f;
        Vector3 stepCenter = bounds.center + start - step.transform.position;
        Vector3 playerStart = new Vector3(stepCenter.x, floorY + 0.03f, stepCenter.z) - direction * back;
        if (!StandingSpace(playerStart, body, step)) return false;
        Capsule(playerStart, body, out var low, out var high, out float radius);
        foreach (var hit in Physics.CapsuleCastAll(low, high, radius, direction, distance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (hit.rigidbody != rb && !hit.transform.IsChildOf(body.transform)) return false;
        int samples = Mathf.CeilToInt(distance / 0.2f);
        for (int i = 0; i <= samples; i++)
        {
            var sample = Vector3.Lerp(start, end, (float)i / samples);
            if (!TryFloor(sample + Vector3.up * 0.2f, step, out var support) ||
                Mathf.Abs(support.y - floorY) > 0.04f) return false;
        }
        return true;
    }

    private bool HasFixedBypass(CharacterController body, PlayerController player, float floorY, out string bypass)
    {
        bypass = string.Empty;
        // Follow chains too (e.g. nightstand -> bed -> dresser), rather than
        // checking only a single direct jump from a neighbouring low platform.
        var nodes = new List<Vector3>();
        var supports = new List<Collider>();
        var bounds = room.GetComponent<Collider>().bounds;
        var center = new Vector3(bounds.center.x, floorY + player.JumpHeight + 0.1f, bounds.center.z);
        var half = new Vector3(bounds.extents.x, player.JumpHeight + 0.15f, bounds.extents.z);
        foreach (var collider in Physics.OverlapBox(center, half, Quaternion.identity,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (collider == surface || IsFloor(collider) ||
                collider.GetComponentInParent<Pushable>() != null || collider.transform.IsChildOf(body.transform)) continue;
            foreach (var feet in TopPoints(collider, body))
            {
                if (feet.y - 0.03f <= floorY + 0.08f ||
                    feet.y > floorY + 2f * player.JumpHeight + 0.13f) continue;
                if (!room.Contains(feet) || !StandingSpace(feet, body, null) ||
                    nodes.Exists(n => Vector3.Distance(n, feet) < 0.12f)) continue;
                nodes.Add(feet);
                supports.Add(collider);
                if (nodes.Count >= 96)
                { bypass = "dense, unverified geometry"; return true; }
            }
        }
        var reached = new bool[nodes.Count];
        var previous = new int[nodes.Count];
        for (int i = 0; i < previous.Length; i++) previous[i] = -1;
        var goals = new List<Vector3> { landingFeet };
        foreach (var point in TopPoints(surface, body))
            if (Mathf.Abs(point.y - landingFeet.y) < 0.05f && StandingSpace(point, body, null)) goals.Add(point);
        var queue = new Queue<int>();
        for (int i = 0; i < nodes.Count; i++)
            if (nodes[i].y - 0.03f - floorY <= player.JumpHeight - 0.035f)
            { reached[i] = true; queue.Enqueue(i); }
        while (queue.Count > 0)
        {
            int from = queue.Dequeue();
            foreach (var goal in goals)
                if (JumpClear(nodes[from], goal, body, player, null, surface))
                {
                    var path = new List<string>();
                    for (int node = from; node >= 0; node = previous[node]) path.Insert(0, supports[node].name);
                    path.Add(surface.name);
                    bypass = string.Join(" -> ", path);
                    return true;
                }
            for (int to = 0; to < nodes.Count; to++)
                if (!reached[to] && JumpClear(nodes[from], nodes[to], body, player, null, supports[to]))
                { reached[to] = true; previous[to] = from; queue.Enqueue(to); }
        }
        return false;
    }

    private static IEnumerable<Vector3> TopPoints(Collider collider, CharacterController body)
    {
        var b = collider.bounds;
        float inset = BodyRadius(body) + 0.02f;
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        {
            var above = b.center + new Vector3(x * Mathf.Max(0f, b.extents.x - inset), 0,
                z * Mathf.Max(0f, b.extents.z - inset));
            above.y = b.max.y + 0.04f;
            if (collider.Raycast(new Ray(above, Vector3.down), out var hit, b.size.y + 0.08f) && hit.normal.y > 0.95f)
                yield return hit.point + Vector3.up * 0.03f;
        }
    }

    public static bool JumpClear(Vector3 from, Vector3 to, CharacterController body,
        PlayerController player, Pushable ignoredStep, Collider landing)
    {
        float rise = to.y - from.y;
        float duration = player.JumpFlightTime(rise);
        if (duration <= 0f || PlanarDistance(from, to) > player.JumpHorizontalRange(rise) - 0.12f)
            return false;
        Vector3 previous = from;
        const int segments = 16;
        for (int i = 1; i <= segments; i++)
        {
            float t = (float)i / segments;
            var next = Vector3.Lerp(from, to, t);
            next.y = from.y + player.JumpRiseAt(duration * t);
            Capsule(previous, body, out var low, out var high, out float radius);
            Vector3 delta = next - previous;
            foreach (var hit in Physics.CapsuleCastAll(low, high, radius, delta.normalized, delta.magnitude,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(body.transform) ||
                    (ignoredStep != null && hit.collider.GetComponentInParent<Pushable>() == ignoredStep)) continue;
                // Ground contact at takeoff and the expected descending landing
                // are allowed; side/ceiling contacts are not.
                if (hit.normal.y > 0.75f && (i == 1 || (hit.collider == landing && i >= segments - 1))) continue;
                return false;
            }
            previous = next;
        }
        return true;
    }

    public static bool StandingSpace(Vector3 feet, CharacterController body, Pushable ignoredStep)
    {
        Capsule(feet, body, out var low, out var high, out float radius);
        foreach (var overlap in Physics.OverlapCapsule(low, high, radius, Physics.DefaultRaycastLayers,
                     QueryTriggerInteraction.Ignore))
            if (!overlap.transform.IsChildOf(body.transform) &&
                (ignoredStep == null || overlap.GetComponentInParent<Pushable>() != ignoredStep)) return false;
        return true;
    }

    public static bool TryFloor(Vector3 above, Pushable ignoredStep, out Vector3 point)
    {
        point = default;
        float nearest = float.PositiveInfinity;
        foreach (var hit in Physics.RaycastAll(above, Vector3.down, 0.55f, Physics.DefaultRaycastLayers,
                     QueryTriggerInteraction.Ignore))
        {
            if ((ignoredStep != null && hit.collider.GetComponentInParent<Pushable>() == ignoredStep) ||
                hit.normal.y < 0.95f || hit.distance >= nearest || !IsFloor(hit.collider)) continue;
            nearest = hit.distance;
            point = hit.point;
        }
        return !float.IsPositiveInfinity(nearest);
    }

    public static bool IsFloor(Collider collider)
    {
        for (var t = collider.transform; t != null; t = t.parent)
            if (t.name == "Floor" || t.name.StartsWith("SM_LPI_Room_", StringComparison.Ordinal) ||
                t.name.StartsWith("SM_LPI_Struct_Floor_", StringComparison.Ordinal)) return true;
        return false;
    }

    private static void Capsule(Vector3 feet, CharacterController body, out Vector3 low,
        out Vector3 high, out float radius)
    {
        radius = Mathf.Max(0.01f, BodyRadius(body) * 0.92f);
        low = feet + Vector3.up * (radius + 0.008f);
        high = feet + Vector3.up * Mathf.Max(radius + 0.008f, BodyHeight(body) - radius);
    }
    private static float BodyRadius(CharacterController body) =>
        body.radius * Mathf.Max(Mathf.Abs(body.transform.lossyScale.x), Mathf.Abs(body.transform.lossyScale.z));
    internal static float BodyHeight(CharacterController body) =>
        Mathf.Max(body.height * Mathf.Abs(body.transform.lossyScale.y), BodyRadius(body) * 2f);
    private static float PlanarDistance(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;
}
