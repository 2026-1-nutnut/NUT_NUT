using System;
using UnityEngine;
using UnityEngine.InputSystem;

// 플레이어(캡슐)에 붙인다. XZ 평면에서 가장 가까운 상호작용 지점을 고르고 E를 누르면 Interact()를 호출한다.
// 지점에 verticalRange가 있으면 발 높이가 그 범위 안일 때만 후보가 된다.
// 물리 트리거 이벤트에 의존하지 않고 transform 위치만 쓴다(나중에 플레이어를 교체해도 그대로 쓸 수 있다).
public class TownInteractor : MonoBehaviour
{
    private TownInteractable current;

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
            if (verticalRange > 0f && Mathf.Abs(feetY - candidate.transform.position.y) > verticalRange)
            {
                continue;
            }

            Vector3 delta = candidate.transform.position - origin;
            delta.y = 0f;
            float sqr = delta.sqrMagnitude;
            float radius = candidate.Radius;
            if (sqr <= radius * radius && sqr < bestSqr)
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
