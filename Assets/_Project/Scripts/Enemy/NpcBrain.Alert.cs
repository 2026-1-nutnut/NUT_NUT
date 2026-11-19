using System;
using UnityEngine;

// Hooks for later steps. Nothing here changes how he behaves yet.
//  - Alert level (W3-6 computes it): the house's alert stage. W3-6 calls SetAlertLevel; anything can read
//    AlertLevel or listen to OnAlertLevelChanged.
//  - Caught (W3-9 acts on it): raised once each time he gets hold of the squirrel. W3-9 listens to
//    NpcBrain.SquirrelCaught (static, so it needs no scene reference) and calls GameManager.EndRaid(Caught)
//    and does the confiscation. This class does neither.
public enum NpcAlertLevel
{
    Quiet = 1,     // 조용함
    Stirring = 2,  // 뒤척임
    Awake = 3,     // 깨어남
    Searching = 4, // 수색
}

public readonly struct NpcCaughtEvent
{
    public readonly NpcBrain Npc;
    public readonly GameObject Squirrel;
    public readonly float Time;            // UnityEngine.Time.time when caught
    public readonly NpcAlertLevel AlertLevel;
    public readonly Vector3 Position;

    public NpcCaughtEvent(NpcBrain npc, GameObject squirrel, float time, NpcAlertLevel alertLevel, Vector3 position)
    {
        Npc = npc; Squirrel = squirrel; Time = time; AlertLevel = alertLevel; Position = position;
    }
}

public sealed partial class NpcBrain
{
    [Header("Alert (set by W3-6)")]
    [SerializeField] private NpcAlertLevel alertLevel = NpcAlertLevel.Quiet;

    public NpcAlertLevel AlertLevel => alertLevel;
    public event Action<NpcBrain, NpcAlertLevel> OnAlertLevelChanged;

    // Raised for every resident in the scene; W3-9 subscribes here.
    public static event Action<NpcCaughtEvent> SquirrelCaught;
    public event Action<NpcCaughtEvent> OnCaughtSquirrel;
    public int CatchCount { get; private set; }

    public void SetAlertLevel(NpcAlertLevel level)
    {
        if (level == alertLevel) return;
        alertLevel = level;
        OnAlertLevelChanged?.Invoke(this, level);
    }

    private void RaiseCaught()
    {
        CatchCount++;
        var e = new NpcCaughtEvent(this, squirrel != null ? squirrel.gameObject : null, Time.time, alertLevel,
            SquirrelPosition);
        Note($"caught the squirrel (alert {alertLevel})");
        OnCaughtSquirrel?.Invoke(e);
        SquirrelCaught?.Invoke(e);
    }
}
