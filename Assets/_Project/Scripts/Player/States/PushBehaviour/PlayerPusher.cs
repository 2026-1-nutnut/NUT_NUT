using UnityEngine;

public class PlayerPusher : MonoBehaviour
{
    private const float Reach = 0.18f;
    private const float MinimumAlignment = 0.8660254f; // cos(30 degrees)

    private readonly RaycastHit[] hits = new RaycastHit[12];
    private CharacterController character;

    private void Awake() => character = GetComponent<CharacterController>();

    internal bool TrySelectTarget(Vector3 facing, out Pushable target, out Vector3 direction, out Vector3 contact)
    {
        target = null;
        direction = Vector3.zero;
        contact = Vector3.zero;
        if (!TryGetFrontHit(facing, out var hit) || Mathf.Abs(hit.normal.y) > 0.25f)
            return false;

        Vector3 inward = Vector3.ProjectOnPlane(-hit.normal, Vector3.up).normalized;
        var candidate = hit.collider.GetComponentInParent<Pushable>();
        if (candidate == null || !candidate.CanPush || !IsPressingToward(facing, inward))
            return false;

        target = candidate;
        direction = inward;
        contact = hit.point;
        return true;
    }

    internal bool CanReach(Pushable target, Vector3 direction) =>
        TryGetFrontHit(direction, out var hit) && hit.collider.GetComponentInParent<Pushable>() == target;

    internal static bool IsPressingToward(Vector3 input, Vector3 direction) =>
        input.sqrMagnitude > 0.0001f && Vector3.Dot(input.normalized, direction) >= MinimumAlignment;

    private bool TryGetFrontHit(Vector3 direction, out RaycastHit nearest)
    {
        nearest = default;
        if (!isActiveAndEnabled || character == null || !character.enabled)
            return false;

        var bounds = character.bounds;
        float capsuleRadius = Mathf.Min(bounds.extents.x, bounds.extents.z);
        float inset = Mathf.Min(0.03f, capsuleRadius * 0.25f);
        var halfSegment = Vector3.up * Mathf.Max(0f, bounds.extents.y - capsuleRadius);
        int count = Physics.CapsuleCastNonAlloc(bounds.center - halfSegment, bounds.center + halfSegment,
            capsuleRadius - inset, direction, hits, Reach + inset, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        if (count == hits.Length)
            return false;

        float minDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.distance >= minDistance)
                continue;
            nearest = hit;
            minDistance = hit.distance;
        }
        return nearest.collider != null;
    }
}
