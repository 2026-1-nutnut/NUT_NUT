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

        Owner.MoveWithGravity(Owner.MoveDirection * Owner.AirborneSpeed, deltaTime);
        if (Owner.IsGrounded && Owner.VerticalVelocity <= 0f)
        {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }
    }
}
