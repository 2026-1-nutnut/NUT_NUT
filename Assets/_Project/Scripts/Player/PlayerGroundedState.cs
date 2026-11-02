public class PlayerGroundedState : State<PlayerController>
{
    public PlayerGroundedState(PlayerController owner) : base(owner) { }
    public override string Name => "Grounded";

    public override void Enter(State<PlayerController> previous)
    {
        Owner.VerticalVelocity = Owner.GroundStickVelocity;
    }

    public override void Tick(float deltaTime)
    {
        Owner.AirborneSpeed = Owner.GroundedSpeed;
        if (!Owner.IsGrounded)
        {
            Machine.ChangeState<PlayerAirborneState>();
            return;
        }

        if (Owner.CurrentInput.JumpPressed)
        {
            Owner.BeginJump();
            Machine.ChangeState<PlayerAirborneState>();
            return;
        }

        if (Owner.CurrentInput.DashPressed && Owner.CanDash)
        {
            Machine.ChangeState<PlayerDashState>();
            return;
        }

        Owner.VerticalVelocity = Owner.GroundStickVelocity;
        Owner.Move(Owner.MoveDirection * Owner.GroundedSpeed, deltaTime);
        if (!Owner.IsGrounded)
        {
            Machine.ChangeState<PlayerAirborneState>();
            return;
        }
    }
}
