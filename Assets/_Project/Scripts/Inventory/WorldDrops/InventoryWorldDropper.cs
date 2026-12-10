using System;
using UnityEngine;

// Owns the world side of discarding. Inventory removal is committed only after
// a valid pickup representation has been prepared at a free nearby position.
[DisallowMultipleComponent]
public sealed class InventoryWorldDropper : MonoBehaviour
{
    [SerializeField] private WorldItem[] prefabs;

    private static readonly Vector2[] DropDirections = {
        Vector2.up, new Vector2(1f, 1f).normalized, new Vector2(-1f, 1f).normalized,
        Vector2.right, Vector2.left, new Vector2(1f, -1f).normalized, new Vector2(-1f, -1f).normalized,
        Vector2.down
    };
    private readonly RaycastHit[] castHits = new RaycastHit[32];
    private readonly Collider[] landingHits = new Collider[32];

    public DroppedItemStack LastDropped { get; private set; }

    public bool CanDrop(PlayerInventory inventory, long placementId, out string reason)
    {
        return TryPrepare(inventory, placementId, out _, out _, out _, out _, out _, out _, out reason);
    }

    public bool TryDrop(PlayerInventory inventory, long placementId, out string reason)
    {
        if (!TryPrepare(inventory, placementId, out InventoryPlacement placement, out WorldItem prefab,
            out PlayerInteractor actor, out Vector3 position, out Quaternion rotation, out var geometry, out reason))
            return false;

        GameObject preparedRoot = null;
        DroppedItemStack preparedStack = null;
        bool removalAttempted = false;
        try
        {
            preparedRoot = new GameObject("Dropped_" + placement.Item.id);
            preparedRoot.SetActive(false);
            preparedRoot.transform.SetPositionAndRotation(position, rotation);
            preparedStack = preparedRoot.AddComponent<DroppedItemStack>();
            preparedStack.Initialize(prefab, placement.Count, actor, placement.RemainingUses, geometry);
            preparedStack.Preview.ReadyAt = placement.ReadyAt;

            // Object creation can invoke other components. Revalidate the exact
            // placement before the inventory transaction is allowed to commit.
            if (!inventory.isActiveAndEnabled || !ReferenceEquals(InventoryProvider.Current, inventory) ||
                !inventory.TryGetPlacement(placementId, out InventoryPlacement current) ||
                !current.Equals(placement) || !inventory.CanDiscardPlacement(placementId))
            {
                RemovePrepared(preparedRoot);
                reason = "아이템 상태가 바뀌었어요. 다시 끌어 주세요.";
                return false;
            }

            removalAttempted = true;
            if (!inventory.TryDiscardPlacement(placementId, out _))
            {
                RemovePrepared(preparedRoot);
                reason = "지금은 이 아이템을 버릴 수 없어요.";
                return false;
            }
        }
        catch (Exception exception)
        {
            // A listener can throw after inventory removal has committed. Keep
            // the prepared world stack in that case so no units disappear.
            bool committed = removalAttempted && inventory != null &&
                !inventory.TryGetPlacement(placementId, out _);
            if (committed && preparedStack != null && preparedStack.Preview != null)
            {
                Publish(preparedStack);
                Debug.LogException(exception, this);
                reason = "아이템을 바닥에 내려놓았어요.";
                return true;
            }
            RemovePrepared(preparedRoot);
            Debug.LogException(exception, this);
            reason = "아이템을 내려놓지 못했어요. 다시 시도해 주세요.";
            return false;
        }

        Publish(preparedStack);
        reason = "아이템을 바닥에 내려놓았어요.";
        return true;
    }

    private void Publish(DroppedItemStack stack)
    {
        LastDropped = stack;
        stack.gameObject.SetActive(true);
        Physics.SyncTransforms();
    }

    private static void RemovePrepared(GameObject prepared)
    {
        if (prepared == null) return;
        prepared.SetActive(false);
        Destroy(prepared);
    }

    private bool TryPrepare(PlayerInventory inventory, long placementId, out InventoryPlacement placement,
        out WorldItem prefab, out PlayerInteractor actor, out Vector3 position, out Quaternion rotation,
        out (Vector3 scale, float groundOffset)[] geometry, out string reason)
    {
        geometry = null;
        placement = default;
        prefab = null;
        actor = null;
        position = default;
        rotation = Quaternion.identity;
        reason = "아이템을 찾을 수 없어요.";
        if (inventory == null || !inventory.isActiveAndEnabled ||
            !ReferenceEquals(InventoryProvider.Current, inventory) ||
            !inventory.TryGetPlacement(placementId, out placement) || placement.Item == null || placement.Count < 1)
            return false;
        if (!inventory.CanDiscardPlacement(placementId))
        {
            reason = "작은 가방 밖의 아이템을 먼저 옮겨 주세요.";
            return false;
        }
        actor = inventory.GetComponent<PlayerInteractor>();
        if (actor == null && ReferenceEquals(InventoryProvider.Current, inventory))
            actor = FindFirstObjectByType<PlayerInteractor>();
        if (actor == null || !actor.isActiveAndEnabled)
        {
            reason = "아이템을 내려놓을 플레이어가 없어요.";
            return false;
        }
        if (!TryFindPrefab(placement.Item, out prefab) ||
            !TryGetDropGeometry(prefab, placement, out geometry, out Bounds bounds, out Bounds pickupBounds))
        {
            reason = "이 아이템의 월드 모델이 연결되지 않았어요.";
            return false;
        }
        if (!TryFindPosition(actor, bounds, pickupBounds, out position, out rotation))
        {
            reason = "주변에 아이템을 놓을 공간이 없어요.";
            return false;
        }
        reason = "놓으면 바닥에 버려요.";
        return true;
    }

