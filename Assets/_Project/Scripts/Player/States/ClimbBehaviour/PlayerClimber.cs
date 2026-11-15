using UnityEngine;

[DisallowMultipleComponent]
public class PlayerClimber : MonoBehaviour
{
    private ClimbableSurface contactClimbSurface;
    private Vector3 contactNormal;


    private void OnControllerColliderHit(ControllerColliderHit hit){
        ClimbableSurface target = hit.collider.GetComponentInParent<ClimbableSurface>();
        if (target == null || !target.isActiveAndEnabled || hit.collider != target.BoxCollider ||
            Mathf.Abs(hit.normal.y) > 0.2f)
            return;
        contactClimbSurface = target;
        contactNormal = hit.normal;
    }

    public bool TryGetClimbContact(out ClimbableSurface target, out Vector3 normal){
        target = contactClimbSurface;
        normal = contactNormal;
        return target != null;
    }

    public void ClearClimbContact(){
        contactClimbSurface = null;
        contactNormal = Vector3.zero;
    }
}
