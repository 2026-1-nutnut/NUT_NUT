using UnityEngine;

// Checks the actual collision geometry, including bridge rails and deck, before directing a cast.
internal sealed class TownFishingCast
{
    private static readonly float[] LiftAngles = { .60f, 1f, 1.35f, 1.7f, 2.1f };
    private readonly RaycastHit[] hits = new RaycastHit[24];
    private readonly Transform player, paw;
    private readonly Vector3 localTip;
    private Collider support;
    private Bounds supportFootprint;
    private bool localFootprint;
    internal bool OnStructure => support != null;

    internal TownFishingCast(Transform player, Transform paw, GameObject rod)
    {
        this.player = player;
        this.paw = paw;
        localTip = Vector3.Scale(rod.transform.InverseTransformPoint(rod.transform.Find("TipEye").position),
            rod.transform.lossyScale);
    }

    internal bool ClearSegment(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance < .005f) return true;
        return !HasHit(from, delta / distance, distance) && !HasHit(to, -delta / distance, distance);
    }

    private bool HasHit(Vector3 from, Vector3 direction, float distance)
    {
        int count = Physics.RaycastNonAlloc(from, direction, hits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i].collider;
            if (hit != null && hit.transform != player && !hit.transform.IsChildOf(player)) return true;
        }
        return false;
    }

    internal bool OpenSurface(Vector3 water)
    {
        if (support != null)
        {
            var sample = new Vector3(water.x, support.bounds.center.y, water.z);
            if (localFootprint) sample = support.transform.InverseTransformPoint(sample);
            // The bridge has gaps between planks; exclude its entire horizontal footprint.
            if (sample.x >= supportFootprint.min.x && sample.x <= supportFootprint.max.x &&
                sample.z >= supportFootprint.min.z && sample.z <= supportFootprint.max.z) return false;
        }
        return ClearSegment(water + Vector3.up * 3.8f, water + Vector3.up * .035f);
    }

    internal void RefreshSupport(Transform terrain)
    {
        int count = Physics.RaycastNonAlloc(player.position + Vector3.up * .10f, Vector3.down, hits, 2f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        support = null;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.collider == null || hit.transform == player || hit.transform.IsChildOf(player) || hit.distance >= nearest) continue;
            nearest = hit.distance;
            support = hit.collider;
        }
        if (support == null || support.transform == terrain || support.transform.IsChildOf(terrain))
        {
            support = null;
            return;
        }
        localFootprint = true;
        if (support is MeshCollider mesh && mesh.sharedMesh != null) supportFootprint = mesh.sharedMesh.bounds;
        else if (support is BoxCollider box) supportFootprint = new Bounds(box.center, box.size);
        else
        {
            supportFootprint = support.bounds;
            localFootprint = false;
        }
        supportFootprint.Expand(new Vector3(.40f,0f,.40f));
    }

    internal Vector3 PredictedGrip(Vector3 direction)
    {
        Vector3 localGrip = player.InverseTransformPoint(paw.position);
        return player.position + Quaternion.LookRotation(direction) * Vector3.Scale(localGrip, player.lossyScale);
    }

    internal Vector3 Tip(Vector3 grip, Vector3 direction, float lift)
    {
        var rotation = Rotation(direction, lift);
        return grip + rotation * localTip;
    }

    internal static Quaternion Rotation(Vector3 direction, float lift) =>
        Quaternion.FromToRotation(Vector3.up, (direction + Vector3.up * lift).normalized);

    internal bool ClearLine(Vector3 tip, Vector3 water, float sag)
    {
        Vector3 middle = Vector3.Lerp(tip, water, .5f) - Vector3.up * sag;
        return ClearSegment(tip, middle) && ClearSegment(middle, water);
    }

    internal bool TryAngle(Vector3 water, Vector3 direction, out float lift)
    {
        lift = LiftAngles[0];
        if (!OpenSurface(water)) return false;
        Vector3 grip = PredictedGrip(direction);
        foreach (float angle in LiftAngles)
        {
            Vector3 tip = Tip(grip, direction, angle);
            if (!ClearSegment(grip, tip) || !ClearLine(tip, water, .02f)) continue;
            lift = angle;
            return true;
        }
        return false;
    }

    internal bool TryAdjustedAngle(Vector3 grip, Vector3 direction, Vector3 water, float preferred, out float lift)
    {
        lift = preferred;
        Vector3 tip = Tip(grip, direction, lift);
        if (ClearSegment(grip, tip) && ClearLine(tip, water, .02f)) return true;
        foreach (float angle in LiftAngles)
        {
            tip = Tip(grip, direction, angle);
            if (!ClearSegment(grip, tip) || !ClearLine(tip, water, .02f)) continue;
            lift = angle;
            return true;
        }
        return false;
    }

    // Every intermediate step must stay exposed so a moving line cannot swing through a deck.
    internal Vector3 ExposedRoute(Vector3 from, Vector3 to, Vector3 tip, float sag)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / .16f));
        Vector3 last = from;
        for (int i = 1; i <= steps; i++)
        {
            var p = Vector3.Lerp(from, to, (float)i / steps);
            if (!OpenSurface(p) || !ClearLine(tip, p, sag)) break;
            last = p;
        }
        return last;
    }
}
