using UnityEngine;

// Connects the squirrel's existing noise sources to NoiseBus so house NPCs can hear them:
//  - an item going into the inventory: PlayerInteractor.OnPickedUp (raised after inventory.TryAdd succeeds)
//    with the item's ItemData.noiseOnPickup ("noise is the price": acorn 1 ... jukebox 25)
//  - grounded footsteps: ItemEquipment.OnMovementNoise, with a further reduction while sneaking
//  - jump takeoff and movement while climbing
// The NPC side (NpcBrain.Hearing) judges each noise by loudness, distance and walls, and comes to check a loud one.
[DisallowMultipleComponent]
public sealed class PlayerNoiseEmitter : MonoBehaviour
{
    private const float ClimbStepDistance = 0.8f;

    [SerializeField, Min(0f), Tooltip("Scales audible pickup loudness. Raid alert uses the item's original value.")]
    private float pickupScale = 1f;
    [SerializeField, Min(0f), Tooltip("Loudness of a normal grounded footstep before footwear modifiers.")]
    private float footstepScale = 3.5f;
    [SerializeField, Range(0f, 1f), Tooltip("Fraction of footstep loudness while sneaking.")]
    private float sneakFootstepMultiplier = 0.55f;
    [SerializeField, Min(0f), Tooltip("Loudness when a jump starts.")]
    private float jumpLoudness = 4f;
    [SerializeField, Min(0f), Tooltip("Loudness of a movement step while climbing.")]
    private float climbLoudness = 1f;
    [SerializeField, Tooltip("Dev only: show the last pickup noise on screen.")]
    private bool showDebugHud;

    private PlayerInteractor interactor;
    private ItemEquipment equipment;
    private PlayerController player;
    private float distanceToClimbNoise;
    private string lastText = "-";
    private float lastAt = float.NegativeInfinity;

    private void Awake()
    {
        interactor = GetComponent<PlayerInteractor>();
        equipment = GetComponent<ItemEquipment>();
        player = GetComponent<PlayerController>();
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
        NoiseBus.Emit(transform.position, loudness, 1f, gameObject, "Pickup", item.noiseOnPickup);
        lastText = $"{item.displayName} 줍기 소음 {loudness:F1}";
        lastAt = Time.time;
    }

    private void HandleFootstep(Vector3 position, float noise)
    {
        if (player != null && !player.IsGrounded) return;

        float loudness = noise * footstepScale;
        if (player != null && player.IsQuiet)
            loudness *= sneakFootstepMultiplier;
        NoiseBus.Emit(position, loudness, 1f, gameObject, "Footstep");
    }

    internal void EmitJump()
    {
        if (isActiveAndEnabled)
            NoiseBus.Emit(transform.position, jumpLoudness, 1f, gameObject, "Jump");
    }

    internal void ResetClimbNoise() => distanceToClimbNoise = 0f;

    internal void RecordClimbMovement(float distance)
    {
        if (!isActiveAndEnabled || !(distance > 0f) || float.IsInfinity(distance)) return;

        distanceToClimbNoise -= distance;
        if (distanceToClimbNoise > 0f) return;

        NoiseBus.Emit(transform.position, climbLoudness, 1f, gameObject, "Climb");
        distanceToClimbNoise = ClimbStepDistance - Mathf.Repeat(-distanceToClimbNoise, ClimbStepDistance);
    }

    private void OnGUI()
    {
        if (!showDebugHud || Time.time - lastAt > 3f) return;
        GUI.Box(new Rect(10, 240, 260, 24), "TEMP " + lastText);
    }
}
