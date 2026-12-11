using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerInteractor : MonoBehaviour
{
    private const float DefaultPickupWeightScale = 1f;
    private const float MinimumPickupDuration = 0.5f;
    private const float HideBoxTapSeconds = 0.24f;
    private const float DefaultMaximumPickupDuration = 5f;
    private const float DefaultPickupReach = 0.10f;
    private const float RaidAimHalfWidth = 0.24f;
    private const float RaidAimHalfHeight = 0.32f;

    [SerializeField, Min(0.01f), Tooltip("Radius for finding nearby item colliders.")]
    private float interactRadius = 1.5f;
    [SerializeField, Range(0.01f, DefaultPickupReach), Tooltip("Maximum gap between the body and an item in world meters.")]
    private float pickupReach = DefaultPickupReach;
    [SerializeField] private LayerMask itemMask = ~0;
    [SerializeField, Min(0.01f), Tooltip("Weight at the midpoint between minimum and maximum pickup duration.")]
    private float pickupWeightScale = DefaultPickupWeightScale;
    [SerializeField, Min(MinimumPickupDuration), Tooltip("Upper limit approached as item weight increases.")]
    private float maximumPickupDuration = DefaultMaximumPickupDuration;
    [SerializeField, Tooltip("TEMP: show the pickup target without a UI canvas.")]
    private bool showDebugPrompt = true;
    [SerializeField, Tooltip("Let the town interaction controller choose between item pickups and stations.")]
    private bool externalInput;

    private readonly Collider[] nearbyColliders = new Collider[128];
    private readonly RaycastHit[] pickupObstructions = new RaycastHit[24];
    private CharacterController character;
    private PlayerController player;
    private PlayerPusher pusher;
    private PlayerNoiseEmitter noiseEmitter;
    private Pushable heldPushTarget;
    private Vector3 heldPushDirection;
    private WorldItem pickingTarget;
    private ItemData pickingItem;
    private bool pickingUsesAim;
    private InventoryToggle cachedInventoryToggle;
    private float pickupStartedAt;
    private float pickingDuration;
    private bool reportedFullBuffer;

    public WorldItem Target { get; private set; }
    public float Progress { get; private set; }
    public bool IsPicking { get; private set; }
    internal bool CanShowPushPrompt { get; private set; }
    internal Vector3 RaidInteractionFacing
    {
        get
        {
            if (TryGetHeldPush(out var target, out var direction) && pusher.CanReach(target, direction))
                return direction;

            var item = pickingUsesAim ? pickingTarget : pendingHideBoxUsesAim ? pendingHideBox : null;
            return item != null ? Vector3.ProjectOnPlane(item.PickupPoint - transform.position, Vector3.up) : Vector3.zero;
        }
    }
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
        Target != null && Target.Item != null ? CalculateConfiguredPickupDuration(Target.Item.weight) : 0f;

    public static float CalculatePickupDuration(float weight) =>
        CalculatePickupDuration(weight, DefaultPickupWeightScale, DefaultMaximumPickupDuration);

    internal float CalculateConfiguredPickupDuration(float weight) =>
        CalculatePickupDuration(weight, pickupWeightScale, maximumPickupDuration);

    private static float CalculatePickupDuration(float weight, float weightScale, float maximumDuration)
    {
        if (float.IsNaN(weight) || weight <= 0f) return MinimumPickupDuration;
        if (float.IsNaN(maximumDuration) || float.IsInfinity(maximumDuration) || maximumDuration < MinimumPickupDuration)
            maximumDuration = DefaultMaximumPickupDuration;
        if (float.IsPositiveInfinity(weight)) return maximumDuration;
        if (float.IsNaN(weightScale) || float.IsInfinity(weightScale) || weightScale <= 0f)
            weightScale = DefaultPickupWeightScale;
        double fraction = (double)weight / ((double)weight + weightScale);
        return (float)(MinimumPickupDuration + (maximumDuration - (double)MinimumPickupDuration) * fraction);
    }

    public event Action<WorldItem> OnTargetChanged;
    public event Action<float> OnPickupProgress;
    public event Action<ItemData> OnPickedUp;
    public event Action<ItemData, string> OnPickupFailed;
    private WorldItem pendingHideBox;
    private bool pendingHideBoxUsesAim;
    private float hideBoxPressedAt;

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

    private void OnEnable() => CacheInventoryToggle();

    private void OnDisable()
    {
        pendingHideBox = null;
        heldPushTarget = null;
        CanShowPushPrompt = false;
        ResetPickup();
        SetTarget(null);
    }

    private void CancelReleasedPickup()
    {
        if (IsPicking && KeyboardBindings.Control(KeyboardAction.Interact)?.wasReleasedThisFrame == true)
            ResetPickup();
    }

    private void Update()
    {
        if (RaidTutorial.IsOpen) return;

        CanShowPushPrompt = false;
        if (externalInput) return;
        CancelReleasedPickup();
        if (player?.Machine?.Current is PlayerDoorHangState ||
            player?.Machine?.Current is PlayerCapturedState || IsInteractionBlocked())
        {
            pendingHideBox = null;
            heldPushTarget = null;
            ResetPickup();
            SetTarget(null);
            return;
        }

        // One press owns a single interaction until the key is released.
        bool held = KeyboardBindings.Held(KeyboardAction.Interact);
        bool pressed = KeyboardBindings.Pressed(KeyboardAction.Interact);
        var raid = RaidUtilityItems.Current;
        if (raid?.GetOccupiedBox(player) != null)
        {
            pendingHideBox = null;
            ResetPickup();
            SetTarget(null);
            if (pressed) raid.TryHandleWorldInteraction(this);
            return;
        }

        if (heldPushTarget != null && held)
            return;
        heldPushTarget = null;

        var aimCamera = player?.RaidInteractionCamera;
        float itemAimScore = float.PositiveInfinity;
        var nearbyItem = pendingHideBox != null && pendingHideBoxUsesAim
            ? FindRetainedRaidPickup(pendingHideBox) : FindNearestTarget(aimCamera, out itemAimScore);
        if (pendingHideBox != null)
        {
            var box = pendingHideBox;
            TrackTarget(nearbyItem);
            if (box != nearbyItem)
            {
                pendingHideBox = null;
                return;
            }
            if (held && Time.time - hideBoxPressedAt < HideBoxTapSeconds) return;

            pendingHideBox = null;
            if (held) BeginPickup(hideBoxPressedAt, pendingHideBoxUsesAim);
            else if (KeyboardBindings.Control(KeyboardAction.Interact)?.wasReleasedThisFrame == true &&
                     Time.time - hideBoxPressedAt < HideBoxTapSeconds && raid?.TryEnterWorldBox(this, box) == true)
                SetTarget(null);
            return;
        }
        if (IsPicking)
        {
            TrackTarget(nearbyItem);
            return;
        }

        bool canHideHere = raid != null && RaidUtilityItems.IsWorldHideBox(nearbyItem);
        Pushable pushTarget = null;
        Vector3 pushDirection = default;
        bool canPush = player?.Machine?.Current is PlayerGroundedState && pusher != null &&
            TrySelectPush(aimCamera, itemAimScore, out pushTarget, out pushDirection);
        Vector3 origin = character != null ? character.bounds.center : transform.position;
        var door = pressed || canPush ? FindReachableDoor(origin) : null;
        if ((pressed || canPush) && raidExit == null) raidExit = FindFirstObjectByType<RaidExtraction>();
        bool pushHasPriority = canPush && !canHideHere && door == null &&
            raidExit?.CanReachClosedFrontDoor(transform.position) != true;
        CanShowPushPrompt = pushHasPriority && !held;
        TrackTarget(pushHasPriority ? null : nearbyItem);

        if (!pressed ||
            raid?.TryHandleWorldInteraction(this) == true ||
            TryOpenDoor(door, origin))
            return;

        if (canHideHere)
        {
            if (held)
            {
                pendingHideBox = nearbyItem;
                pendingHideBoxUsesAim = aimCamera != null;
                hideBoxPressedAt = Time.time;
            }
            else if (raid.TryEnterWorldBox(this, nearbyItem))
                SetTarget(null);
        }
        else if (canPush)
        {
            heldPushTarget = pushTarget;
            heldPushDirection = pushDirection;
            SetTarget(null);
        }
        else if (Target != null)
            BeginPickup(retainTarget: aimCamera != null);
    }

    private bool TrySelectPush(Camera aimCamera, float itemAimScore, out Pushable target, out Vector3 direction)
    {
        if (aimCamera != null)
        {
            Vector3 aimForward = Vector3.ProjectOnPlane(aimCamera.transform.forward, Vector3.up).normalized;
            if (aimForward != Vector3.zero && pusher.TrySelectTarget(aimForward, out target, out direction, out var contact) &&
                TryGetRaidAimScore(aimCamera, contact, out float pushAimScore) && pushAimScore < itemAimScore)
                return true;
        }

        if (float.IsPositiveInfinity(itemAimScore))
            return pusher.TrySelectTarget(transform.forward, out target, out direction, out _);

        target = null;
        direction = Vector3.zero;
        return false;
    }

    internal bool SelectNearbyPickup(float nearerThanSquared)
    {
        if (!externalInput || !isActiveAndEnabled) return false;
        CancelReleasedPickup();
        TrackTarget(nearerThanSquared > 0f && !IsTownPickupBlocked() ? FindNearestTarget(nearerThanSquared) : null);
        return Target != null;
    }

    internal void StartSelectedPickup()
    {
        if (externalInput && isActiveAndEnabled && !IsPicking && Target != null && !IsTownPickupBlocked())
            BeginPickup();
    }

    private bool IsInteractionBlocked() => RaidExtraction.BlocksPlayerInput || SettingsController.IsOpen ||
        (player != null && (player.IsAcornAiming || player.IsPlayingAcornShot)) || IsInventoryOpen();

    private bool IsTownPickupBlocked() => TownInputLock.IsLocked || IsInteractionBlocked();

    internal bool TryGetHeldPush(out Pushable target, out Vector3 direction)
    {
        target = heldPushTarget;
        direction = heldPushDirection;
        return target != null && target.CanPush && KeyboardBindings.Held(KeyboardAction.Interact) &&
               !IsInteractionBlocked();
    }

    private void LateUpdate()
    {
        if (!IsPicking) return;
        // Check the final frame state before advancing or collecting.
        if (!KeyboardBindings.Held(KeyboardAction.Interact))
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

        WorldItem nearest = FindCurrentPickupTarget();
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

    private WorldItem FindNearestTarget(float nearestDistance = float.PositiveInfinity) =>
        FindNearestTarget(null, out _, nearestDistance);

    private WorldItem FindNearestTarget(Camera aimCamera, out float aimScore, float nearestDistance = float.PositiveInfinity)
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
        WorldItem aimed = null;
        aimScore = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider candidateCollider = nearbyColliders[i];
            nearbyColliders[i] = null;
            if (candidateCollider == null || candidateCollider.transform.IsChildOf(transform))
                continue;

            WorldItem candidate = candidateCollider.GetComponentInParent<WorldItem>();
            if (candidate == null || !candidate.isActiveAndEnabled || !candidate.CanBePickedUp || candidate.Item == null ||
                candidate.transform.IsChildOf(transform))
                continue;

            var point = candidate.PickupPoint;
            if (aimCamera != null && TryGetRaidAimScore(aimCamera, point, out float score) &&
                (score < aimScore || (score == aimScore && candidate == Target)) &&
                CanReachPickup(origin, point, candidate, requireFacing: false))
            {
                aimed = candidate;
                aimScore = score;
            }

            float distance = (point - origin).sqrMagnitude;
            // Keep an equally close existing target to avoid cancelling between tied colliders.
            if ((distance < nearestDistance || (distance == nearestDistance && nearest != null && candidate == Target)) &&
                CanReachPickup(origin, point, candidate))
            {
                nearestDistance = distance;
                nearest = candidate;
            }
        }

        return aimed != null ? aimed : nearest;
    }

    private static bool TryGetRaidAimScore(Camera camera, Vector3 point, out float score)
    {
        Vector3 viewport = camera.WorldToViewportPoint(point);
        float x = (viewport.x - 0.5f) / RaidAimHalfWidth;
        float y = (viewport.y - 0.5f) / RaidAimHalfHeight;
        score = x * x + y * y;
        return viewport.z >= camera.nearClipPlane && score <= 1f;
    }

    private WorldItem FindCurrentPickupTarget() => pickingUsesAim
        ? FindRetainedRaidPickup(pickingTarget) : FindNearestTarget();

    private WorldItem FindRetainedRaidPickup(WorldItem item)
    {
        if (item == null || !item.isActiveAndEnabled || !item.CanBePickedUp || item.Item == null)
            return null;

        Physics.SyncTransforms();
        Vector3 origin = character != null ? character.bounds.center : transform.position;
        return CanReachPickup(origin, item.PickupPoint, item, requireFacing: false) ? item : null;
    }

    internal bool CanReachPickup(Vector3 origin, Vector3 point, WorldItem item = null) =>
        CanReachPickup(origin, point, item, requireFacing: true);

    private bool CanReachPickup(Vector3 origin, Vector3 point, WorldItem item, bool requireFacing)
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
        // Camera aim can acquire an item before the squirrel has turned toward it.
        var facing = Vector3.ProjectOnPlane(point - origin, Vector3.up);
        if (requireFacing && item != null && facing.sqrMagnitude > 0.000001f &&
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

    private void BeginPickup(float heldSince = -1f, bool retainTarget = false)
    {
        if (!KeyboardBindings.Held(KeyboardAction.Interact)) return;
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
        pickingUsesAim = retainTarget;
        pickupStartedAt = heldSince < 0f ? Time.time : heldSince;
        pickingDuration = CalculateConfiguredPickupDuration(item.weight);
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
            !ReferenceEquals(worldItem, Target) || !ReferenceEquals(worldItem, FindCurrentPickupTarget()))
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
        if (!worldItem.TryCollect(inventory))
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
        pickingUsesAim = false;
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
            $"TEMP Pickup: {Target.Item.displayName}\nHold {KeyboardBindings.Current.Label(KeyboardAction.Interact)} to pick up");
    }
}
