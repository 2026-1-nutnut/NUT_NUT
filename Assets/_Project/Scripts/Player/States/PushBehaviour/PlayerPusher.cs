using UnityEngine;

public class PlayerPusher : MonoBehaviour
{
    private Pushable contactedPushable;
    private Vector3 contactNormal;


    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Pushable target = hit.collider.GetComponentInParent<Pushable>(); // 부모나 오브젝트에서 해당 컴포넌트를 찾음

        if (target == null) return;

        contactedPushable = target;
        contactNormal = hit.normal; // 부딪힌 pushable 오브젝트의 면이 가리키는 방향. 플레이어의 이동방향이 이 방향과 반대어야 push 가능
    }

    public bool TryGetPushContact(out Pushable target, out Vector3 normal){ // 함수 안에서 대입한 값을 호출한 쪽으로 전달
        target = contactedPushable;
        normal = contactNormal;

        return target != null;
    }

    public void ClearPushContact(){
        contactedPushable = null;
        contactNormal = Vector3.zero;
    }
}
