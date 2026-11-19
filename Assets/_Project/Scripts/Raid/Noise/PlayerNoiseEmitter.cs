using UnityEngine;

// Connects the squirrel's existing noise sources to NoiseBus so house NPCs can hear them:
//  - an item going into the inventory: PlayerInteractor.OnPickedUp (raised after inventory.TryAdd succeeds)
//    with the item's ItemData.noiseOnPickup ("noise is the price": acorn 1 ... jukebox 25)
//  - footsteps: ItemEquipment.OnMovementNoise (one per step; quiet/squeaky shoes already scale it)
// The NPC side (NpcBrain.Hearing) judges each noise by loudness, distance and walls, and comes to check a loud one.
[DisallowMultipleComponent]
public sealed class PlayerNoiseEmitter : MonoBehaviour
{
    [SerializeField, Min(0f), Tooltip("Noise sent per pickup = ItemData.noiseOnPickup x this.")]
    private float pickupScale = 1f;
    [SerializeField, Min(0f), Tooltip("Noise sent per footstep = ItemEquipment noise (1 = normal shoes) x this.")]
    private float footstepScale = 0.08f;
    [SerializeField, Tooltip("Dev only: show the last pickup noise on screen.")]
    private bool showDebugHud;

    private PlayerInteractor interactor;
    private ItemEquipment equipment;
    private string lastText = "-";
    private float lastAt = float.NegativeInfinity;

    private void Awake()
    {
        interactor = GetComponent<PlayerInteractor>();
        equipment = GetComponent<ItemEquipment>();
    }

    private void OnEnable()
    {
        if (interactor == null) interactor = GetComponent<PlayerInteractor>();
        if (equipment == null) equipment = GetComponent<ItemEquipment>();
        if (interactor != null) interactor.OnPickedUp += HandlePickedUp;
        if (equipment != null) equipment.OnMovementNoise += HandleFootstep;
    }

    private void OnDisable()
    {
        if (interactor != null) interactor.OnPickedUp -= HandlePickedUp;
        if (equipment != null) equipment.OnMovementNoise -= HandleFootstep;
    }

    private void HandlePickedUp(ItemData item)
    {
        if (item == null) return;
        float loudness = item.noiseOnPickup * pickupScale;
        NoiseBus.Emit(transform.position, loudness, 1f, gameObject, "Pickup");
        lastText = $"{item.displayName} 줍기 소음 {loudness:F1}";
        lastAt = Time.time;
    }

    private void HandleFootstep(Vector3 position, float noise)
    {
        NoiseBus.Emit(position, noise * footstepScale, 1f, gameObject, "Footstep");
    }

    private void OnGUI()
    {
        if (!showDebugHud || Time.time - lastAt > 3f) return;
        GUI.Box(new Rect(10, 240, 260, 24), "TEMP " + lastText);
    }
}
