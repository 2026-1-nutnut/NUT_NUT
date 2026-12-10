using UnityEngine;

[DefaultExecutionOrder(-40), DisallowMultipleComponent, RequireComponent(typeof(ClimbableSurface))]
public sealed class RaidDoor : MonoBehaviour
{
    internal const float HandleReach = 0.4f;

    [SerializeField] private Vector3 positiveHandle;
    [SerializeField] private Vector3 negativeHandle;
    [SerializeField] private bool hasPositiveHandle = true;
    [SerializeField, Range(-180f, 180f)] private float openAngle = 90f;
    [SerializeField, Min(0f)] private float liftHeight;
    [SerializeField, Min(0.01f)] private float openDuration = 0.7f;
    [SerializeField, Tooltip("Allow the squirrel to climb the leaf after the door has finished opening.")]
    private bool allowClimbingWhenOpen = true;

    private ClimbableSurface climbable;
    private BoxCollider leaf;
    private Vector3 closedPosition;
    private Vector3 closedScale;
    private Quaternion closedRotation;
    private float progress;
    private bool opening;
    private bool opened;

    private void Awake()
    {
        climbable = GetComponent<ClimbableSurface>();
        leaf = GetComponent<BoxCollider>();
        closedPosition = transform.localPosition;
        closedScale = transform.localScale;
        closedRotation = transform.localRotation;
    }

    private bool entryOnly;

    internal void PrepareEntryDoor()
    {
        // Keep the full closed doorway solid while the visible leaf rests a quarter open.
        var stop = new GameObject("Front door crossing");
        stop.transform.SetParent(transform.parent, false);
        stop.transform.SetLocalPositionAndRotation(closedPosition, closedRotation);
        stop.transform.localScale = closedScale;
        var barrier = stop.AddComponent<BoxCollider>();
        barrier.center = leaf.center;
        barrier.size = leaf.size;
        transform.localRotation = closedRotation * Quaternion.Euler(0, openAngle * .25f, 0);
        climbable.enabled = false;
        entryOnly = true;
    }

    internal bool TryGetHandleDistance(Vector3 origin, out float distanceSquared)
    {
        distanceSquared = float.PositiveInfinity;
        if (entryOnly || !isActiveAndEnabled || leaf == null || opening || opened)
            return false;

        bool positiveSide = IsOnPositiveSide(origin);
        if (positiveSide && !hasPositiveHandle)
            return false;

        Vector3 handle = GetHandlePosition(positiveSide);
        distanceSquared = (handle - origin).sqrMagnitude;
        if (distanceSquared > HandleReach * HandleReach)
            return false;

        return !Physics.Linecast(origin, handle, out RaycastHit hit, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore) || hit.collider == leaf;
    }

    internal bool TryOpen(Vector3 origin, out bool positiveSide)
    {
        positiveSide = false;
        if (!TryGetHandleDistance(origin, out _))
            return false;

        positiveSide = IsOnPositiveSide(origin);
        BeginOpening();
        return true;
    }

    // The host already checked the handle and its surroundings before broadcasting the door.
    internal void BeginOpening()
    {
        if (IsOpenOrOpening) return;
        opening = true;
        climbable.enabled = false;
    }

    // ---- Access for residents (NPCs): they open from their own side and close the door behind them.
    public bool IsOpened => opened;
    public bool IsOpening => opening;
    public bool IsOpenOrOpening => opened || opening;
    public BoxCollider Leaf => leaf != null ? leaf : GetComponent<BoxCollider>();

    // Opens as if pulled from the handle on standPoint's side (same reach rules as the squirrel).
    public bool TryOpenFrom(Vector3 standPoint)
    {
        if (IsOpenOrOpening) return true;
        var box = Leaf;
        if (box == null) return false;
        bool positive = transform.InverseTransformPoint(standPoint).z > box.center.z;
        var origin = GetHandlePosition(positive) + GetHandleOutward(positive) * 0.05f;
        return TryOpen(origin, out _);
    }

    // The authored, closed pose (local to the parent). Before Awake the door is still in that pose.
    public void GetClosedPose(out Vector3 localPosition, out Quaternion localRotation, out Vector3 localScale)
    {
        if (leaf == null)
        {
            localPosition = transform.localPosition;
            localRotation = transform.localRotation;
            localScale = transform.localScale;
            return;
        }
        localPosition = closedPosition;
        localRotation = closedRotation;
        localScale = closedScale;
    }

    // Called once a resident has swung the leaf back to the closed pose: the squirrel can open it again.
    public void MarkClosed()
    {
        opened = false;
        opening = false;
        progress = 0f;
        if (climbable != null) climbable.enabled = true;
    }

    private bool IsOnPositiveSide(Vector3 origin) =>
        transform.InverseTransformPoint(origin).z > leaf.center.z;

    internal Vector3 GetHandlePosition(bool positiveSide) =>
        transform.TransformPoint(positiveSide ? positiveHandle : negativeHandle);

    internal Vector3 GetHandleOutward(bool positiveSide) =>
        positiveSide ? transform.forward : -transform.forward;

    private void Update()
    {
        if (!opening)
            return;

        progress = Mathf.MoveTowards(progress, 1f, Time.deltaTime / openDuration);
        float easedProgress = Mathf.SmoothStep(0f, 1f, progress);
        if (liftHeight > 0f)
        {
            transform.localPosition = closedPosition + Vector3.up * (liftHeight * easedProgress);
            transform.localScale = new Vector3(closedScale.x,
                closedScale.y * Mathf.Lerp(1f, 0.015f, easedProgress), closedScale.z);
        }
        else
        {
            transform.localRotation = closedRotation * Quaternion.Euler(0f, openAngle * easedProgress, 0f);
        }

        if (progress < 1f)
            return;

        opening = false;
        opened = true;
        climbable.enabled = allowClimbingWhenOpen;
    }
}
