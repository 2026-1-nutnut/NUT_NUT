using UnityEngine;

[DefaultExecutionOrder(110), DisallowMultipleComponent]
public sealed class MansionDishCarry : MonoBehaviour
{
    private static readonly int PickupState = Animator.StringToHash("PickUpDishes");
    private static readonly int SetDownState = Animator.StringToHash("PutDishesDown");
    private const float ContactStart = 0.46f;
    private const float ContactEnd = 0.63f;

    [SerializeField] private NpcBrain resident;
    [SerializeField] private Animator animator;
    [SerializeField] private ActivitySpot pickup;
    [SerializeField] private ActivitySpot setDown;
    [SerializeField] private Transform leftHand;
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform plate;
    [SerializeField] private Transform counterPose;

    private Pose tablePose;
    private Collider plateCollider;
    private bool plateCollidesAtRest;
    private enum Placement { Table, Hands, Counter }
    private Placement placement;

    private void Awake()
    {
        if (resident == null || animator == null || pickup == null || setDown == null ||
            leftHand == null || rightHand == null || plate == null || counterPose == null)
        {
            enabled = false;
            return;
        }

        tablePose = new Pose(plate.position, plate.rotation);
        plateCollider = plate.GetComponent<Collider>();
        plateCollidesAtRest = plateCollider != null && plateCollider.enabled;
    }

    private void OnDisable()
    {
        if (placement != Placement.Table && plate != null) PlaceOnTable();
    }

    private void LateUpdate()
    {
        if (!resident.isActiveAndEnabled)
        {
            if (placement == Placement.Hands) PlaceOnTable();
            return;
        }

        var activity = resident.PresentationActivity;
        float blendFromTable = 1f;
        float blendToCounter = 0f;
        if (activity == pickup)
        {
            if (placement == Placement.Counter) PlaceOnTable();
            blendFromTable = ContactAmount(PickupState);
            if (placement == Placement.Table && blendFromTable > 0f)
            {
                placement = Placement.Hands;
                if (plateCollider != null) plateCollider.enabled = false;
            }
        }
        else if (placement == Placement.Hands)
        {
            if (activity == setDown)
            {
                blendToCounter = ContactAmount(SetDownState);
                if (blendToCounter >= 1f) PlaceOnCounter();
            }
            else if (!resident.IsFollowingUp(setDown))
                PlaceOnTable();
        }

        if (placement == Placement.Hands)
        {
            Vector3 center = (leftHand.position + rightHand.position) * 0.5f;
            Vector3 heldPosition = center + resident.transform.forward * 0.12f - Vector3.up * 0.035f;
            var position = Vector3.Lerp(tablePose.position, heldPosition, blendFromTable);
            var rotation = Quaternion.Slerp(tablePose.rotation, resident.transform.rotation, blendFromTable);
            plate.SetPositionAndRotation(Vector3.Lerp(position, counterPose.position, blendToCounter),
                Quaternion.Slerp(rotation, counterPose.rotation, blendToCounter));
        }
    }

    private float ContactAmount(int state)
    {
        var info = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        return info.shortNameHash == state
            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ContactStart, ContactEnd, info.normalizedTime))
            : 0f;
    }

    private void PlaceOnTable()
    {
        placement = Placement.Table;
        plate.SetPositionAndRotation(tablePose.position, tablePose.rotation);
        if (plateCollider != null) plateCollider.enabled = plateCollidesAtRest;
    }

    private void PlaceOnCounter()
    {
        placement = Placement.Counter;
        plate.SetPositionAndRotation(counterPose.position, counterPose.rotation);
        if (plateCollider != null) plateCollider.enabled = plateCollidesAtRest;
    }
}
