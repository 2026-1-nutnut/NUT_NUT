using UnityEngine;

[DisallowMultipleComponent]
public sealed class WorldItem : MonoBehaviour
{
    [SerializeField] private ItemData item;
    private Vector3? localPickupPoint;
    private Bounds? localPickupBounds;
    private float minimumPickupFeetY = float.NegativeInfinity;
    private bool isPlacedHideBox;

    public ItemData Item => item;
    internal int RemainingUses { get; set; } = -1;
    internal double ReadyAt { get; set; }
    internal bool IsPlacedHideBox
    {
        get => isPlacedHideBox;
        set
        {
            isPlacedHideBox = value;
            if (value && gameObject.scene.name == GameManager.DefaultRaidSceneName &&
                TryGetComponent<ItemWorldLabel_TEMP>(out var label))
                label.enabled = false;
        }
    }
    internal bool CanBePickedUp { get; set; } = true;

    internal bool TryCollect(IInventory inventory)
    {
        if (!CanBePickedUp) return false;
        return inventory switch
        {
            PlayerInventory bag => bag.TryAdd(item, RemainingUses, MeasureWorldSize(), ReadyAt),
            GridInventory grid => grid.TryAdd(item, RemainingUses, MeasureWorldSize(), ReadyAt),
            _ => inventory?.TryAdd(item) == true
        };
    }

    private Vector3? MeasureWorldSize() =>
        TryGetModelBounds(gameObject, transform.lossyScale, out var bounds) && IsUsableSize(bounds.size)
            ? bounds.size : null;

    internal Vector3 ScaleForWorldSize(Vector3? worldSize)
    {
        var scale = transform.localScale;
        if (!worldSize.HasValue || !IsUsableSize(worldSize.Value) ||
            !TryGetModelBounds(gameObject, scale, out var bounds) || !IsUsableSize(bounds.size))
            return scale;

        Vector3 desired = worldSize.Value;
        Vector3 actual = bounds.size;
        return Vector3.Scale(scale, new Vector3(desired.x / actual.x, desired.y / actual.y, desired.z / actual.z));
    }

    private static bool IsUsableSize(Vector3 size) =>
        size.x > .00001f && size.y > .00001f && size.z > .00001f && !float.IsInfinity(size.sqrMagnitude);

    internal float MinimumPickupFeetY => minimumPickupFeetY;
    internal void RequireStandingHeight(float feetY) => minimumPickupFeetY = feetY;

    internal bool HasPickupSupport(CharacterController body, PlayerController player) =>
        float.IsNegativeInfinity(minimumPickupFeetY) ||
        (body != null && player != null && player.IsGrounded &&
         body.bounds.min.y >= minimumPickupFeetY - 0.025f);

    internal Vector3 PickupPoint
    {
        get
        {
            if (!localPickupPoint.HasValue)
            {
                if (TryGetModelBounds(gameObject, Vector3.one, out var bounds))
                {
                    localPickupPoint = bounds.center;
                    localPickupBounds = bounds;
                }
                else
                {
                    var collider = GetComponentInChildren<Collider>();
                    localPickupPoint = collider != null
                        ? transform.InverseTransformPoint(collider.bounds.center)
                        : Vector3.zero;
                }
            }
            return transform.TransformPoint(localPickupPoint.Value);
        }
    }

    internal Vector3 ClosestPickupPoint(Vector3 origin)
    {
        var center = PickupPoint;
        return localPickupBounds.HasValue ? transform.TransformPoint(
            localPickupBounds.Value.ClosestPoint(transform.InverseTransformPoint(origin))) : center;
    }

    public void RemoveFromWorld()
    {
        // Stop other queries seeing this item before deferred destruction finishes.
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    // Shared with raid placement so the previewed bounds and the actual pickup use the same center.
    internal static bool TryGetModelBounds(GameObject model, Vector3 scale, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        Matrix4x4 toItem = Matrix4x4.Scale(scale) * model.transform.worldToLocalMatrix;
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.enabled) continue;
            var matrix = toItem * renderer.transform.localToWorldMatrix;
            var local = renderer.localBounds;
            var extents = Abs(matrix.MultiplyVector(Vector3.right * local.extents.x)) +
                          Abs(matrix.MultiplyVector(Vector3.up * local.extents.y)) +
                          Abs(matrix.MultiplyVector(Vector3.forward * local.extents.z));
            var piece = new Bounds(matrix.MultiplyPoint3x4(local.center), 2f * extents);
            if (found) bounds.Encapsulate(piece);
            else bounds = piece;
            found = true;
        }
        return found;
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
