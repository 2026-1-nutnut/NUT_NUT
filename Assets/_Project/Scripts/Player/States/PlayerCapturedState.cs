public sealed class PlayerCapturedState : State<PlayerController>
{
    public PlayerCapturedState(PlayerController owner) : base(owner) { }
    public override string Name => "Captured";

    public override void Enter(State<PlayerController> previous)
    {
        Owner.VerticalVelocity = 0f;
        Owner.HorizontalVelocity = UnityEngine.Vector3.zero;
        Owner.WallJumpVelocity = UnityEngine.Vector3.zero;
    }

    public override void Tick(float deltaTime) { }
}
