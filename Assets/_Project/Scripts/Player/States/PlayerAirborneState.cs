public class PlayerAirborneState : State<PlayerController>
{
    public PlayerAirborneState(PlayerController owner) : base(owner) { }
    public override string Name => "Airborne";

    public override void Tick(float deltaTime)
    {
        if (Owner.IsGrounded && Owner.VerticalVelocity <= 0f)
        {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }

        var wallJumpVelocity = Owner.WallJumpVelocity;
        if (wallJumpVelocity.sqrMagnitude > 0f)
            Owner.MoveWithGravity(wallJumpVelocity, deltaTime, applyEquipmentSpeed: false);
        else
            Owner.MoveWithGravity(Owner.MoveDirection * Owner.AirborneSpeed, deltaTime);
        if (Owner.IsGrounded && Owner.VerticalVelocity <= 0f)
        {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }
    }

    public override void Exit(State<PlayerController> next)
    {
        Owner.WallJumpVelocity = UnityEngine.Vector3.zero;
    }
}
