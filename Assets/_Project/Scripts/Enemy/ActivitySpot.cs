using UnityEngine;

// The transform is the walkable arrival point. AnimationSpot is the authored pose location.
[DisallowMultipleComponent]
public sealed class ActivitySpot : MonoBehaviour
{
    [SerializeField] private string activityId = "Activity";
    [SerializeField, Tooltip("Animator state / clip key, e.g. Sit_TV, Cook, Toilet. See ANIMATION_SPEC.")]
    private string animationKey = "Idle";
    [SerializeField] private NpcPosture posture = NpcPosture.Stand;
    [SerializeField, Tooltip("Position and facing when the activity plays. Place this at ground level for standing, or at the NPC's hips for sitting or lying. An empty field uses this spot's transform.")]
    private Transform animationSpot;
    [SerializeField] private Vector2 durationRange = new Vector2(8f, 16f);
    [SerializeField] private NeedEffect[] effects = new NeedEffect[0];
    [SerializeField, Min(0f), Tooltip("Seconds before this spot is attractive again.")]
    private float cooldown = 90f;
    [SerializeField, Range(0f, 1f), Tooltip("Chance to do another activity in the same room afterwards.")]
    private float chainChance = 0.5f;

    [Header("Activity sequence")]
    [SerializeField] private ActivitySpot followUpActivity;
    [SerializeField, Tooltip("Only approached as the follow-up to another activity.")]
    private bool followUpOnly;
    [SerializeField, Tooltip("Optional Animator state for travel and arrival at this activity.")]
    private string moveAnimationKey;

    [Header("Activity effects")]
    [SerializeField] private GameObject activityEffectPrefab;
    [SerializeField] private Transform effectOrigin;
    [SerializeField] private ActivityEffectBinding[] effectBindings = new ActivityEffectBinding[0];
    [SerializeField] private Color indicatorColor = Color.white;
    [SerializeField] private GameObject completionEffectPrefab;
    [SerializeField] private Transform completionEffectOrigin;
    [SerializeField] private Transform animatedProp;
    [SerializeField] private string animatedPropDriverPath;

    private float availableAt;

    public RoomZone Room { get; internal set; }
    public string ActivityId => activityId;
    public string AnimationKey => animationKey;
    public NpcPosture Posture => posture;
    public bool HasAnimationSpot => animationSpot != null && animationSpot != transform;
    public Vector3 AnimationPosition => HasAnimationSpot ? animationSpot.position : transform.position;
    public Vector3 FacingDirection => Vector3.ProjectOnPlane(
        HasAnimationSpot ? animationSpot.forward : transform.forward, Vector3.up).normalized;
    public Vector2 DurationRange => durationRange;
    public NeedEffect[] Effects => effects;
    public float ChainChance => chainChance;
    public bool Occupied { get; internal set; }
    internal ActivitySpot FollowUpActivity => followUpActivity;
    internal bool FollowUpOnly => followUpOnly;
    internal string MoveAnimationKey => moveAnimationKey;
    // True while a resident is visibly performing this activity (its effect is showing). Props such as a fridge
    // door read this to open and close with the activity.
    public bool IsPresenting => presentingCount > 0;
    private int presentingCount;
    internal void BeginPresenting() => presentingCount++;
    internal void EndPresenting() => presentingCount = Mathf.Max(0, presentingCount - 1);
    internal GameObject ActivityEffectPrefab => activityEffectPrefab;
    internal Transform EffectOrigin => effectOrigin;
    internal ActivityEffectBinding[] EffectBindings => effectBindings;
    internal Color IndicatorColor => indicatorColor;
    internal GameObject CompletionEffectPrefab => completionEffectPrefab;
    internal Transform CompletionEffectOrigin => completionEffectOrigin;
    internal Transform AnimatedProp => animatedProp;
    internal string AnimatedPropDriverPath => animatedPropDriverPath;
    internal bool CanCoverMovementNoise => activityEffectPrefab != null &&
        animationKey is "Stand_WashingDish" or "Sit_TV" or "Stand_Laundry";

    public void Configure(string id, string animKey, NpcPosture pose, Vector2 duration,
        NeedEffect[] needEffects, float cooldownSeconds, float chain)
    {
        activityId = id; animationKey = animKey; posture = pose;
        durationRange = duration; effects = needEffects; cooldown = cooldownSeconds; chainChance = chain;
    }

    public bool IsCoolingDown(float now) => now < availableAt;
    public float CooldownLeft(float now) => Mathf.Max(0f, availableAt - now);
    public void MarkUsed(float now) => availableAt = now + cooldown;

    public void SetAnimationSpot(Transform spot) => animationSpot = spot;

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
        const float radius = 0.28f;
        const int segments = 32;
        var originalColor = Gizmos.color;
        Gizmos.color = posture switch
        {
            NpcPosture.Lie => new Color(0.6f, 0.4f, 1f),
            NpcPosture.Sit => new Color(1f, 0.7f, 0.2f),
            _ => new Color(0.3f, 1f, 0.4f)
        };

        // Keep the marker above the floor so it stays visible at the spot's position.
        Vector3 center = transform.position + Vector3.up * 0.04f;
        Vector3 previous = center + Vector3.right * radius;
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * (2f * Mathf.PI / segments);
            Vector3 next = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            Gizmos.DrawLine(previous, next);
            previous = next;
        }

        Gizmos.DrawSphere(center, 0.035f);
        Vector3 poseCenter = center;
        if (HasAnimationSpot)
        {
            poseCenter = AnimationPosition + Vector3.up * 0.04f;
            var markerColor = Gizmos.color;
            Gizmos.color = new Color(markerColor.r, markerColor.g, markerColor.b, 0.45f);
            Gizmos.DrawLine(center, poseCenter);
            Gizmos.color = markerColor;
            Gizmos.DrawWireCube(poseCenter, Vector3.one * 0.14f);
        }

        Vector3 facing = FacingDirection;
        if (facing.sqrMagnitude > 0f)
        {
            Vector3 tip = poseCenter + facing * (radius + 0.2f);
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            Vector3 arrowBase = tip - facing * 0.1f;
            Gizmos.DrawLine(poseCenter, tip);
            Gizmos.DrawLine(tip, arrowBase + right * 0.055f);
            Gizmos.DrawLine(tip, arrowBase - right * 0.055f);
        }
        Gizmos.color = originalColor;
    }
}
