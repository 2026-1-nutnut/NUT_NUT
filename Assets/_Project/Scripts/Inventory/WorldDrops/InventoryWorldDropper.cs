using System;
using UnityEngine;

// Owns the world side of discarding. Inventory removal is committed only after
// a valid pickup representation has been prepared at a free nearby position.
[DisallowMultipleComponent]
public sealed class InventoryWorldDropper : MonoBehaviour
{
    [SerializeField] private WorldItem[] prefabs;

    private static readonly Vector2[] DropOffsets = {
        new Vector2(0f, 1.35f),
        new Vector2(.95f, .95f),
        new Vector2(-.95f, .95f),
        new Vector2(1.35f, 0f),
        new Vector2(-1.35f, 0f),
        new Vector2(.95f, -.95f),
        new Vector2(-.95f, -.95f),
        new Vector2(0f, -1.35f)
    };

    public DroppedItemStack LastDropped { get; private set; }

    public bool CanDrop(PlayerInventory inventory, long placementId, out string reason)
    {
        return TryPrepare(inventory, placementId, out _, out _, out _, out _, out _, out reason);
    }

    public bool TryDrop(PlayerInventory inventory, long placementId, out string reason)
    {
        if (!TryPrepare(inventory, placementId, out InventoryPlacement placement, out WorldItem prefab,
            out PlayerInteractor actor, out Vector3 position, out Quaternion rotation, out reason)) return false;

        GameObject preparedRoot = null;
        DroppedItemStack preparedStack = null;
        bool removalAttempted = false;
        try
        {
            preparedRoot = new GameObject("Dropped_" + placement.Item.id);
            preparedRoot.SetActive(false);
            preparedRoot.transform.SetPositionAndRotation(position, rotation);
            preparedStack = preparedRoot.AddComponent<DroppedItemStack>();
            preparedStack.Initialize(prefab, placement.Count, actor);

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
        out string reason)
    {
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
        if (!TryFindPrefab(placement.Item, out prefab) || !TryGetModelBounds(prefab, out Bounds bounds))
        {
            reason = "이 아이템의 월드 모델이 연결되지 않았어요.";
            return false;
        }
        if (!TryFindPosition(actor, bounds, GetPickupBounds(prefab), out position, out rotation))
        {
            reason = "주변에 아이템을 놓을 공간이 없어요.";
            return false;
        }
        reason = "놓으면 바닥에 버려요.";
        return true;
    }

    internal bool TryFindPrefab(ItemData item, out WorldItem prefab)
    {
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

    private static Bounds GetPickupBounds(WorldItem prefab)
    {
        var pickup = prefab.GetComponent<BoxCollider>();
        Matrix4x4 pose = Matrix4x4.TRS(Vector3.zero, prefab.transform.localRotation, prefab.transform.localScale);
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

    private static bool TryGetModelBounds(WorldItem prefab, out Bounds bounds)
    {
        bounds = default;
        var model = prefab.transform.Find("Model_TEMP");
        bool found = false;
        Matrix4x4 rootPose = Matrix4x4.TRS(Vector3.zero, prefab.transform.localRotation, prefab.transform.localScale);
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

    private static bool TryFindPosition(PlayerInteractor actor, Bounds bounds, Bounds pickupBounds, out Vector3 position,
        out Quaternion rotation)
    {
        Vector3 forward = Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .5f) forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        rotation = Quaternion.LookRotation(forward, Vector3.up);
        Vector3 feet = actor.transform.position;
        if (actor.TryGetComponent(out CharacterController character) && character.enabled)
            feet.y = character.bounds.min.y;
        foreach (Vector2 offset in DropOffsets)
        {
            Vector3 target = feet + right * offset.x + forward * offset.y;
            if (!TryFindGround(actor, target, out Vector3 ground)) continue;
            Vector3 candidate = ground + Vector3.up * (.03f - bounds.min.y);
            Vector3 center = candidate + rotation * bounds.center;
            Vector3 extents = bounds.extents + Vector3.one * .01f;
            bool blocked = false;
            foreach (var collider in Physics.OverlapBox(center, extents, rotation, ~0, QueryTriggerInteraction.Collide))
            {
                if (collider == null || !collider.enabled) continue;
                if (collider.isTrigger && collider.GetComponentInParent<WorldItem>() == null) continue;
                blocked = true;
                break;
            }
            if (blocked) continue;
            // Pickup triggers may extend beyond the visible mesh. Keep their
            // complete footprint clear of existing pickup objects as well.
            foreach (var collider in Physics.OverlapBox(candidate + rotation * pickupBounds.center,
                pickupBounds.extents + Vector3.one * .01f, rotation, ~0, QueryTriggerInteraction.Collide))
            {
                if (collider != null && collider.enabled && collider.GetComponentInParent<WorldItem>() != null)
                {
                    blocked = true;
                    break;
                }
            }
            if (blocked) continue;
            position = candidate;
            return true;
        }
        position = default;
        return false;
    }

    private static bool TryFindGround(PlayerInteractor actor, Vector3 target, out Vector3 ground)
    {
        float nearest = float.PositiveInfinity;
        ground = default;
        foreach (var hit in Physics.RaycastAll(target + Vector3.up * 1.5f, Vector3.down, 3f, ~0,
            QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(actor.transform) ||
                hit.collider is CharacterController || hit.normal.y < .65f ||
                Mathf.Abs(hit.point.y - target.y) > .75f || hit.distance >= nearest) continue;
            nearest = hit.distance;
            ground = hit.point;
        }
        return nearest < float.PositiveInfinity;
    }
}
