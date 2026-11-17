using UnityEngine;

// A finite stack at one workshop position. Only its current item has a model
// and collider, keeping pickup queries complete and avoiding overlapping art.
[DisallowMultipleComponent]
public sealed class ItemPickupPile_TEMP : MonoBehaviour
{
    [SerializeField, Min(1)] private int totalCount = 50;
    [SerializeField] private WorldItem worldPrefab;
    [SerializeField] private WorldItem preview;
    [SerializeField] private PlayerInteractor interactor;
    [SerializeField] private Vector3 spawnLocalPosition;
    [SerializeField] private Quaternion spawnLocalRotation = Quaternion.identity;
    [SerializeField] private Vector3 spawnLocalScale = Vector3.one;
    [SerializeField, HideInInspector] private int remaining = 50;
    private PlayerInteractor subscribedInteractor;

    public WorldItem Preview => preview;
    public WorldItem WorldPrefab => worldPrefab;
    public ItemData Item => worldPrefab != null ? worldPrefab.Item : preview != null ? preview.Item : null;
    public int TotalCount => totalCount;
    public int Remaining => Application.isPlaying ? remaining : totalCount;

    private void Awake() => remaining = totalCount;

    private void OnEnable()
    {
        if (Application.isPlaying) BindInteractor();
    }

    private void Start() => BindInteractor();

    private void BindInteractor()
    {
        if (interactor == null) interactor = FindFirstObjectByType<PlayerInteractor>();
        if (subscribedInteractor == interactor) return;
        Unsubscribe();
        subscribedInteractor = interactor;
        if (subscribedInteractor != null) subscribedInteractor.OnPickedUp += OnPickedUp;
    }

    private void OnDisable() => Unsubscribe();

    private void Unsubscribe()
    {
        if (subscribedInteractor != null) subscribedInteractor.OnPickedUp -= OnPickedUp;
        subscribedInteractor = null;
    }

    private void OnPickedUp(ItemData item)
    {
        // PlayerInteractor deactivates the collected WorldItem before emitting
        // success. Another pile of the same ItemData must not lose its stock.
        if (remaining <= 0 || preview == null || preview.Item != item || preview.gameObject.activeSelf)
            return;

        remaining--;
        preview = null;
        if (remaining == 0 || worldPrefab == null) return;

        preview = Instantiate(worldPrefab, transform, false);
        preview.name = worldPrefab.name;
        preview.transform.localPosition = spawnLocalPosition;
        preview.transform.localRotation = spawnLocalRotation;
        preview.transform.localScale = spawnLocalScale;
    }

    private void OnValidate() => totalCount = Mathf.Max(1, totalCount);
}
