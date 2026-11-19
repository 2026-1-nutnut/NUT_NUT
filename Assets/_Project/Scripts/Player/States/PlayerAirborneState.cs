using UnityEngine;

public class PlayerAirborneState : State<PlayerController>
{
    public PlayerAirborneState(PlayerController owner) : base(owner) { }
    public override string Name => "Airborne";

    public override void Enter(State<PlayerController> previous)
    {
        var wallJumpVelocity = Owner.WallJumpVelocity;
        if (wallJumpVelocity.sqrMagnitude > 0f)
            Owner.HorizontalVelocity = wallJumpVelocity;
        else if (previous is PlayerClimbState || previous is PlayerPushState)
            Owner.HorizontalVelocity = Vector3.zero;
    }

    public override void Tick(float deltaTime)
    {
        if (Owner.IsGrounded && Owner.VerticalVelocity <= 0f)
        {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }

        // Coyote time: walked off a ledge a moment ago and Jump is (or was just) pressed.
        if (Owner.HasBufferedJump && Owner.CanCoyoteJump)
            Owner.BeginJump();

        Owner.ApplyJumpCut();

        var wallJumpVelocity = Owner.WallJumpVelocity;
        if (wallJumpVelocity.sqrMagnitude > 0f)
        {
            Owner.MoveWithGravity(wallJumpVelocity, deltaTime, applyEquipmentSpeed: false);
        }
        else
        {
            Vector3 input = Owner.MoveDirection;
            Owner.Accelerate(input * Owner.AirborneSpeed, Owner.AirAcceleration, Owner.AirAcceleration, deltaTime);
            Vector3 facing = input.sqrMagnitude > 0.0001f ? input : Owner.HorizontalVelocity;
            Owner.MoveWithGravity(Owner.HorizontalVelocity, deltaTime, facing);
        }

        if (Owner.IsGrounded && Owner.VerticalVelocity <= 0f)
        {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }
    }

    public override void Exit(State<PlayerController> next)
    {
        Owner.WallJumpVelocity = Vector3.zero;
    }
}
