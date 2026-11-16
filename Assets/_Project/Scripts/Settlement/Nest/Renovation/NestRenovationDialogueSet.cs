using System;
using UnityEngine;

public enum RenovationSituation
{
    NotEnoughAcorns,
    NotEnoughMaterials,
    NotEnoughBoth
}

[Serializable]
public struct RenovationSituationLines
{
    public RenovationSituation situation;
    [Tooltip("여러 개면 그중 무작위 하나를 쓴다. 비어 있으면 대사를 숨긴다.")]
    public string[] lines;
}

[Serializable]
public struct RenovationSuccessLines
{
    [Tooltip("NestUpgradeIds 값. 예: storage_expand")]
    public string upgradeId;
    [Tooltip("여러 개면 그중 무작위 하나를 쓴다.")]
    public string[] lines;
}

// 개조 화면에서 병현(다람쥐)이 하는 대사. 문구는 코드가 아니라 이 에셋에 둔다.
[CreateAssetMenu(fileName = "NewRenovationDialogueSet", menuName = "NutNut/Nest/Renovation Dialogue Set")]
public class NestRenovationDialogueSet : ScriptableObject
{
    public RenovationSituationLines[] situations;
    public RenovationSuccessLines[] successLines;

    // 대사가 없으면 빈 문자열.
    public string Pick(RenovationSituation situation)
    {
        if (situations == null)
        {
            return string.Empty;
        }

        for (int i = 0; i < situations.Length; i++)
        {
            if (situations[i].situation == situation)
            {
                return PickLine(situations[i].lines);
            }
        }

        return string.Empty;
    }

    // 업그레이드 id별 구매 성공 대사. 없으면 빈 문자열.
    public string PickSuccess(string upgradeId)
    {
        if (successLines == null)
        {
            return string.Empty;
        }

        for (int i = 0; i < successLines.Length; i++)
        {
            if (successLines[i].upgradeId == upgradeId)
            {
                return PickLine(successLines[i].lines);
            }
        }

        return string.Empty;
    }

    private static string PickLine(string[] lines)
    {
        if (lines == null || lines.Length == 0)
        {
            return string.Empty;
        }

        // 대사 연출용 무작위.
        return lines[UnityEngine.Random.Range(0, lines.Length)] ?? string.Empty;
    }
}
