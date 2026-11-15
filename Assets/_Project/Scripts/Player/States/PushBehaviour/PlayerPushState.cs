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

        if (target == null) // groundedState랑 같은 조건 검사. 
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
            float allowedDistance = target.Move(pushDirection, deltaTime);
            if (deltaTime > 0f) // 0이 분모로 들어가지않도록
            {
                float allowedSpeed = allowedDistance / deltaTime;
                Owner.Move(pushDirection * allowedSpeed, deltaTime, applyEquipmentSpeed: false);
            }
        } else {
            Machine.ChangeState<PlayerGroundedState>();
            return;
        }
    }
    public override void Exit(State<PlayerController> next){
        if(target != null) target.ResetSpeed();
    }
}
