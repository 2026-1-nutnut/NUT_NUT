using UnityEngine;

public class PlayerGroundedState : State<PlayerController>
{
    private readonly PlayerPusher pusher;
    private readonly PlayerClimber climber;
    public PlayerGroundedState(PlayerController owner) : base(owner) { 
        pusher = owner.Pusher;
        climber = owner.Climber;
    }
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
        
        pusher?.ClearPushContact();
        climber?.ClearClimbContact();
        Owner.Move(Owner.MoveDirection * Owner.GroundedSpeed, deltaTime);
        if(pusher != null && pusher.TryGetPushContact(out Pushable target, out Vector3 normal)){
            Vector3 inward = new Vector3(-normal.x, 0f, -normal.z);
            Vector3 move = Owner.MoveDirection;
            if(inward.sqrMagnitude > 0.0001f && move.sqrMagnitude > 0.0001f){
                float dot = Vector3.Dot(inward.normalized, move.normalized); // 두 방향 사이 각도, 같은 방향이면 1
                float threshold = Mathf.Cos(30f * Mathf.Deg2Rad);

                bool isPushingTowardBox = dot >= threshold;
                if(isPushingTowardBox){
                    Owner.PreparePush(target, inward.normalized); // target이 어느방향으로 이동해야하는지 정보 세팅
                    Machine.ChangeState<PlayerPushState>();
                    return;
                }
            }
        }
        if(climber != null && climber.TryGetClimbContact(out ClimbableSurface climbTarget, out Vector3 climbNormal)){
            Vector3 inward = new Vector3(-climbNormal.x, 0f, -climbNormal.z);
            Vector3 move = Owner.MoveDirection;
            if(inward.sqrMagnitude > 0.0001f && move.sqrMagnitude > 0.0001f){
                float dot = Vector3.Dot(inward.normalized, move.normalized);
                float threshold = Mathf.Cos(30f * Mathf.Deg2Rad);

                bool isClimbingTowardBox = dot >= threshold;
                if(isClimbingTowardBox){
                    Owner.PrepareClimb(climbTarget, inward.normalized);
                    Machine.ChangeState<PlayerClimbState>();
                    return;
                }
            }
        }
        if (!Owner.IsGrounded)
        {
            Machine.ChangeState<PlayerAirborneState>();
            return;
        }
    }
}
