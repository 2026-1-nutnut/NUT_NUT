// 약탈이 끝난 사유. GameManager.EndRaid에 넘기며, GameManager는 사유만 기록한다.
// 압수·기절 손실 같은 결과 처리는 EndRaid를 부르는 쪽이 한다.
public enum RaidEndReason
{
    Extracted, // 탈출 성공
    Caught,    // 발각
    Fainted    // 기절
}
