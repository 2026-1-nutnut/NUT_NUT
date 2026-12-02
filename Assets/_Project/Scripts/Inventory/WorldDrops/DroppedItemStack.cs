using System;
using UnityEngine;

// One visible WorldItem represents a discarded stack. Existing pickup input
// removes one unit at a time and supplies the next preview at the same point.
[DisallowMultipleComponent]
public sealed class DroppedItemStack : MonoBehaviour
{
    [SerializeField] private WorldItem worldPrefab;
    [SerializeField] private WorldItem preview;
    [SerializeField] private PlayerInteractor interactor;
    [SerializeField] private int remaining;
    [SerializeField] private bool initialized;
    private PlayerInteractor subscribedInteractor;
    private float retryAt;
    private int remainingUses = -1;
    private (Vector3 scale, float groundOffset)[] unitGeometry;
    private int previewIndex;

    public int Remaining => remaining;
    public ItemData Item => worldPrefab != null ? worldPrefab.Item : null;
    public WorldItem Preview => preview;

    public void Initialize(WorldItem prefab, int count, PlayerInteractor actor, int itemUses = -1) =>
        Initialize(prefab, count, actor, itemUses, null);

    internal void Initialize(WorldItem prefab, int count, PlayerInteractor actor, int itemUses,
        (Vector3 scale, float groundOffset)[] geometry)
    {
        if (initialized) throw new InvalidOperationException("Dropped stack is already initialized.");
        if (prefab == null || prefab.Item == null || prefab.transform.Find("Model_TEMP") == null ||
            count < 1 || actor == null) throw new ArgumentException("Invalid dropped stack configuration.");
        remainingUses = itemUses;
        unitGeometry = geometry;
        WorldItem first = CreatePreview(prefab);
        worldPrefab = prefab;
        preview = first;
        interactor = actor;
        remaining = count;
        initialized = true;
        if (isActiveAndEnabled) BindInteractor();
    }

    private void OnEnable()
    {
        if (initialized) BindInteractor();
    }

    private void OnDisable()
    {
        if (subscribedInteractor != null) subscribedInteractor.OnPickedUp -= OnPickedUp;
        subscribedInteractor = null;
    }

    private void BindInteractor()
    {
        if (subscribedInteractor == interactor) return;
        if (subscribedInteractor != null) subscribedInteractor.OnPickedUp -= OnPickedUp;
        subscribedInteractor = interactor;
        if (subscribedInteractor != null) subscribedInteractor.OnPickedUp += OnPickedUp;
    }

    private void OnPickedUp(ItemData item)
    {
        if (!initialized || remaining <= 0 || preview == null || preview.Item != item || preview.gameObject.activeSelf)
            return;
        remaining--;
        previewIndex++;
        preview = null;
        if (remaining == 0)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        TrySpawnPreview();
    }

    private void LateUpdate()
    {
        if (initialized && remaining > 0 && preview == null && Time.unscaledTime >= retryAt)
            TrySpawnPreview();
    }

    private void TrySpawnPreview()
    {
        try { preview = CreatePreview(worldPrefab); }
        catch (Exception exception)
        {
            // Retain the uncollected quantity if a preview cannot be created.
            retryAt = Time.unscaledTime + 1f;
            Debug.LogException(exception, this);
        }
    }

    private WorldItem CreatePreview(WorldItem prefab)
    {
        var next = Instantiate(prefab, transform, false);
        next.RemainingUses = remainingUses;
        next.name = prefab.name;
        if (unitGeometry == null) next.transform.localPosition = Vector3.zero;
        else
        {
            var unit = unitGeometry[previewIndex];
            next.transform.localScale = unit.scale;
            next.transform.localPosition = Vector3.up * unit.groundOffset;
        }
        return next;
    }
}
