using UnityEngine;

public struct MoveInput
{
    public Vector2 Move; // WASD 이동벡터
    public bool SneakHeld; // 살금살금 걷기
    public bool JumpPressed; // 점프키 눌림
    public bool JumpHeld; // 점프키를 누르고 있는 중 (가변 점프 높이)
    public bool DashPressed; // 대쉬 키 눌림
}
