using UnityEngine;

public enum RaidDifficulty
{
    Easy,   // 쉬움
    Normal, // 보통
    Hard,   // 어려움
    VeryHard // 매우 어려움
}

public enum RaidProfit
{
    Low,    // 낮음
    Normal, // 보통
    High    // 높음
}

// 약탈 구역 하나. 이정표(RaidSignpostController)가 목록으로 받는다.
// 난이도·수익은 이 단계에서 표시만 하고 실제 효과는 없다.
[CreateAssetMenu(fileName = "RaidZone_New", menuName = "NutNut/Signpost/Raid Zone")]
public class RaidZoneData : ScriptableObject
{
    [Tooltip("약탈 씬에 넘길 구역 id. 예: house_01")]
    public string id;
    public string displayName;
    public RaidDifficulty difficulty;
    public RaidProfit profit;
    [Tooltip("해금된 구역만 이름·난이도·수익을 보여주고 선택할 수 있다.")]
    public bool unlocked;

    public string DifficultyLabel => GetDifficultyLabel(difficulty);

    public string ProfitLabel => GetProfitLabel(profit);

    public static string GetDifficultyLabel(RaidDifficulty value)
    {
        switch (value)
        {
            case RaidDifficulty.Easy: return "쉬움";
            case RaidDifficulty.Normal: return "보통";
            case RaidDifficulty.Hard: return "어려움";
            case RaidDifficulty.VeryHard: return "매우 어려움";
            default: return value.ToString();
        }
    }

    public static string GetProfitLabel(RaidProfit value)
    {
        switch (value)
        {
            case RaidProfit.Low: return "낮음";
            case RaidProfit.Normal: return "보통";
            case RaidProfit.High: return "높음";
            default: return value.ToString();
        }
    }
}
