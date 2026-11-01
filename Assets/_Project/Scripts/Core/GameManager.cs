using System;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public const string DefaultRaidSceneName = "02_HouseRaid";
    public const string DefaultSettlementSceneName = "03_Settlement";

    [SerializeField, Min(1)] private int currentDay = 1;
    [SerializeField] private DayPhase currentPhase = DayPhase.NightRaid;
    [SerializeField] private string raidSceneName = DefaultRaidSceneName;
    [SerializeField] private string settlementSceneName = DefaultSettlementSceneName;

    public int CurrentDay => currentDay;
    public DayPhase CurrentPhase => currentPhase;

    public event Action<DayPhase> OnPhaseChanged;
    public event Action<int> OnDayChanged;

    // The integration owner connects scene loading here. This skeleton never loads scenes.
    public event Action<string> OnSceneTransitionRequested;

    private void Start()
    {
        currentDay = Mathf.Max(1, currentDay);
        EnterCurrentPhase();
    }

    [ContextMenu("Advance Phase")]
    public void AdvancePhase()
    {
        switch (currentPhase)
        {
            case DayPhase.MorningNest:
                // TODO: Morning nest gameplay in a later milestone.
                currentPhase = DayPhase.NightRaid;
                break;
            case DayPhase.NightRaid:
                currentPhase = DayPhase.EveningSort;
                break;
            case DayPhase.EveningSort:
            case DayPhase.Sleep:
                // TODO: Route through Sleep and MorningNest when their gameplay is ready.
                currentPhase = DayPhase.NightRaid;
                currentDay++;
                Debug.Log($"[GameManager] Day changed: {currentDay}", this);
                OnDayChanged?.Invoke(currentDay);
                break;
            default:
                throw new InvalidOperationException($"Unknown day phase: {currentPhase}");
        }

        EnterCurrentPhase();
    }

    private void EnterCurrentPhase()
    {
        Debug.Log($"[GameManager] Day {currentDay}, Phase: {currentPhase}", this);
        OnPhaseChanged?.Invoke(currentPhase);

        switch (currentPhase)
        {
            case DayPhase.NightRaid:
                RequestSceneTransition(raidSceneName);
                break;
            case DayPhase.EveningSort:
                RequestSceneTransition(settlementSceneName);
                break;
            case DayPhase.MorningNest:
                // TODO: Morning nest entry hook.
                break;
            case DayPhase.Sleep:
                // TODO: Sleep entry hook.
                break;
        }
    }

    protected virtual void RequestSceneTransition(string sceneName)
    {
        Debug.Log($"[GameManager] Scene transition requested: {sceneName} (hook only)", this);
        OnSceneTransitionRequested?.Invoke(sceneName);
    }
}
