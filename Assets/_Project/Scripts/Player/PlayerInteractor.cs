using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class PlayerInteractor : MonoBehaviour
{
    private const float DefaultPickupWeightScale = 1f;
    private const float DefaultPickupReach = 0.10f;

    [SerializeField, Min(0.01f), Tooltip("Radius for finding nearby item colliders.")]
    private float interactRadius = 1.5f;
    [SerializeField, Range(0.01f, DefaultPickupReach), Tooltip("Maximum gap between the body and an item in world meters.")]
    private float pickupReach = DefaultPickupReach;
    [SerializeField] private LayerMask itemMask = ~0;
    [SerializeField, Min(0.01f), Tooltip("Weight at the 2.75-second midpoint. Duration starts at 0.5 seconds and approaches 5 seconds as weight increases.")]
    private float pickupWeightScale = DefaultPickupWeightScale;
    [SerializeField, Tooltip("TEMP: show the pickup target without a UI canvas.")]
    private bool showDebugPrompt = true;
    [SerializeField, Tooltip("Let the town interaction controller choose between item pickups and stations.")]
    private bool externalInput;

    private readonly Collider[] nearbyColliders = new Collider[128];
    private readonly RaycastHit[] pickupObstructions = new RaycastHit[24];
    private InputAction interactAction;
    private CharacterController character;
    private PlayerController player;
    private PlayerPusher pusher;
    private PlayerNoiseEmitter noiseEmitter;
    private Pushable heldPushTarget;
    private Vector3 heldPushDirection;
    private WorldItem pickingTarget;
    private ItemData pickingItem;
    private InventoryToggle cachedInventoryToggle;
    private float pickupStartedAt;
    private float pickingDuration;
    private bool reportedFullBuffer;

    public WorldItem Target { get; private set; }
    public float Progress { get; private set; }
    public bool IsPicking { get; private set; }
    internal bool CanShowPushPrompt { get; private set; }
    internal bool IsPushBlocked => player?.Machine?.Current is PlayerPushState push &&
        push.IsBlocked && TryGetHeldPush(out _, out _);
    private float PickupContactGap => float.IsNaN(pickupReach) || float.IsInfinity(pickupReach)
        ? DefaultPickupReach : Mathf.Clamp(pickupReach, 0.01f, DefaultPickupReach);
    private CharacterController PickupBody => character != null ? character : GetComponent<CharacterController>();
    private static float PickupBodyRadius(CharacterController body) => body != null
        ? body.radius * Mathf.Max(Mathf.Abs(body.transform.lossyScale.x), Mathf.Abs(body.transform.lossyScale.z))
        : 0f;
    internal float PickupReach => PickupBodyRadius(PickupBody) + PickupContactGap;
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
        pusher = GetComponent<PlayerPusher>();
        noiseEmitter = GetComponent<PlayerNoiseEmitter>();
        // Existing player instances receive the same feedback without editing
        // every scene or keeping UI on persistent inventory services.
        if (GetComponent<ItemPickupFeedback>() == null)
            gameObject.AddComponent<ItemPickupFeedback>();
    }

    private void OnEnable()
    {
        if (interactAction == null)
        {
            interactAction = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            interactAction.canceled += CancelReleasedPickup;
        }
        interactAction.Enable();
        CacheInventoryToggle();
    }

    private void OnDisable()
    {
        interactAction?.Disable();
        heldPushTarget = null;
        CanShowPushPrompt = false;
        ResetPickup();
        SetTarget(null);
    }

    private void OnDestroy() => interactAction?.Dispose();

    private void CancelReleasedPickup(InputAction.CallbackContext context)
    {
        if (IsPicking) ResetPickup();
    }

    private void Update()
    {
        CanShowPushPrompt = false;
        if (externalInput) return;
        if (player?.Machine?.Current is PlayerDoorHangState ||
            player?.Machine?.Current is PlayerCapturedState || IsInteractionBlocked())
        {
            heldPushTarget = null;
            ResetPickup();
            SetTarget(null);
            return;
        }

        // One E press owns a single interaction until the key is released.
        if (heldPushTarget != null && interactAction.IsPressed())
            return;
        heldPushTarget = null;

        var nearbyItem = FindNearestTarget();
        if (IsPicking)
        {
            TrackTarget(nearbyItem);
            return;
        }

        bool pressed = interactAction.WasPressedThisFrame();
        Pushable pushTarget = null;
        Vector3 pushDirection = default;
        bool canPush = player?.Machine?.Current is PlayerGroundedState && pusher != null &&
            pusher.TrySelectTarget(transform.forward, out pushTarget, out pushDirection);
        Vector3 origin = character != null ? character.bounds.center : transform.position;
        var door = pressed || canPush ? FindReachableDoor(origin) : null;
        if ((pressed || canPush) && raidExit == null) raidExit = FindFirstObjectByType<RaidExtraction>();
        bool pushHasPriority = canPush && door == null &&
            RaidUtilityItems.Current?.GetOccupiedBox(player) == null &&
            raidExit?.CanReachClosedFrontDoor(transform.position) != true;
        CanShowPushPrompt = pushHasPriority && !interactAction.IsPressed();
        TrackTarget(pushHasPriority ? null : nearbyItem);

        if (!pressed ||
            RaidUtilityItems.Current?.TryHandleWorldInteraction(this, nearbyItem) == true ||
            TryOpenDoor(door, origin))
            return;

        if (canPush)
        {
            heldPushTarget = pushTarget;
            heldPushDirection = pushDirection;
            SetTarget(null);
        }
        else if (Target != null)
            BeginPickup();
    }

    internal bool SelectNearbyPickup(float nearerThanSquared)
    {
        if (!externalInput || !isActiveAndEnabled) return false;
        TrackTarget(nearerThanSquared > 0f && !IsTownPickupBlocked() ? FindNearestTarget(nearerThanSquared) : null);
        return Target != null;
    }

    internal void StartSelectedPickup()
    {
        if (externalInput && isActiveAndEnabled && !IsPicking && Target != null && !IsTownPickupBlocked())
            BeginPickup();
    }

    private bool IsInteractionBlocked() => SettingsController.IsOpen || IsInventoryOpen();

    private bool IsTownPickupBlocked() => TownInputLock.IsLocked || IsInteractionBlocked();

    internal bool TryGetHeldPush(out Pushable target, out Vector3 direction)
    {
        target = heldPushTarget;
        direction = heldPushDirection;
        return target != null && target.CanPush && interactAction != null && interactAction.IsPressed() &&
               !IsInteractionBlocked();
    }

    private void LateUpdate()
    {
        if (!IsPicking) return;
        // Check the final frame state before advancing or collecting.
        if (!interactAction.IsPressed())
        {
            ResetPickup();
            return;
        }
        if (IsInteractionBlocked())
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
            !ReferenceEquals(pickingTarget, Target) || pickingTarget.Item != pickingItem ||
            (externalInput && IsTownPickupBlocked()))
        {
            ResetPickup();
            return;
        }

        SetProgress(Mathf.Clamp01((Time.time - pickupStartedAt) / pickingDuration));
        if (Progress >= 1f) CompletePickup();
        else if (noiseEmitter != null) noiseEmitter.EmitPickupNoise(pickingItem);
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
        // Door leaves can move in Update, before the next physics step.
        Physics.SyncTransforms();
        Vector3 origin = character != null ? character.bounds.center : transform.position;
        int count = Physics.OverlapSphereNonAlloc(origin, Mathf.Max(interactRadius, pickupReach), nearbyColliders,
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

            var point = candidate.PickupPoint;
            float distance = (point - origin).sqrMagnitude;
            // Keep an equally close existing target to avoid cancelling between tied colliders.
            if ((distance < nearestDistance || (distance == nearestDistance && nearest != null && candidate == Target)) &&
                CanReachPickup(origin, point, candidate))
            {
                nearestDistance = distance;
                nearest = candidate;
            }
        }

        return nearest;
    }

    internal bool CanReachPickup(Vector3 origin, Vector3 point, WorldItem item = null)
    {
        if (item != null && !item.HasPickupSupport(character, player)) return false;
        var body = PickupBody;
        float radius = PickupBodyRadius(body);
        float height = body != null ? Mathf.Max(body.height * Mathf.Abs(body.transform.lossyScale.y),
            radius * 2f) : 0f;
        float halfSegment = Mathf.Max(0f, height * 0.5f - radius);
        Vector3 axis = origin;
        axis.y = Mathf.Clamp(point.y, origin.y - halfSegment, origin.y + halfSegment);
        var contact = item != null ? item.ClosestPickupPoint(axis) : point;
        axis.y = Mathf.Clamp(contact.y, origin.y - halfSegment, origin.y + halfSegment);
        float reach = radius + PickupContactGap;
        if ((contact - axis).sqrMagnitude > reach * reach) return false;
        // Placement queries have no item yet and may choose their facing later.
        // Live pickups must touch the front of the squirrel, not its back/sides.
        var facing = Vector3.ProjectOnPlane(point - origin, Vector3.up);
        if (item != null && facing.sqrMagnitude > 0.000001f &&
            Vector3.Dot(transform.forward, facing.normalized) < 0.5f) return false;

        Vector3 offset = contact - origin;
        float distanceSquared = offset.sqrMagnitude;
        if (distanceSquared <= 0.000001f) return true;

        float distance = Mathf.Sqrt(distanceSquared);
        int count = Physics.RaycastNonAlloc(origin, offset / distance, pickupObstructions, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == pickupObstructions.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var blocker = pickupObstructions[i].collider;
            if (blocker != null && !blocker.transform.IsChildOf(transform) &&
                (item == null || !blocker.transform.IsChildOf(item.transform))) return false;
        }
        return true;
    }

    private RaidExtraction raidExit;

    private RaidDoor FindReachableDoor(Vector3 origin)
    {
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

        return nearest;
    }

    private bool TryOpenDoor(RaidDoor door, Vector3 origin)
    {
        if (raidExit != null && raidExit.TryOpenForPlayer(transform.position)) return true;
        if (door == null || !door.TryOpen(origin, out bool positiveSide))
            return false;

        if (player != null)
            player.HangFromDoor(door, positiveSide);
        return true;
    }

    private void BeginPickup()
    {
        if (!interactAction.IsPressed()) return;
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
        if (noiseEmitter != null) noiseEmitter.ResetPickupNoise();
        SetProgress(0f);
    }

    private void CompletePickup()
    {
        WorldItem worldItem = pickingTarget;
        ItemData item = pickingItem;
        IsPicking = false;
        if (IsInteractionBlocked() || worldItem == null || !worldItem.isActiveAndEnabled || worldItem.Item != item ||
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
        if (float.IsNaN(pickupReach) || float.IsInfinity(pickupReach))
            pickupReach = DefaultPickupReach;
        pickupReach = Mathf.Max(0.01f, pickupReach);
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
            $"TEMP Pickup: {Target.Item.displayName}\nHold E to pick up");
    }
}
