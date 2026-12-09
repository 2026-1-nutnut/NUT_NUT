using UnityEngine;
using UnityEngine.AI;

// All positions here are world-space feet, except the centre of the tumbling body during flight.
internal sealed class SquirrelThrowLanding
{
    private const float StandClearance = .035f;
    private const float WalkoutLength = .9f;
    private static readonly int[] ThrowAngles = { 0, 35, -35, 70, -70, 105, -105, 145, -145, 180 };
    private readonly CharacterController character;
    private readonly RaycastHit[] hits = new RaycastHit[32];
    private readonly Collider[] overlaps = new Collider[32];
    private readonly float radius;
    private readonly float height;
    private readonly float minNormalY;

    internal SquirrelThrowLanding(CharacterController character)
    {
        this.character = character;
        Vector3 scale = character.transform.lossyScale;
        radius = character.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        height = Mathf.Max(2 * radius, character.height * Mathf.Abs(scale.y));
        minNormalY = Mathf.Cos(Mathf.Min(character.slopeLimit, 55f) * Mathf.Deg2Rad);
    }

    internal Vector3 RootAt(Vector3 feet, Quaternion upright) => feet + Vector3.up * (height * .5f) -
        upright * Vector3.Scale(character.center, character.transform.lossyScale);

    internal bool TryPlan(Vector3 start, Vector3 ownerFeet, Vector3 forward, float speed, Transform owner,
        out Vector3 landing, out Vector3 velocity)
    {
        forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        landing = velocity = default;
        float flightRadius = height * .5f;
        if (!SphereClear(start, flightRadius, owner)) return false;
        // Spin can turn the whole capsule sideways. Sweep its enclosing sphere along the proposed arc.
        for (int ring = 0; ring < 2; ring++)
        foreach (int angle in ThrowAngles)
        {
            Vector3 direction = Quaternion.Euler(0, angle, 0) * forward;
            Vector3 probe = ownerFeet + direction * (ring == 0 ? 1.65f : 1.05f);
            if (!TryLanding(probe, out landing)) continue;
            Vector3 end = landing + Vector3.up * (flightRadius + StandClearance);
            float time = Mathf.Clamp(Vector3.ProjectOnPlane(end - start, Vector3.up).magnitude / speed, .28f, .72f);
            velocity = (end - start) / time - .5f * Physics.gravity * time;
            Vector3 previous = start;
            bool clear = true;
            for (int i = 1; i <= 8; i++)
            {
                float t = time * i / 8;
                Vector3 next = start + velocity * t + Physics.gravity * (.5f * t * t);
                if (!SpherePathClear(previous, next, flightRadius, i == 1 ? owner : null))
                { clear = false; break; }
                previous = next;
            }
            if (clear) return true;
        }
        return false;
    }

    internal bool TrySetDownNear(Vector3 anchor, out Vector3 feet, Transform owner = null)
    {
        if (TryLanding(anchor, out feet)) return true;
        Vector3 lift = Vector3.up * (height * .5f + StandClearance);
        if (!SphereClear(anchor + lift, radius, owner)) return false;
        for (int ring = 1; ring <= 3; ring++)
        foreach (int angle in ThrowAngles)
        {
            Vector3 probe = anchor + Quaternion.Euler(0, angle, 0) * Vector3.forward * (ring * .65f);
            if (!TryLanding(probe, out feet)) continue;
            if (SpherePathClear(anchor + lift, feet + lift, radius, owner)) return true;
        }
        return false;
    }

    // A moving obstacle may seal off the entire capture area. Prefer another place on this floor
    // before considering the original spawn, which can be in the garden outside the NPC NavMesh.
    internal bool TryEmergencyLanding(Vector3 anchor, Vector3 spawn, out Vector3 feet)
    {
        var house = HouseNavigation.Current;
        var room = house != null ? house.RoomAt(anchor) : null;
        Vector3? nearestOnFloor = null;
        for (int ring = 1; ring <= 5; ring++)
        foreach (int angle in ThrowAngles)
        {
            Vector3 probe = anchor + Quaternion.Euler(0, angle, 0) * Vector3.forward * (1.25f * ring);
            if (!TryLanding(probe, out feet) || Mathf.Abs(feet.y - anchor.y) > .25f) continue;
            if (room == null || house.RoomAt(feet) == room) return true;
            nearestOnFloor ??= feet;
        }
        if (nearestOnFloor.HasValue)
        {
            feet = nearestOnFloor.Value;
            return true;
        }
        return TryLanding(spawn, out feet, requireHouseFloor: false);
    }

