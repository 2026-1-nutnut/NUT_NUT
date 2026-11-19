using UnityEngine;

public class PlayerDashState : State<PlayerController>
{
    private Vector3 direction;
    private float elapsed;

    public PlayerDashState(PlayerController owner) : base(owner) { }
    public override string Name => "Dash";

    public override void Enter(State<PlayerController> previous)
    {
        direction = Owner.MoveDirection;
        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector3.ProjectOnPlane(Owner.transform.forward, Vector3.up);
        direction.Normalize();
        elapsed = 0f;
        Owner.BeginDash();
    }

    public override void Tick(float deltaTime)
    {
        float step = Mathf.Min(deltaTime, Mathf.Max(0f, Owner.DashDuration - elapsed));
        if (Owner.IsGrounded)
        {
            Owner.VerticalVelocity = Owner.GroundStickVelocity;
            Owner.Move(direction * Owner.DashSpeed, step);
        }
        else
        {
            Owner.MoveWithGravity(direction * Owner.DashSpeed, step);
        }

        elapsed += deltaTime;
        if (elapsed >= Owner.DashDuration)
        {
            // Carry the dash speed out; Grounded/Airborne then brake it down to the input speed.
            Owner.HorizontalVelocity = direction * Owner.DashSpeed;
            if (Owner.IsGrounded)
                Machine.ChangeState<PlayerGroundedState>();
            else
                Machine.ChangeState<PlayerAirborneState>();
            return;
        }
    }
}
