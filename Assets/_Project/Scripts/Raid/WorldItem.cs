using UnityEngine;

[DisallowMultipleComponent]
public sealed class WorldItem : MonoBehaviour
{
    [SerializeField] private ItemData item;
    private Vector3? localPickupPoint;
    private Bounds? localPickupBounds;
    private float minimumPickupFeetY = float.NegativeInfinity;

    public ItemData Item => item;
    internal int RemainingUses { get; set; } = -1;
    internal bool CanBePickedUp { get; set; } = true;

    internal bool TryCollect(IInventory inventory) => CanBePickedUp &&
        (inventory is PlayerInventory bag && RemainingUses >= 0
            ? bag.TryAdd(item, RemainingUses) : inventory?.TryAdd(item) == true);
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
