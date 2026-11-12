using UnityEngine;

public class PlayerPushState : State<PlayerController>
{
    private Pushable target;
    private Vector3 pushDirection;

    public PlayerPushState(PlayerController owner) : base(owner) { }
    public override string Name => "Push";

    internal void SetTarget(Pushable target, Vector3 direction){
        this.target = target;
        pushDirection = direction;
    }

    public override void Enter(State<PlayerController> previous){
        Owner.VerticalVelocity = Owner.GroundStickVelocity;
    }

    public override void Tick(float deltaTime){
        if (!Owner.IsGrounded)
        {
            Machine.ChangeState<PlayerAirborneState>();
            return;
        }

        if (target == null)
        {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }
        Vector3 move = Owner.MoveDirection;
        float threshold = Mathf.Cos(30f * Mathf.Deg2Rad);

        bool keepPushing =
            move.sqrMagnitude > 0.0001f &&
            Vector3.Dot(move.normalized, pushDirection) >= threshold;

        if(keepPushing){
            target.Move(pushDirection,deltaTime);
            Owner.Move(pushDirection*target.CurrentSpeed, deltaTime);
        } else {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }
    }
    public override void Exit(State<PlayerController> next){
        if(target != null) target.ResetSpeed();
    }
}
