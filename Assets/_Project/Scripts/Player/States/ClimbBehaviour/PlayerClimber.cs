using UnityEngine;

[DisallowMultipleComponent]
public class PlayerClimber : MonoBehaviour
{
    private const float MinimumAlignment = 0.8660254f; // cos(30 degrees)

    private ClimbableSurface contactClimbSurface;
    private Vector3 contactInward;
    private Vector3 approach;
    private float bestAlignment;

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (approach == Vector3.zero || Mathf.Abs(hit.normal.y) > 0.2f)
            return;

        Vector3 inward = Vector3.ProjectOnPlane(-hit.normal, Vector3.up).normalized;
        float alignment = Vector3.Dot(approach, inward);
        if (alignment < MinimumAlignment || alignment <= bestAlignment)
            return;

        ClimbableSurface target = hit.collider.GetComponentInParent<ClimbableSurface>();
        if (target == null || !target.isActiveAndEnabled || hit.collider != target.BoxCollider)
            return;

        contactClimbSurface = target;
        contactInward = inward;
        bestAlignment = alignment;
    }

    internal void BeginContactProbe(Vector3 input)
    {
        ClearClimbContact();
        if (isActiveAndEnabled)
            approach = input.normalized;
    }

    internal bool TryConsumeClimbContact(out ClimbableSurface target, out Vector3 inward)
    {
        target = contactClimbSurface;
        inward = contactInward;
        ClearClimbContact();
        return target != null;
    }

    internal void ClearClimbContact()
    {
        contactClimbSurface = null;
        contactInward = Vector3.zero;
        approach = Vector3.zero;
        bestAlignment = 0f;
    }
}
