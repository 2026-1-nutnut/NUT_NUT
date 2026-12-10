using System;
using UnityEngine;
using UnityEngine.InputSystem;

// 플레이어(캡슐)에 붙인다. XZ 평면에서 가장 가까운 상호작용 지점을 고른다.
// 지점에 verticalRange가 있으면 발 높이가 그 범위 안일 때만 후보가 된다.
// 물리 트리거 이벤트에 의존하지 않고 transform 위치만 쓴다(나중에 플레이어를 교체해도 그대로 쓸 수 있다).
public class TownInteractor : MonoBehaviour
{
    [SerializeField] private PlayerInteractor itemPickup;
    private TownInteractable current;
    private InventoryToggle inventoryToggle;

    public TownInteractable Current => current;

    public event Action<TownInteractable> OnCurrentChanged;

    private void Start() => inventoryToggle = FindFirstObjectByType<InventoryToggle>();

    private void Update()
    {
        bool locked = TownInputLock.IsLocked || SettingsController.IsOpen ||
            (inventoryToggle != null && inventoryToggle.IsVisible);
        float stationDistance = 0f;
        TownInteractable station = locked ? null : FindNearest(out stationDistance);
        bool pickupSelected = itemPickup != null && itemPickup.SelectNearbyPickup(stationDistance);
        SetCurrent(pickupSelected ? null : station);

        if (locked) return;

        if (KeyboardBindings.Pressed(KeyboardAction.Interact) && !KeyboardBindings.Pressed(KeyboardAction.Inventory) &&
            Keyboard.current?.escapeKey.wasPressedThisFrame != true)
        {
            if (pickupSelected) itemPickup.StartSelectedPickup();
            else current?.Interact();
        }
    }

    private void OnDisable()
    {
        if (itemPickup != null) itemPickup.SelectNearbyPickup(0f);
        SetCurrent(null);
    }

    private TownInteractable FindNearest(out float bestSqr)
    {
        Vector3 origin = transform.position;
        // 높이는 발 기준으로 비교한다(CharacterController가 없으면 transform 높이).
        CharacterController controller = GetComponent<CharacterController>();
        float feetY = controller != null && controller.enabled ? controller.bounds.min.y : origin.y;
        TownInteractable best = null;
        bestSqr = float.PositiveInfinity;

        var all = TownInteractable.All;
        for (int i = 0; i < all.Count; i++)
        {
            TownInteractable candidate = all[i];
            if (candidate == null)
            {
                continue;
            }

            float verticalRange = candidate.VerticalRange;
            bool heightOk = verticalRange <= 0f || Mathf.Abs(feetY - candidate.transform.position.y) <= verticalRange;

            float sqr = candidate.HorizontalDistanceSquared(origin);
            float radius = candidate.Radius;
            if (!heightOk || sqr > radius * radius) continue;
            // Point actions such as picking up an acorn take precedence within a trunk's reach.
            if (best == null || (candidate.UsesFootprint == best.UsesFootprint
                ? sqr < bestSqr : !candidate.UsesFootprint))
            {
                best = candidate;
                bestSqr = sqr;
            }
        }

        return best;
    }

    private void SetCurrent(TownInteractable next)
    {
        if (next == current)
        {
            return;
        }

        current = next;
        OnCurrentChanged?.Invoke(current);
    }
}
