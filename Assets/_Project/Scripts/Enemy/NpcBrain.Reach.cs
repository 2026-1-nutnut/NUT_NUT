using UnityEngine;
using UnityEngine.AI;

public sealed partial class NpcBrain
{
    private const float ReachGrabWindup = 0.23f;
    private const float HandRadius = 0.045f;

    [SerializeField, Min(0.35f), Tooltip("Maximum horizontal reach beyond normal body contact while chasing.")]
    private float chaseGrabRange = 1.15f;

    private readonly RaycastHit[] reachHits = new RaycastHit[24];
    private readonly Collider[] reachOriginHits = new Collider[16];
    private static readonly float[] ApproachFractions = { 0.45f, 0.54f, 0.66f, 0.80f, 0.94f };

    private bool IsKnownReachTarget()
    {
        if (SquirrelHidden && !KnowsHiddenSquirrel) return false;
        return seesSquirrel || (squirrel.transform.position - lastSeenPosition).sqrMagnitude <= 0.35f * 0.35f;
    }

    private bool CanReachGrab(Vector3 feet, Vector3 target)
    {
        Vector3 delta = target - feet;
        float height = delta.y;
        delta.y = 0f;
        if (height < -0.18f || height > grabMaxHeight || delta.sqrMagnitude > chaseGrabRange * chaseGrabRange)
            return false;

        // Crouch beside low openings, or reach across the top of furniture. The hand must fit all the way.
        float handHeight = Mathf.Clamp(height, 0.24f, House.AgentHeight - 0.27f);
        return ClearHandPath(feet + Vector3.up * handHeight, target) ||
               ClearHandPath(feet + Vector3.up * Mathf.Min(handHeight + 0.28f, House.AgentHeight - 0.17f), target);
    }

    private bool ClearHandPath(Vector3 from, Vector3 to)
    {
        var delta = to - from;
        float length = delta.magnitude;
        if (length > chaseGrabRange + 0.20f) return false;
        int count = Physics.OverlapSphereNonAlloc(from, HandRadius, reachOriginHits,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == reachOriginHits.Length) return false;
        for (int i = 0; i < count; i++)
            if (BlocksHand(reachOriginHits[i])) return false;

        if (length <= 0.01f) return true;
        count = Physics.SphereCastNonAlloc(from, HandRadius, delta / length, reachHits, length,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == reachHits.Length) return false;
        for (int i = 0; i < count; i++)
            if (BlocksHand(reachHits[i].collider)) return false;
        return true;
    }

    private bool BlocksHand(Collider collider) => collider != null && !collider.transform.IsChildOf(transform) &&
        (squirrel == null || !collider.transform.IsChildOf(squirrel.transform));

    private bool BuildPursuitPath(Vector3 target, Vector3? excludedGoal)
    {
        if (NavMesh.SamplePosition(target, out var direct, 0.8f, NavMesh.AllAreas) &&
            IsGrabApproach(direct.position, target, excludedGoal) && BuildPath(direct.position)) return true;

        Vector3 best = default;
        float bestLength = float.PositiveInfinity;
        foreach (float fraction in ApproachFractions)
        {
            float radius = chaseGrabRange * fraction;
            for (int i = 0; i < 32; i++)
            {
                float angle = i * Mathf.PI / 16f;
                var probe = target + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                // The target is its body center; the reachable standing surface can be lower (e.g. a climber).
                if (!NavMesh.SamplePosition(probe + Vector3.down * 0.22f, out var hit, grabMaxHeight, NavMesh.AllAreas))
                    continue;
                if (Vector3.Distance(hit.position, transform.position) >= bestLength ||
                    !IsGrabApproach(hit.position, target, excludedGoal)) continue;
                float length = PathLength(transform.position, hit.position, out _);
                if (length < 0f || length >= bestLength) continue;
                best = hit.position;
                bestLength = length;
            }
        }

        if (!float.IsPositiveInfinity(bestLength) && BuildPath(best)) return true;
        if (!excludedGoal.HasValue && BuildThreatPath(target)) return true;
        corners.Clear();
        cornerIndex = 0;
        pathRevision = House.Revision;
        return false;
    }

    private bool IsGrabApproach(Vector3 feet, Vector3 target, Vector3? excludedGoal) =>
        (!excludedGoal.HasValue || (feet - excludedGoal.Value).sqrMagnitude > 0.32f * 0.32f) &&
        CanReachGrab(feet, target) && !BodyOverlapsObstacle(feet + Vector3.up * 0.015f);

    private static readonly float[] BypassAngles = { -55f, 55f, -85f, 85f, -120f, 120f };

    private bool BuildLocalBypass(Vector3 target)
    {
        var start = transform.position;
        var toward = Vector3.ProjectOnPlane((cornerIndex < corners.Count ? corners[cornerIndex] : target) - start, Vector3.up);
        if (toward.sqrMagnitude < 0.01f) return false;
        Vector3 side = default;
        float best = float.PositiveInfinity;
        foreach (float angle in BypassAngles)
        {
            var probe = start + Quaternion.AngleAxis(angle, Vector3.up) * toward.normalized * 0.64f;
            if (!NavMesh.SamplePosition(probe, out var hit, 0.17f, NavMesh.AllAreas) ||
                Mathf.Abs(hit.position.y - start.y) > 0.15f || (hit.position - start).sqrMagnitude < 0.22f * 0.22f ||
                BodyOverlapsObstacle(hit.position + Vector3.up * 0.015f) || House.DoorOnSegment(start, hit.position) != null ||
                NavMesh.Raycast(start, hit.position, out _, NavMesh.AllAreas) || !ClearBodySegment(start, hit.position)) continue;
            float score = (hit.position - target).sqrMagnitude;
            if (score >= best) continue;
            best = score;
            side = hit.position;
        }
        return !float.IsPositiveInfinity(best) && BuildPath(side);
    }
}
