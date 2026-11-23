using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class PlayerInteractor : MonoBehaviour
{
    private const float DefaultPickupWeightScale = 1f;

    [SerializeField, Min(0.01f)] private float interactRadius = 1.5f;
    [SerializeField] private LayerMask itemMask = ~0;
    [SerializeField, Min(0.01f), Tooltip("Weight at the 2.75-second midpoint. Duration starts at 0.5 seconds and approaches 5 seconds as weight increases.")]
    private float pickupWeightScale = DefaultPickupWeightScale;
    [SerializeField, Tooltip("TEMP: show the pickup target without a UI canvas.")]
    private bool showDebugPrompt = true;
    [SerializeField, Tooltip("Let the scene's interaction controller choose between pickups and other interactions.")]
    private bool externalInput;

    private readonly Collider[] nearbyColliders = new Collider[128];
    private InputAction interactAction;
    private CharacterController character;
    private PlayerController player;
    private WorldItem pickingTarget;
    private ItemData pickingItem;
    private InventoryToggle cachedInventoryToggle;
    private float pickupStartedAt;
    private float pickingDuration;
    private bool reportedFullBuffer;

    public WorldItem Target { get; private set; }
    public float Progress { get; private set; }
    public bool IsPicking { get; private set; }
    public float PickupDuration => IsPicking ? pickingDuration :
        Target != null && Target.Item != null ? CalculatePickupDuration(Target.Item.weight, pickupWeightScale) : 0f;

    public static float CalculatePickupDuration(float weight) =>
        CalculatePickupDuration(weight, DefaultPickupWeightScale);

    private static float CalculatePickupDuration(float weight, float weightScale)
    {
        if (float.IsNaN(weight) || weight <= 0f) return 0.5f;
        if (float.IsPositiveInfinity(weight)) return 5f;
        if (float.IsNaN(weightScale) || float.IsInfinity(weightScale) || weightScale <= 0f)
            weightScale = DefaultPickupWeightScale;
        // No finite weight cutoff: t(0)=0.5, t(infinity)=5.
        // Use double arithmetic to avoid overflow for large finite weights.
        return (float)(0.5d + 4.5d * ((double)weight / ((double)weight + weightScale)));
    }

    public event Action<WorldItem> OnTargetChanged;
    public event Action<float> OnPickupProgress;
    public event Action<ItemData> OnPickedUp;
    public event Action<ItemData, string> OnPickupFailed;

    private void Awake()
    {
        character = GetComponent<CharacterController>();
        player = GetComponent<PlayerController>();
        // Existing player instances receive the same feedback without editing
        // every scene or keeping UI on persistent inventory services.
        if (GetComponent<ItemPickupFeedback>() == null)
            gameObject.AddComponent<ItemPickupFeedback>();
    }

    private void OnEnable()
    {
        if (!externalInput)
        {
            if (interactAction == null)
                interactAction = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            interactAction.Enable();
        }
        CacheInventoryToggle();
    }

    private void OnDisable()
    {
        interactAction?.Disable();
        ResetPickup();
        SetTarget(null);
    }

    private void OnDestroy() => interactAction?.Dispose();

    private void Update()
    {
        if (externalInput) return;
        if (player?.Machine?.Current is PlayerDoorHangState || IsInventoryOpen())
        {
            ResetPickup();
            SetTarget(null);
            return;
        }

        TrackTarget(FindNearestTarget());

        if (!IsPicking && interactAction.WasPressedThisFrame() && !TryOpenDoor() && Target != null)
        {
            BeginPickup();
        }
    }

    internal bool SelectNearbyPickup(float nearerThanSquared)
    {
        if (!externalInput || !isActiveAndEnabled) return false;
        TrackTarget(nearerThanSquared > 0f && !IsInventoryOpen() ? FindNearestTarget(nearerThanSquared) : null);
        return Target != null;
    }

    internal void StartSelectedPickup()
    {
        if (externalInput && !IsPicking && Target != null && !IsInventoryOpen()) BeginPickup();
    }

    private void LateUpdate()
    {
        if (!IsPicking) return;
        // Inventory UI and player movement run in Update. Check their final
        // state before advancing, so opening the window cannot finish a pickup.
        if (IsInventoryOpen() || (externalInput && TownInputLock.IsLocked))
        {
            ResetPickup();
            SetTarget(null);
            return;
        }

        WorldItem nearest = FindNearestTarget();
        if (!ReferenceEquals(Target, nearest))
        {
            ResetPickup();
            SetTarget(nearest);
            return;
        }
        if (pickingTarget == null || !pickingTarget.isActiveAndEnabled ||
            !ReferenceEquals(pickingTarget, Target) || pickingTarget.Item != pickingItem)
        {
            ResetPickup();
            return;
        }

        SetProgress(Mathf.Clamp01((Time.time - pickupStartedAt) / pickingDuration));
        if (Progress >= 1f) CompletePickup();
    }

    private void CacheInventoryToggle()
    {
        // Inventory may be instantiated after the player is enabled.
        if (cachedInventoryToggle == null)
            cachedInventoryToggle = FindFirstObjectByType<InventoryToggle>();
    }

    private bool IsInventoryOpen()
    {
        CacheInventoryToggle();
        return cachedInventoryToggle != null && cachedInventoryToggle.isActiveAndEnabled && cachedInventoryToggle.IsVisible;
    }

    private void TrackTarget(WorldItem target)
    {
        if (ReferenceEquals(Target, target)) return;
        ResetPickup();
        SetTarget(target);
    }

    private WorldItem FindNearestTarget(float nearestDistance = float.PositiveInfinity)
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
            if (distance < nearestDistance || (distance == nearestDistance && nearest != null && candidate == Target))
            {
                nearestDistance = distance;
                nearest = candidate;
            }
        }

        return nearest;
    }

    private bool TryOpenDoor()
    {
        Vector3 origin = character != null ? character.bounds.center : transform.position;
        int count = Physics.OverlapSphereNonAlloc(origin, RaidDoor.HandleReach + 0.12f, nearbyColliders,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        RaidDoor nearest = null;
        float nearestDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider candidate = nearbyColliders[i];
            nearbyColliders[i] = null;
            if (candidate == null || !candidate.TryGetComponent(out RaidDoor door) ||
                !door.TryGetHandleDistance(origin, out float distance) || distance >= nearestDistance)
                continue;

            nearest = door;
            nearestDistance = distance;
        }

        if (nearest == null || !nearest.TryOpen(origin, out bool positiveSide))
            return false;

        if (player != null)
            player.HangFromDoor(nearest, positiveSide);
        return true;
    }

    private void BeginPickup()
    {
        // A press starts one automatic pickup. Releasing E does not cancel it.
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
        pickupStartedAt = Time.time;
        pickingDuration = CalculatePickupDuration(item.weight, pickupWeightScale);
        IsPicking = true;
        SetProgress(0f);
    }

    private void CompletePickup()
    {
        WorldItem worldItem = pickingTarget;
        ItemData item = pickingItem;
        IsPicking = false;
        if (IsInventoryOpen() || worldItem == null || !worldItem.isActiveAndEnabled || worldItem.Item != item ||
            !ReferenceEquals(worldItem, Target) || !ReferenceEquals(worldItem, FindNearestTarget()))
        {
            ResetPickup();
            return;
        }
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
        pickupStartedAt = 0f;
        pickingDuration = 0f;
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
        if (float.IsNaN(pickupWeightScale) || float.IsInfinity(pickupWeightScale))
            pickupWeightScale = DefaultPickupWeightScale;
        pickupWeightScale = Mathf.Max(0.01f, pickupWeightScale);
    }

    private void OnGUI()
    {
        // TEMP feedback for Sandbox/manual verification; replace through the events later.
        if (!showDebugPrompt || GetComponent<ItemPickupFeedback>() != null || Target == null || Target.Item == null)
            return;
        GUI.Box(new Rect(16f, 70f, 440f, 56f),
            $"TEMP Pickup: {Target.Item.displayName}\nPress E to pick up");
    }
}
