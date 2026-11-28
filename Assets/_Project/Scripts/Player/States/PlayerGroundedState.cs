using UnityEngine;

public class PlayerGroundedState : State<PlayerController>
{
    public PlayerGroundedState(PlayerController owner) : base(owner) { }
    public override string Name => "Grounded";
    

    public override void Enter(State<PlayerController> previous)
    {
        if (previous is PlayerAirborneState) Owner.PlayLandingIfNeeded();
        Owner.VerticalVelocity = Owner.GroundStickVelocity;
        // Push and climb drive their own motion; start from rest when handing back to free movement.
        if (previous is PlayerPushState || previous is PlayerClimbState)
            Owner.HorizontalVelocity = Vector3.zero;
    }

    public override void Tick(float deltaTime)
    {
        Owner.AirborneSpeed = Owner.GroundedSpeed;
        if (!Owner.IsGrounded)
        {
            Machine.ChangeState<PlayerAirborneState>();
            Machine.Current.Tick(deltaTime);
            return;
        }

        Owner.MarkGrounded();
        // HasBufferedJump covers both a press this frame and one made just before landing.
        if (Owner.HasBufferedJump)
        {
            Owner.BeginJump();
            Machine.ChangeState<PlayerAirborneState>();
            // This tick has not moved the controller yet, so the jump takes off immediately.
            Machine.Current.Tick(deltaTime);
            return;
        }

        Vector3 input = Owner.MoveDirection;
        if (Owner.Pusher != null && Owner.TryGetHeldPush(out var pushTarget, out var pushDirection) &&
            PlayerPusher.IsPressingToward(input, pushDirection))
        {
            if (Owner.Pusher.CanReach(pushTarget, pushDirection))
            {
                Owner.BeginPush(pushTarget, pushDirection);
                return;
            }
        }

        Owner.VerticalVelocity = Owner.GroundStickVelocity;
        Owner.SteerOnGround(input, deltaTime);
        // Face the input while braking or reversing; otherwise face the way we are moving.
        Vector3 facing = input.sqrMagnitude > 0.0001f ? input : Owner.HorizontalVelocity;
        Owner.Move(Owner.HorizontalVelocity, deltaTime, facing);
        if (!Owner.IsGrounded)
            Machine.ChangeState<PlayerAirborneState>();
    }
}
