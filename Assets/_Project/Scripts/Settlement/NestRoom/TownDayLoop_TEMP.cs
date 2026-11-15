using UnityEngine;

// TEMP: 취침(NestSleepController.OnSleepRequested)을 받아 상점 Day를 하루 넘긴다.
// 통합 단계에서 SM이 GameManager의 단계 흐름(취침 → 아침)으로 대체하면 이 컴포넌트와 연결을 지운다.
public class TownDayLoop_TEMP : MonoBehaviour
{
    [SerializeField] private NestSleepController sleep;
    [Tooltip("같은 씬의 ShopLogic(SettlementShop).")]
    [SerializeField] private SettlementShop shop;

    private void OnEnable()
    {
        if (sleep != null)
        {
            sleep.OnSleepRequested += HandleSleepRequested;
        }
    }

    private void OnDisable()
    {
        if (sleep != null)
        {
            sleep.OnSleepRequested -= HandleSleepRequested;
        }
    }

    private void HandleSleepRequested()
    {
        if (shop == null)
        {
            Debug.LogWarning("[TownDayLoop_TEMP] SettlementShop이 연결되지 않았습니다.", this);
            return;
        }

        int before = shop.Day;
        shop.SetDay(before + 1);
        Debug.Log($"[TownDayLoop_TEMP] Day {before} → {shop.Day}", this);
    }
}
