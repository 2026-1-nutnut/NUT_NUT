using UnityEngine;

// TEMP: 플레이어가 둥지 내부 반경 안에 있으면 지붕을 끄고, 밖이면 켠다(안에서는 지붕이 보이지 않게).
// 높이는 무시하고 XZ 거리만 본다. 실제 둥지 모델이 들어오면 교체하거나 지운다.
public class RoofHideZone_TEMP : MonoBehaviour
{
    [SerializeField] private Transform playerRef;
    [SerializeField] private GameObject roof;
    [Tooltip("비어 있으면 이 오브젝트 위치를 중심으로 쓴다.")]
    [SerializeField] private Transform zoneCenter;
    [SerializeField, Min(0f)] private float radius = 6.5f;

    // W2-3: 집 크기(지붕 수리)에 맞춰 NestAppearanceController가 바꾼다.
    public float Radius
    {
        get => radius;
        set => radius = Mathf.Max(0f, value);
    }

    private void LateUpdate()
    {
        if (playerRef == null || roof == null)
        {
            return;
        }

        Vector3 center = zoneCenter != null ? zoneCenter.position : transform.position;
        Vector3 delta = playerRef.position - center;
        delta.y = 0f;
        bool inside = delta.sqrMagnitude <= radius * radius;
        if (roof.activeSelf == inside)
        {
            roof.SetActive(!inside);
        }
    }
}