    internal bool TryFindPrefab(ItemData item, out WorldItem prefab)
    {
        if (item is TownFishItem fish && fish.pickup != null && fish.pickup.Item == item)
        {
            prefab = fish.pickup;
            return true;
        }
        if (item is RaidUtilityItemData utility && utility.pickup != null && utility.pickup.Item == item)
        {
            prefab = utility.pickup;
            return true;
        }
        prefab = null;
        if (prefabs == null) return false;
        foreach (var candidate in prefabs)
        {
            if (candidate == null || candidate.Item != item) continue;
            if (prefab != null && prefab != candidate) return false;
            prefab = candidate;
        }
        if (prefab == null || prefab.transform.Find("Model_TEMP") == null) return false;
        var pickup = prefab.GetComponent<BoxCollider>();
        return pickup != null && pickup.enabled && pickup.isTrigger;
    }

    private static bool TryGetDropGeometry(WorldItem prefab, InventoryPlacement placement,
        out (Vector3 scale, float groundOffset)[] geometry, out Bounds bounds, out Bounds pickupBounds)
    {
        if (prefab.GetComponent<BoxCollider>() == null)
        {
            geometry = null;
            bounds = pickupBounds = default;
            return false;
        }

        geometry = new (Vector3 scale, float groundOffset)[placement.Count];
        bounds = pickupBounds = default;
        for (int i = 0; i < geometry.Length; i++)
        {
            var scale = prefab.ScaleForWorldSize(placement.WorldSizeAt(i));
            if (!TryGetModelBounds(prefab, scale, out var body)) return false;
            var pickup = GetPickupBounds(prefab, scale);
            float groundOffset = -body.min.y;
            geometry[i] = (scale, groundOffset);
            body.center += Vector3.up * groundOffset;
            pickup.center += Vector3.up * groundOffset;

            // Every unit uses this landing point as the stack exposes its next pickup.
            if (i == 0)
            {
                bounds = body;
                pickupBounds = pickup;
            }
            else
            {
                bounds.Encapsulate(body);
                pickupBounds.Encapsulate(pickup);
            }
        }
        return true;
    }

