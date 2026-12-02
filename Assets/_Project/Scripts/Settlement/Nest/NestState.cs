using System;
using System.Collections.Generic;

// 업그레이드 id 별 현재 레벨. 레벨 변경은 NestUpgradeService 만 한다.
public class NestState
{
    private readonly Dictionary<string, int> levels = new Dictionary<string, int>();

    public event Action<string, int> OnUpgradeLevelChanged;
    internal IReadOnlyDictionary<string, int> Levels => levels;

    public int GetLevel(string id)
    {
        if (string.IsNullOrEmpty(id))
            return 0;
        return levels.TryGetValue(id, out int level) ? level : 0;
    }

    internal void SetLevel(string id, int level)
    {
        if (string.IsNullOrEmpty(id) || GetLevel(id) == level)
            return;
        levels[id] = level;
        OnUpgradeLevelChanged?.Invoke(id, level);
    }
}
