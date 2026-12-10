using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// 마을 상호작용 지점(InteractPoint_*)에 붙인다. 반경 안에서 E를 누르면 Interact()가 호출된다.
// 이 단계에서는 로그와 이벤트만 발생시키고, 실제 기능은 이후 단계에서 이벤트에 연결한다.
public class TownInteractable : MonoBehaviour
{
    private const float DefaultRadius = 1.5f;

    private static readonly List<TownInteractable> Active = new List<TownInteractable>();

    [Tooltip("화면 안내 문구에 쓰는 이름. 예: Shop → [E] Shop")]
    [SerializeField] private string label = "Interact";
    [Tooltip("0 이하이면 같은 오브젝트의 SphereCollider 반지름을 쓰고, 없으면 1.5를 쓴다.")]
    [SerializeField] private float interactRadius = 0f;
    [Tooltip("0보다 크면 플레이어 발 높이와 이 지점 높이의 차이가 이 값 이하일 때만 닿는다(문처럼 높이가 중요한 지점용). 0이면 높이를 보지 않는다.")]
    [SerializeField] private float verticalRange = 0f;
    [Tooltip("인스펙터에서 연결하는 상호작용 이벤트.")]
    [SerializeField] private UnityEvent onInteract = new UnityEvent();

    public static IReadOnlyList<TownInteractable> All => Active;

    public event Action<TownInteractable> OnInteracted;

    public string Label => label;

    internal void Configure(string prompt, float radius, float height)
    {
        label = prompt;
        interactRadius = radius;
        verticalRange = height;
    }
    internal void SetLabel(string value) => label = value;
    private Bounds? footprint;
    internal bool UsesFootprint => footprint.HasValue;
    internal void SetFootprint(Bounds bounds) => footprint = bounds;

    internal float HorizontalDistanceSquared(Vector3 origin)
    {
        Vector3 closest = footprint?.ClosestPoint(origin) ?? transform.position;
        float x = closest.x - origin.x;
        float z = closest.z - origin.z;
        return x * x + z * z;
    }

    internal void SetPickupReach(float radius, float height)
    {
        interactRadius = radius;
        verticalRange = height;
    }

    // 0 이하이면 높이를 보지 않는다(기존 동작).
    public float VerticalRange => verticalRange;

    public float Radius
    {
        get
        {
            if (interactRadius > 0f)
            {
                return interactRadius;
            }

            var sphere = GetComponent<SphereCollider>();
            if (sphere != null)
            {
                Vector3 scale = transform.lossyScale;
                float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                return sphere.radius * maxScale;
            }

            return DefaultRadius;
        }
    }

    public void Interact()
    {
        Debug.Log($"[Town] Interact: {label}", this);
        OnInteracted?.Invoke(this);
        onInteract?.Invoke();
    }

    private void OnEnable()
    {
        if (!Active.Contains(this))
        {
            Active.Add(this);
        }
    }

    private void OnDisable()
    {
        Active.Remove(this);
    }

    private void Reset()
    {
        // InteractPoint_Shop → Shop
        const string prefix = "InteractPoint_";
        label = name.StartsWith(prefix, StringComparison.Ordinal) ? name.Substring(prefix.Length) : name;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Active.Clear();
    }
}
