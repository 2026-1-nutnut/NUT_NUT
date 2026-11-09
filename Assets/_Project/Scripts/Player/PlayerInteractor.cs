using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class PlayerInteractor : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float interactRadius = 1.5f;
    [SerializeField] private LayerMask itemMask = ~0;
    [SerializeField, Min(0.01f)] private float minPickupTime = 0.3f;
    [SerializeField, Min(0f)] private float weightTimePerUnit = 0.5f;
    [SerializeField, Tooltip("TEMP: show the pickup target and progress without a UI canvas.")]
    private bool showDebugPrompt = true;

    private readonly Collider[] nearbyColliders = new Collider[128];
    private InputAction interactAction;
    private WorldItem pickingTarget;
    private ItemData pickingItem;
    private float pickupStartedAt;
    private float pickupDuration;
    private bool requiresRelease;
    private bool reportedFullBuffer;

    public WorldItem Target { get; private set; }
    public float Progress { get; private set; }
    public bool IsPicking { get; private set; }

    public event Action<WorldItem> OnTargetChanged;
    public event Action<float> OnPickupProgress;
    public event Action<ItemData> OnPickedUp;
    public event Action<ItemData, string> OnPickupFailed;

    private void OnEnable()
    {
        if (interactAction == null)
            interactAction = new InputAction("Pickup", InputActionType.Button, "<Keyboard>/e");
        interactAction.Enable();
        requiresRelease = false;
    }

    private void OnDisable()
    {
        interactAction?.Disable();
        ResetPickup();
        SetTarget(null);
        requiresRelease = false;
    }

    private void OnDestroy() => interactAction?.Dispose();

    private void Update()
    {
        WorldItem nearest = FindNearestTarget();
        if (!ReferenceEquals(Target, nearest))
        {
            ResetPickup();
            SetTarget(nearest);
        }

        if (!interactAction.IsPressed())
        {
            requiresRelease = false;
            ResetPickup();
            return;
        }

        if (IsPicking)
        {
            if (pickingTarget == null || !pickingTarget.isActiveAndEnabled ||
                pickingTarget.Item != pickingItem)
            {
                ResetPickup();
                return;
            }

            SetProgress(Mathf.Clamp01((Time.time - pickupStartedAt) / pickupDuration));
            if (Progress >= 1f)
                CompletePickup();
        }
        else if (!requiresRelease && Target != null)
        {
            BeginPickup();
        }
    }

    private WorldItem FindNearestTarget()
    {
        Vector3 origin = transform.position;
        int count = Physics.OverlapSphereNonAlloc(origin, interactRadius, nearbyColliders,
            itemMask, QueryTriggerInteraction.Collide);
        if (count == nearbyColliders.Length && !reportedFullBuffer)
        {
            Debug.LogWarning("[PlayerInteractor] Pickup query reached 128 colliders; narrow itemMask to keep nearest-target selection complete.", this);
            reportedFullBuffer = true;
        }
        else if (count < nearbyColliders.Length)
        {
            reportedFullBuffer = false;
        }

        WorldItem nearest = null;
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider candidateCollider = nearbyColliders[i];
            nearbyColliders[i] = null;
            if (candidateCollider == null || candidateCollider.transform.IsChildOf(transform))
                continue;

            WorldItem candidate = candidateCollider.GetComponentInParent<WorldItem>();
            if (candidate == null || !candidate.isActiveAndEnabled || candidate.Item == null ||
                candidate.transform.IsChildOf(transform))
                continue;

            float distance = (candidateCollider.ClosestPoint(origin) - origin).sqrMagnitude;
            // Keep an equally close existing target to avoid cancelling between tied colliders.
            if (distance < nearestDistance || (distance == nearestDistance && candidate == Target))
            {
                nearestDistance = distance;
                nearest = candidate;
            }
        }

        return nearest;
    }

    private void BeginPickup()
    {
        // One attempt per hold, including failures and target-change cancellations.
        requiresRelease = true;
        ItemData item = Target.Item;
        IInventory inventory = InventoryProvider.Current;
        if (inventory == null)
        {
            ReportMissingInventory(item);
            return;
        }
        if (!inventory.CanAdd(item))
        {
            FailPickup(item, "Inventory cannot fit this item.");
            return;
        }

        pickingTarget = Target;
        pickingItem = item;
        pickupDuration = Mathf.Max(minPickupTime, item.openTime + item.weight * weightTimePerUnit);
        pickupStartedAt = Time.time;
        IsPicking = true;
        SetProgress(0f);
    }

    private void CompletePickup()
    {
        WorldItem worldItem = pickingTarget;
        ItemData item = pickingItem;
        IsPicking = false;
        IInventory inventory = InventoryProvider.Current;
        if (inventory == null)
        {
            ReportMissingInventory(item);
            return;
        }
        if (!inventory.TryAdd(item))
        {
            FailPickup(item, "Inventory rejected the item at pickup completion.");
            return;
        }

        if (worldItem != null)
            worldItem.RemoveFromWorld();
        ResetPickup();
        SetTarget(null);
        OnPickedUp?.Invoke(item);
    }

    private void ReportMissingInventory(ItemData item)
    {
        const string reason = "No inventory is registered with InventoryProvider.";
        Debug.LogWarning("[PlayerInteractor] " + reason, this);
        FailPickup(item, reason);
    }

    private void FailPickup(ItemData item, string reason)
    {
        ResetPickup();
        OnPickupFailed?.Invoke(item, reason);
    }

    private void ResetPickup()
    {
        IsPicking = false;
        pickingTarget = null;
        pickingItem = null;
        SetProgress(0f);
    }

    private void SetTarget(WorldItem target)
    {
        if (ReferenceEquals(Target, target))
            return;
        Target = target;
        OnTargetChanged?.Invoke(target);
    }

    private void SetProgress(float progress)
    {
        if (Progress == progress)
            return;
        Progress = progress;
        OnPickupProgress?.Invoke(progress);
    }

    private void OnValidate()
    {
        interactRadius = Mathf.Max(0.01f, interactRadius);
        minPickupTime = Mathf.Max(0.01f, minPickupTime);
        weightTimePerUnit = Mathf.Max(0f, weightTimePerUnit);
    }

    private void OnGUI()
    {
        // TEMP feedback for Sandbox/manual verification; replace through the events later.
        if (!showDebugPrompt || Target == null || Target.Item == null)
            return;
        string instruction = requiresRelease && !IsPicking ? "Release E, then hold E" : "Hold E";
        GUI.Box(new Rect(16f, 70f, 440f, 56f),
            $"TEMP Pickup: {Target.Item.displayName}\n{instruction} | {Progress:P0}");
    }
}
