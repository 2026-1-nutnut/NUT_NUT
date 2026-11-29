using UnityEngine;

public partial class PlayerController
{
    internal const float DoorGripDuration = 3f;
    internal const float DoorGripMaxBodyHeight = 1.8f;
    private const float DoorGripRecoveryTime = 1f;
    private const float DoorGripWarningTime = 0.65f;

    private float doorGripRemaining = DoorGripDuration;
    private float doorGroundedTime;
    private RaidDoor activeGripDoor;
    private float doorFloorY;
    internal bool IsOnDoorTop { get; private set; }
    internal float DoorGripRemaining => doorGripRemaining;
    internal float DoorGripWarning => activeGripDoor != null
        ? Mathf.Clamp01(1f - doorGripRemaining / DoorGripWarningTime) : 0f;

    internal bool CanStartDoorGrip(RaidDoor door) => door != null && door.isActiveAndEnabled &&
        doorGripRemaining > 0f && character.bounds.center.y <= DoorFloorY(door) + DoorGripMaxBodyHeight + 0.02f;

    internal void StartDoorGrip(RaidDoor door)
    {
        activeGripDoor = door;
        doorFloorY = DoorFloorY(door);
        doorGroundedTime = 0f;
    }

    internal void EndDoorGrip() => activeGripDoor = null;

    internal bool TickDoorGrip(float deltaTime)
    {
        doorGripRemaining = Mathf.Max(0f, doorGripRemaining - deltaTime);
        return doorGripRemaining > 0f && activeGripDoor != null &&
               character.bounds.center.y <= doorFloorY + DoorGripMaxBodyHeight + 0.02f;
    }

    internal float DoorGripCeiling => doorFloorY + DoorGripMaxBodyHeight - CapsuleHeight * 0.5f;

    private void UpdateDoorGripRecovery(float deltaTime)
    {
        IsOnDoorTop = false;
        var feet = FeetPosition;
        if (Physics.Raycast(feet + Vector3.up * 0.03f, Vector3.down, out var hit, 0.09f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.75f &&
            TryDoorRoof(hit, out var roof))
        {
            IsOnDoorTop = true;
            // A jump from adjacent furniture must not turn the thin leaf into
            // a permanent perch or a place to refill the grip budget.
            if (Machine.Current is PlayerGroundedState || Machine.Current is PlayerAirborneState)
            {
                var outward = roof.GetHandleOutward(Vector3.Dot(feet - roof.Leaf.bounds.center, roof.transform.forward) >= 0f);
                if (Machine.Current is PlayerGroundedState) LeaveClimb(outward * 0.7f, 0f);
                else WallJumpVelocity = outward * 0.7f;
            }
        }
        if (activeGripDoor == null && !IsOnDoorTop && Machine.Current is PlayerGroundedState && IsGrounded)
        {
            doorGroundedTime += deltaTime;
            if (doorGroundedTime >= DoorGripRecoveryTime) doorGripRemaining = DoorGripDuration;
        }
        else doorGroundedTime = 0f;
    }

    private static bool TryDoorRoof(RaycastHit hit, out RaidDoor door)
    {
        door = hit.collider.GetComponentInParent<RaidDoor>();
        if (door != null) return true;
        // Door-set meshes include the header just above the movable leaf. Its
        // collider must not provide a second perch above the height limit.
        door = hit.collider.GetComponentInChildren<RaidDoor>();
        return door != null && Mathf.Abs(hit.point.y - door.Leaf.bounds.max.y) <= 0.15f;
    }

    private static float DoorFloorY(RaidDoor door)
    {
        // Use the authored closed pose, including on an opening garage shutter.
        // Its moving lower edge is not the floor of the room.
        door.GetClosedPose(out var position, out var rotation, out var scale);
        var matrix = (door.transform.parent != null ? door.transform.parent.localToWorldMatrix : Matrix4x4.identity) *
                     Matrix4x4.TRS(position, rotation, scale);
        var box = door.Leaf;
        var center = matrix.MultiplyPoint3x4(box.center);
        var half = box.size * 0.5f;
        float extentY = Mathf.Abs(matrix.MultiplyVector(Vector3.right * half.x).y) +
                        Mathf.Abs(matrix.MultiplyVector(Vector3.up * half.y).y) +
                        Mathf.Abs(matrix.MultiplyVector(Vector3.forward * half.z).y);
        return center.y - extentY;
    }
}
