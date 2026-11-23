using System;
using UnityEngine;
using UnityEngine.InputSystem;

// 플레이어(캡슐)에 붙인다. XZ 평면에서 가장 가까운 상호작용 지점을 고르고 E를 누르면 Interact()를 호출한다.
// 지점에 verticalRange가 있으면 발 높이가 그 범위 안일 때만 후보가 된다.
// 물리 트리거 이벤트에 의존하지 않고 transform 위치만 쓴다(나중에 플레이어를 교체해도 그대로 쓸 수 있다).
public class TownInteractor : MonoBehaviour
{
    private TownInteractable current;
    private TownInteractable suppressed;

    public TownInteractable Current => current;

    public event Action<TownInteractable> OnCurrentChanged;

    private void Update()
    {
        bool locked = TownInputLock.IsLocked;
        SetCurrent(locked ? null : FindNearest());

        if (locked || current == null)
        {
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
        {
            current.Interact();
        }
    }

    private void OnDisable()
    {
        SetCurrent(null);
    }

    private TownInteractable FindNearest()
    {
        Vector3 origin = transform.position;
        // 높이는 발 기준으로 비교한다(CharacterController가 없으면 transform 높이).
        CharacterController controller = GetComponent<CharacterController>();
        float feetY = controller != null && controller.enabled ? controller.bounds.min.y : origin.y;
        TownInteractable best = null;
        float bestSqr = float.MaxValue;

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

            Vector3 delta = candidate.transform.position - origin;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;
            float radius = candidate.Radius;
            bool inRange = heightOk && sqr <= radius * radius;

            // 억제 중인 지점: 범위 안에 있는 동안은 건너뛰고, 한 번 범위 밖으로 나가면 억제를 푼다.
            if (candidate == suppressed)
            {
                if (inRange)
                {
                    continue;
                }

                suppressed = null;
            }

            if (inRange && sqr < bestSqr)
            {
                best = candidate;
                bestSqr = sqr;
            }
        }

        return best;
    }

    // 이 지점은 플레이어가 범위 밖으로 한 번 나갈 때까지 후보에서 뺀다(둥지에서 나온 직후 안내가 바로 뜨지 않게).
    public void SuppressUntilExit(TownInteractable interactable)
    {
        suppressed = interactable;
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