    internal bool TryLanding(Vector3 nearFloor, out Vector3 feet, bool requireHouseFloor = true)
    {
        if (!TryFooting(nearFloor, .62f, out feet) || !CanStand(feet)) return false;
        // Keep furniture tops and separate floors off the list when the house supplies a walkable floor.
        var house = HouseNavigation.Current;
        if (requireHouseFloor && house != null && house.IsBuilt &&
            (!NavMesh.SamplePosition(feet, out var nav, .45f, NavMesh.AllAreas) ||
             Mathf.Abs(nav.position.y - feet.y) > .20f)) return false;
        for (int i = 0; i < 8; i++)
        {
            Vector3 stride = Quaternion.Euler(0, i * 45, 0) * Vector3.forward * (WalkoutLength / 4);
            Vector3 from = feet;
            for (int step = 1; step <= 4; step++)
            {
                if (!TryFooting(from + stride, .24f, out var to) || !CanStand(to) ||
                    !CanWalkBetween(from, to)) break;
                if (step == 4) return true;
                from = to;
            }
        }
        return false;
    }

    private bool TryFooting(Vector3 probe, float range, out Vector3 feet)
    {
        feet = default;
        int n = Physics.RaycastNonAlloc(probe + Vector3.up * range, Vector3.down, hits, range * 2,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (n == hits.Length) return false;
        float best = float.PositiveInfinity;
        RaycastHit surface = default;
        for (int i = 0; i < n; i++)
        {
            var hit = hits[i];
            if (hit.collider.transform.IsChildOf(character.transform) || hit.distance >= best) continue;
            surface = hit;
            best = hit.distance;
        }
        if (surface.collider == null || surface.normal.y < minNormalY ||
            surface.rigidbody != null && !surface.rigidbody.isKinematic ||
            surface.collider.GetComponentInParent<NpcBrain>() != null ||
            surface.collider.GetComponentInParent<DogBrain>() != null) return false;
        feet = surface.point + Vector3.up * StandClearance;
        return true;
    }

    private bool CanStand(Vector3 feet)
    {
        Vector3 low = feet + Vector3.up * radius, high = feet + Vector3.up * (height - radius);
        int n = Physics.OverlapCapsuleNonAlloc(low, high, radius, overlaps, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        return ClearOverlaps(n, null);
    }

    private bool CanWalkBetween(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        int n = Physics.CapsuleCastNonAlloc(from + Vector3.up * radius, from + Vector3.up * (height - radius),
            radius, delta.normalized, hits, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        return ClearHits(n, null);
    }

    private bool SphereClear(Vector3 center, float size, Transform ignore)
    {
        int n = Physics.OverlapSphereNonAlloc(center, size, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        return ClearOverlaps(n, ignore);
    }

    private bool SpherePathClear(Vector3 from, Vector3 to, float size, Transform ignore)
    {
        Vector3 delta = to - from;
        int n = Physics.SphereCastNonAlloc(from, size, delta.normalized, hits, delta.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        return ClearHits(n, ignore);
    }

    private bool ClearOverlaps(int count, Transform ignore)
    {
        if (count == overlaps.Length) return false;
        for (int i = 0; i < count; i++)
            if (Blocks(overlaps[i], ignore)) return false;
        return true;
    }

    private bool ClearHits(int count, Transform ignore)
    {
        if (count == hits.Length) return false;
        for (int i = 0; i < count; i++)
            if (Blocks(hits[i].collider, ignore)) return false;
        return true;
    }

    private bool Blocks(Collider collider, Transform ignore) => !collider.transform.IsChildOf(character.transform) &&
        (ignore == null || !collider.transform.IsChildOf(ignore));
}
