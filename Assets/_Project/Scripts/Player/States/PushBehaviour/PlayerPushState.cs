using UnityEngine;

public class PlayerPushState : State<PlayerController>
{
    private Pushable target;
    private Vector3 pushDirection;
    private float blockedTime;

    public PlayerPushState(PlayerController owner) : base(owner) { }
    public override string Name => "Push";
    internal bool IsBlocked => blockedTime >= 0.15f;

    internal void SetTarget(Pushable target, Vector3 direction)
    {
        this.target = target;
        pushDirection = direction;
    }

    public override void Enter(State<PlayerController> previous)
    {
        Owner.VerticalVelocity = Owner.GroundStickVelocity;
        Owner.HorizontalVelocity = Vector3.zero;
        blockedTime = 0f;
    }

    public override void Tick(float deltaTime)
    {
        if (!Owner.IsGrounded)
        {
            Machine.ChangeState<PlayerAirborneState>();
            return;
        }

        Owner.MarkGrounded();
        if (Owner.HasBufferedJump)
        {
            Machine.ChangeState<PlayerGroundedState>();
            Machine.Current.Tick(deltaTime);
            return;
        }

        if (!Owner.TryGetHeldPush(out var heldTarget, out _) || heldTarget != target ||
            !PlayerPusher.IsPressingToward(Owner.MoveDirection, pushDirection) ||
            Owner.Pusher == null || !Owner.Pusher.CanReach(target, pushDirection))
        {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }

        if (deltaTime <= 0f)
            return;

        float allowedDistance = target.Move(pushDirection, deltaTime);
        blockedTime = allowedDistance > 0.0001f ? 0f : blockedTime + deltaTime;
        Owner.Move(pushDirection * (allowedDistance / deltaTime), deltaTime, pushDirection, applyEquipmentSpeed: false);
    }

    public override void Exit(State<PlayerController> next)
    {
        if (target != null)
            target.ResetSpeed();
        target = null;
    }
}
