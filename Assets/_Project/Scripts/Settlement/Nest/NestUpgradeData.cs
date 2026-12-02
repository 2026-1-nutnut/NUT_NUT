using System;
using System.Collections.Generic;
using UnityEngine;

// 둥지 업그레이드 한 종류의 정의(단계별 비용과 효과값).
[CreateAssetMenu(fileName = "NewNestUpgrade", menuName = "NutNut/Nest Upgrade")]
public class NestUpgradeData : ScriptableObject
{
    [Serializable]
    public class MaterialCost
    {
        public ItemData item;
        [Min(1)] public int count = 1;
    }

    [Serializable]
    public class Level
    {
        [Min(0)] public int acornCost;
        public List<MaterialCost> materials = new List<MaterialCost>();
        // 이 단계에 도달했을 때의 누적 효과값.
        public float effectValue;
    }

    public string id;
    public string displayName;
    [TextArea] public string description;
    public Sprite icon;
    [Min(1)] public int maxLevel = 1;
    // levels[i] 는 레벨 i 에서 i+1 로 올리는 비용과 i+1 단계의 효과값.
    public List<Level> levels = new List<Level>();

    // level 단계(1..maxLevel)의 비용. 범위를 벗어나면 null.
    public Level GetLevelCost(int level)
    {
        int index = level - 1;
        if (levels == null || index < 0 || index >= levels.Count)
            return null;
        return levels[index];
    }

    // level 단계에 도달했을 때의 누적 효과값. 0 단계는 0.
    public float GetEffect(int level)
    {
        if (level <= 0)
            return 0f;
        Level data = GetLevelCost(Mathf.Min(level, maxLevel));
        return data != null ? data.effectValue : 0f;
    }

    private void OnValidate()
    {
        maxLevel = Mathf.Max(1, maxLevel);
    }
}
