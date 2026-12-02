using UnityEngine;

public sealed class PlayerDoorHangState : State<PlayerController>
{
    private const float GripSpeed = 9f;
    private const float GripClearance = 0.025f;
    private const float GripHeightRatio = 0.8f;
    private const float MaximumGripError = 0.42f;

    private RaidDoor door;
    private bool positiveSide;
    private Vector3 outward;

    public PlayerDoorHangState(PlayerController owner) : base(owner) { }

    public override string Name => "DoorHang";

    internal void SetHandle(RaidDoor target, bool fromPositiveSide)
    {
        door = target;
        positiveSide = fromPositiveSide;
        outward = door.GetHandleOutward(positiveSide);
    }

    internal bool TryGetGripPosition(out Vector3 position)
    {
        position = door != null ? door.GetHandlePosition(positiveSide) : default;
        return door != null;
    }

    public override void Enter(State<PlayerController> previous)
    {
        Owner.StartDoorGrip(door);
        Owner.VerticalVelocity = 0f;
        Owner.HorizontalVelocity = Vector3.zero;
        Owner.WallJumpVelocity = Vector3.zero;
    }

    public override void Tick(float deltaTime)
    {
        if (door == null || !door.isActiveAndEnabled || !Owner.TickDoorGrip(deltaTime))
        {
            Owner.DropFromDoor(outward);
            return;
        }

        outward = door.GetHandleOutward(positiveSide);
        if (Owner.CurrentInput.JumpPressed)
        {
            Owner.DropFromDoor(outward);
            return;
        }

        Vector3 targetFeet = door.GetHandlePosition(positiveSide)
            + outward * (Owner.CapsuleRadius + GripClearance)
            - Vector3.up * (Owner.CapsuleHeight * GripHeightRatio);
        if (targetFeet.y > Owner.DoorGripCeiling)
        {
            Owner.DropFromDoor(outward);
            return;
        }
        Owner.FaceClimbWall(-outward, deltaTime);
        Owner.MoveForClimb(Vector3.ClampMagnitude(targetFeet - Owner.FeetPosition, GripSpeed * deltaTime));
        if ((targetFeet - Owner.FeetPosition).sqrMagnitude > MaximumGripError * MaximumGripError)
            Owner.DropFromDoor(outward);
    }

    public override void Exit(State<PlayerController> next)
    {
        Owner.EndDoorGrip();
        door = null;
    }
}
