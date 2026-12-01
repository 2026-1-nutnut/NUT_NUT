using UnityEngine;

public class PlayerAirborneState : State<PlayerController>
{
    private const float WallReleaseDuration = 0.10f;
    private float forcedMotionLeft;

    public PlayerAirborneState(PlayerController owner) : base(owner) { }
    public override string Name => "Airborne";

    public override void Enter(State<PlayerController> previous)
    {
        var wallJumpVelocity = Owner.WallJumpVelocity;
        forcedMotionLeft = previous is PlayerClimbState || previous is PlayerDoorHangState
            ? WallReleaseDuration : float.PositiveInfinity;
        if (wallJumpVelocity.sqrMagnitude > 0f)
            Owner.HorizontalVelocity = wallJumpVelocity;
        else if (previous is PlayerClimbState || previous is PlayerPushState)
            Owner.HorizontalVelocity = Vector3.zero;
    }

    public override void Tick(float deltaTime)
    {
        if (Owner.IsGrounded && !Owner.IsOnDoorTop && Owner.VerticalVelocity <= 0f)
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
            forcedMotionLeft -= deltaTime;
            if (forcedMotionLeft <= 0f)
                Owner.WallJumpVelocity = Vector3.zero;
        }
        else
        {
            Vector3 input = Owner.MoveDirection;
            if (input.sqrMagnitude > 0.0001f)
                Owner.HorizontalVelocity = Vector3.MoveTowards(Owner.HorizontalVelocity, input * Owner.AirborneSpeed, Owner.AirAcceleration * deltaTime);
            else
                Owner.BrakeHorizontal(Owner.AirborneSpeed, Owner.AirDeceleration * deltaTime);
            Vector3 facing = input.sqrMagnitude > 0.0001f ? input : Owner.HorizontalVelocity;
            var climber = Owner.CanGrabClimb && !Owner.CurrentInput.SneakHeld ? Owner.Climber : null;
            climber?.BeginContactProbe(input);
            Owner.MoveWithGravity(Owner.HorizontalVelocity, deltaTime, facing);

            if (climber != null && climber.TryConsumeClimbContact(out var surface, out var inward) &&
                !Owner.IsGrounded)
            {
                Owner.BeginClimb(surface, inward);
                return;
            }
        }

        if (Owner.IsGrounded && !Owner.IsOnDoorTop && Owner.VerticalVelocity <= 0f)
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
