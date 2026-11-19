using UnityEngine;

// One thing the NPC can do in a room ("smart object"). The transform is where the NPC stands (or sits /
// lies), facing the look target. Data lives here so the room can be tuned in the inspector.
[DisallowMultipleComponent]
public sealed class ActivitySpot : MonoBehaviour
{
    [SerializeField] private string activityId = "Activity";
    [SerializeField, Tooltip("Animator state / clip key, e.g. Sit_TV, Cook, Toilet. See ANIMATION_SPEC.")]
    private string animationKey = "Idle";
    [SerializeField] private NpcPosture posture = NpcPosture.Stand;
    [SerializeField] private Vector3 lookTarget;
    [SerializeField] private Vector2 durationRange = new Vector2(8f, 16f);
    [SerializeField] private NeedEffect[] effects = new NeedEffect[0];
    [SerializeField, Min(0f), Tooltip("Seconds before this spot is attractive again.")]
    private float cooldown = 90f;
    [SerializeField, Range(0f, 1f), Tooltip("Chance to do another activity in the same room afterwards.")]
    private float chainChance = 0.5f;
    [SerializeField] private Transform furniture;
    [SerializeField] private Vector3 furnitureFacing = Vector3.forward;
    [SerializeField] private bool alignSeat;
    [SerializeField] private Vector3 localSeat;

    private float availableAt;

    public RoomZone Room { get; internal set; }
    public string ActivityId => activityId;
    public string AnimationKey => animationKey;
    public NpcPosture Posture => posture;
    public Vector3 LookTarget => furniture != null
        ? transform.position + Vector3.ProjectOnPlane(furniture.TransformDirection(furnitureFacing), Vector3.up).normalized * 2f
        : lookTarget;
    public bool HasSeat => alignSeat && furniture != null;
    public Vector3 SeatPosition => furniture.TransformPoint(localSeat);
    public Vector2 DurationRange => durationRange;
    public NeedEffect[] Effects => effects;
    public float ChainChance => chainChance;
    public bool Occupied { get; internal set; }

    public void Configure(string id, string animKey, NpcPosture pose, Vector3 look, Vector2 duration,
        NeedEffect[] needEffects, float cooldownSeconds, float chain)
    {
        activityId = id; animationKey = animKey; posture = pose; lookTarget = look;
        durationRange = duration; effects = needEffects; cooldown = cooldownSeconds; chainChance = chain;
    }

    public bool IsCoolingDown(float now) => now < availableAt;
    public float CooldownLeft(float now) => Mathf.Max(0f, availableAt - now);
    public void MarkUsed(float now) => availableAt = now + cooldown;

    public void SetFurniturePose(Transform source, Vector3 forward, Vector3 seat, bool seated)
    {
        furniture = source;
        furnitureFacing = source.InverseTransformDirection(forward.normalized);
        localSeat = source.InverseTransformPoint(seat);
        alignSeat = seated;
    }

    // How much this activity helps right now, given the NPC's needs.
    public float NeedValue(NpcNeeds needs)
    {
        float value = 0f;
        foreach (var e in effects)
            value += needs.Urgency(e.need) * Mathf.Min(e.perSecond, 6f);
        return value;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = posture == NpcPosture.Lie ? new Color(0.6f, 0.4f, 1f) : posture == NpcPosture.Sit ? new Color(1f, 0.7f, 0.2f) : new Color(0.3f, 1f, 0.4f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.05f, 0.18f);
        Gizmos.DrawLine(transform.position + Vector3.up * 1.2f, lookTarget);
    }
}