    private static Bounds GetPickupBounds(WorldItem prefab, Vector3 scale)
    {
        var pickup = prefab.GetComponent<BoxCollider>();
        Matrix4x4 pose = Matrix4x4.TRS(Vector3.zero, prefab.transform.localRotation, scale);
        Vector3 extents = pickup.size * .5f;
        Vector3 x = pose.MultiplyVector(new Vector3(extents.x, 0f, 0f));
        Vector3 y = pose.MultiplyVector(new Vector3(0f, extents.y, 0f));
        Vector3 z = pose.MultiplyVector(new Vector3(0f, 0f, extents.z));
        Vector3 size = new Vector3(
            Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
            Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
            Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)) * 2f;
        return new Bounds(pose.MultiplyPoint3x4(pickup.center), size);
    }

    private static bool TryGetModelBounds(WorldItem prefab, Vector3 scale, out Bounds bounds)
    {
        bounds = default;
        var model = prefab.transform.Find("Model_TEMP");
        bool found = false;
        Matrix4x4 rootPose = Matrix4x4.TRS(Vector3.zero, prefab.transform.localRotation, scale);
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Matrix4x4 matrix = rootPose * prefab.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            Bounds local = renderer.localBounds;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3(x, y, z));
                        Vector3 point = matrix.MultiplyPoint3x4(corner);
                        if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                        else bounds.Encapsulate(point);
                    }
        }
        return found && bounds.size.sqrMagnitude > .0001f;
    }

    private bool TryFindPosition(PlayerInteractor actor, Bounds bounds, Bounds pickupBounds, out Vector3 position,
        out Quaternion rotation)
    {
        Physics.SyncTransforms();
        Vector3 forward = Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .5f) forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        rotation = Quaternion.LookRotation(forward, Vector3.up);
        Vector3 feet = actor.transform.position;
        float bodyRadius = .18f;
        if (actor.TryGetComponent(out CharacterController character) && character.enabled)
        {
            Bounds body = character.bounds;
            feet = new Vector3(body.center.x, body.min.y, body.center.z);
            bodyRadius = Mathf.Min(body.extents.x, body.extents.z);
        }

        const float preferredDistance = 1.35f;
        float itemRadius = Mathf.Max(Mathf.Abs(bounds.center.x) + bounds.extents.x,
            Mathf.Abs(bounds.center.z) + bounds.extents.z);
        float nearDistance = Mathf.Max(.7f, bodyRadius + itemRadius + .05f);
        float startDistance = Mathf.Max(preferredDistance, nearDistance);
        Vector3 modelOffset = rotation * bounds.center;
        Vector3 flatModelOffset = Vector3.ProjectOnPlane(modelOffset, Vector3.up);
        Vector3 pickupOffset = rotation * pickupBounds.center;
        for (int ring = 0; ring < 3; ring++)
        {
            float distance = ring == 0 ? startDistance : ring == 1 ? nearDistance : startDistance + .55f;
            if (ring == 1 && Mathf.Approximately(distance, startDistance)) continue;

            foreach (Vector2 direction in DropDirections)
            {
                Vector3 target = feet + (right * direction.x + forward * direction.y) * distance;
                if (!TryFindGround(actor.transform, target, out Vector3 ground)) continue;
                Vector3 candidate = ground + Vector3.up * (.03f - bounds.min.y);
                Vector3 landingCenter = candidate + modelOffset;
                Vector3 carryCenter = feet + Vector3.up * (landingCenter.y - ground.y);
                if (!HasClearPath(actor.transform, feet, ground + flatModelOffset, bounds, bodyRadius) ||
                    IsLandingBlocked(landingCenter, bounds.extents, rotation, pickupsOnly: false) ||
                    IsLandingBlocked(candidate + pickupOffset, pickupBounds.extents, rotation, pickupsOnly: true) ||
                    !HasItemClearance(actor.transform, carryCenter, landingCenter, bounds.extents, rotation))
                    continue;

                position = candidate;
                return true;
            }
        }
        position = default;
        return false;
    }

    private bool HasClearPath(Transform actor, Vector3 feet, Vector3 ground, Bounds bounds, float bodyRadius)
    {
        Vector3 travel = ground - feet;
        Vector3 horizontal = Vector3.ProjectOnPlane(travel, Vector3.up);
        if (horizontal.sqrMagnitude < .0001f) return false;

        // A low, narrow sweep starts inside the player's footprint. Its width
        // still catches obstacle corners that a ray through the center can miss.
        float halfHeight = Mathf.Max(.08f, bounds.extents.y);
        float halfWidth = Mathf.Min(Mathf.Max(.025f, Mathf.Max(bounds.extents.x, bounds.extents.z)), bodyRadius * .65f);
        var halfSize = new Vector3(halfWidth, halfHeight, .02f);
        Vector3 start = feet + Vector3.up * (halfHeight + .055f);
        float distance = travel.magnitude;
        int count = Physics.BoxCastNonAlloc(start, halfSize, travel / distance, castHits,
            Quaternion.LookRotation(horizontal), distance, ~0, QueryTriggerInteraction.Ignore);
        if (count == castHits.Length) return false;
        for (int i = 0; i < count; i++)
            if (!castHits[i].collider.transform.IsChildOf(actor)) return false;
        return true;
    }

    private bool HasItemClearance(Transform actor, Vector3 carryCenter, Vector3 landingCenter,
        Vector3 extents, Quaternion rotation)
    {
        // Sweep the full item back from the clear landing. A player standing
        // close to a prop may graze its near face at the end of this sweep.
        Vector3 travel = carryCenter - landingCenter;
        float distance = travel.magnitude;
        int count = Physics.BoxCastNonAlloc(landingCenter, extents, travel / distance, castHits,
            rotation, distance, ~0, QueryTriggerInteraction.Ignore);
        if (count == castHits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = castHits[i];
            if (hit.collider.transform.IsChildOf(actor)) continue;
            if (hit.distance <= 0f || Vector3.Dot(carryCenter - hit.point, hit.normal) < -.01f) return false;
        }
        return true;
    }

    private bool IsLandingBlocked(Vector3 center, Vector3 extents, Quaternion rotation, bool pickupsOnly)
    {
        // The pickup trigger can extend farther than the rendered model.
        int count = Physics.OverlapBoxNonAlloc(center, extents + Vector3.one * .01f, landingHits, rotation, ~0,
            QueryTriggerInteraction.Collide);
        if (count == landingHits.Length) return true;
        for (int i = 0; i < count; i++)
        {
            Collider collider = landingHits[i];
            if ((!pickupsOnly && !collider.isTrigger) || collider.GetComponentInParent<WorldItem>() != null)
                return true;
        }
        return false;
    }

    private bool TryFindGround(Transform actor, Vector3 target, out Vector3 ground)
    {
        float nearest = float.PositiveInfinity;
        ground = default;
        int count = Physics.RaycastNonAlloc(target + Vector3.up * 1.5f, Vector3.down, castHits, 3f, ~0,
            QueryTriggerInteraction.Ignore);
        if (count == castHits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = castHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(actor) ||
                hit.collider is CharacterController || hit.normal.y < .65f ||
                Mathf.Abs(hit.point.y - target.y) > .75f || hit.distance >= nearest) continue;
            nearest = hit.distance;
            ground = hit.point;
        }
        return nearest < float.PositiveInfinity;
    }
}
