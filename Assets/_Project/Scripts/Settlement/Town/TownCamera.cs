using UnityEngine;

// 마을 쿼터뷰 따라가기 카메라. Camera가 있는 오브젝트(Main Camera)에 붙인다.
// 모든 값을 인스펙터에서 바꿀 수 있고, Play 중에 바꿔도 바로 반영된다.
[RequireComponent(typeof(Camera))]
public class TownCamera : MonoBehaviour
{
    [Tooltip("따라갈 대상. 비어 있으면 카메라는 마지막 위치를 유지한다.")]
    [SerializeField] private Transform target;
    [Tooltip("대상 주위의 수평 회전각(도).")]
    [SerializeField, Range(-180f, 180f)] private float yaw = 45f;
    [Tooltip("내려다보는 각도(도). 클수록 위에서 수직에 가깝게 본다.")]
    [SerializeField, Range(5f, 89f)] private float pitch = 50f;
    [Tooltip("바라보는 지점과 카메라 사이 거리.")]
    [SerializeField, Min(0.1f)] private float distance = 14f;
    [Tooltip("대상 위치 기준으로 바라볼 지점의 오프셋.")]
    [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1f, 0f);
    [Tooltip("따라가는 부드러움(초). 0이면 즉시 따라간다.")]
    [SerializeField, Min(0f)] private float followSmoothTime = 0.15f;
    [Tooltip("체크하면 직교 투영, 해제하면 원근 투영.")]
    [SerializeField] private bool orthographic = false;
    [Tooltip("직교 투영일 때 화면 절반 높이.")]
    [SerializeField, Min(0.1f)] private float orthographicSize = 8f;
    [Tooltip("원근 투영일 때 세로 시야각(도).")]
    [SerializeField, Range(1f, 120f)] private float fieldOfView = 35f;

    private Camera cachedCamera;
    private Vector3 focusPoint;
    private Vector3 focusVelocity;
    private bool hasFocus;

    private void OnEnable()
    {
        hasFocus = false;
        ApplyProjection();
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        Vector3 desired = target.position + targetOffset;
        if (!hasFocus || followSmoothTime <= 0f)
        {
            focusPoint = desired;
            focusVelocity = Vector3.zero;
            hasFocus = true;
        }
        else
        {
            focusPoint = Vector3.SmoothDamp(focusPoint, desired, ref focusVelocity, followSmoothTime);
        }

        ApplyPose(focusPoint);
        ApplyProjection();
    }

    // 순간 이동 직후 보간 없이 대상 위치로 바로 옮긴다(먼 거리를 훑으며 따라가지 않게).
    public void Snap()
    {
        if (target == null)
        {
            return;
        }

        focusPoint = target.position + targetOffset;
        focusVelocity = Vector3.zero;
        hasFocus = true;
        ApplyPose(focusPoint);
    }

    // 에디터에서 값을 바꿀 때도 씬 뷰에서 바로 확인할 수 있게 한 번 적용한다.
    private void OnValidate()
    {
        if (target == null || !isActiveAndEnabled)
        {
            return;
        }

        ApplyPose(target.position + targetOffset);
        ApplyProjection();
    }

    private void ApplyPose(Vector3 focus)
    {
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 position = focus - rotation * Vector3.forward * distance;
        transform.SetPositionAndRotation(position, rotation);
    }

    private void ApplyProjection()
    {
        if (cachedCamera == null)
        {
            cachedCamera = GetComponent<Camera>();
        }

        cachedCamera.orthographic = orthographic;
        if (orthographic)
        {
            cachedCamera.orthographicSize = orthographicSize;
        }
        else
        {
            cachedCamera.fieldOfView = fieldOfView;
        }
    }
}
