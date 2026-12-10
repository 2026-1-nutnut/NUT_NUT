using UnityEngine;

// TEMP: 시작할 때 아래로 레이를 쏴서 이 오브젝트를 땅 위에 세운다(지형 높이를 모를 때 대충 배치한 NPC용).
// 배치한 높이 4m 위에서 쏴서 가장 먼저 맞는 충돌체 위에 선다. 자기 자신과 트리거는 무시한다.
public class TownGroundSnap_TEMP : MonoBehaviour
{
    [Tooltip("땅에서 더 띄울 높이(m).")]
    [SerializeField] private float heightOffset;

    private void Awake()
    {
        // 배치한 높이 바로 위에서 쏜다. 높이 쏘면 큰나무 잎·지붕 충돌체에 먼저 맞아 그 위에 올라간다
        // (마을 지형 충돌체는 꺼져 있고 땅은 따로 만든 메시 충돌체다).
        Vector3 origin = transform.position + Vector3.up * 4f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
        RaycastHit? best = null;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform))
            {
                continue;
            }

            if (best == null || hit.distance < best.Value.distance)
            {
                best = hit;
            }
        }

        if (best.HasValue)
        {
            transform.position = best.Value.point + Vector3.up * heightOffset;
        }
    }
}
