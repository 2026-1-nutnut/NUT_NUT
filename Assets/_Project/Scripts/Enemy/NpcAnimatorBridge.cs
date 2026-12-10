using UnityEngine;

// Plays NpcBrain's AnimationKey on an Animator whose states are named after the keys (one state per clip,
// no transitions). Missing keys fall back by posture so a new model with fewer clips still works.
[DefaultExecutionOrder(25), DisallowMultipleComponent]
public sealed class NpcAnimatorBridge : MonoBehaviour
{
    private const float AttackCrossFade = 0.08f;
    [SerializeField] private NpcBrain brain;
    [SerializeField] private Animator animator;
    [SerializeField, Min(0f)] private float crossFade = 0.25f;
    [SerializeField, Tooltip("Speed the Walk clip was authored for (m/s).")]
    private float walkClipSpeed = 1.35f;
    [Header("Generic rig bones")]
    [SerializeField] private Transform rightUpperArm;
    [SerializeField] private Transform rightForearm;
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform head;

    private string current;
    private Transform hips;
    private Vector3 modelRestPosition;

    public Vector3 HandPosition => rightHand != null ? rightHand.position :
        transform.position + transform.forward * 0.5f + Vector3.up;
    public Vector3 EyePosition => head != null ? head.position :
        transform.position + Vector3.up * 1.55f;

    private void Awake()
    {
        if (brain == null) brain = GetComponentInParent<NpcBrain>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            modelRestPosition = animator.transform.localPosition;
            if (animator.isHuman)
            {
                rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rightForearm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
            }
        }
    }

    private void OnEnable()
    {
        if (brain != null) brain.OnAnimationKeyChanged += Play;
    }

    private void OnDisable()
    {
        if (brain != null) brain.OnAnimationKeyChanged -= Play;
    }

    private void Start()
    {
        if (brain != null) Play(brain.AnimationKey);
    }

    private void Update()
    {
        if (animator == null || brain == null) return;
        if (brain.IsAcornStunned)
        {
            animator.speed = 0f;
            return;
        }
        animator.speed = current == "Walk" && walkClipSpeed > 0f
            ? brain.IsPausingForAttention ? 0f : Mathf.Clamp(brain.Speed / walkClipSpeed, 0.5f, 2.3f)
            : 1f;
    }

    private void LateUpdate()
    {
        if (animator == null || brain == null) return;
        animator.transform.localPosition = modelRestPosition;
        if (brain.AlignActivityHips && hips != null)
            animator.transform.position += brain.transform.position - hips.position;
        if (!brain.IsHolding) return;
        if (rightUpperArm == null || rightForearm == null || rightHand == null) return;
        var target = brain.transform.position + brain.transform.forward * 0.48f + Vector3.up * 1.18f;
        if (brain.AnimationKey == "ThrowSquirrel")
            target += brain.transform.forward * 0.25f + Vector3.down * 0.25f;
        AimArm(target);
    }

    private void AimArm(Vector3 target)
    {
        var shoulder = rightUpperArm.position;
        float upperLength = Vector3.Distance(shoulder, rightForearm.position);
        float lowerLength = Vector3.Distance(rightForearm.position, rightHand.position);
        var delta = target - shoulder;
        float length = Mathf.Clamp(delta.magnitude, 0.02f, upperLength + lowerLength - 0.001f);
        var direction = delta.normalized;
        var bend = Vector3.ProjectOnPlane(-brain.transform.right - Vector3.up, direction).normalized;
        float along = (upperLength * upperLength - lowerLength * lowerLength + length * length) / (2f * length);
        float perpendicular = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        var elbow = shoulder + direction * along + bend * perpendicular;
        rightUpperArm.rotation = Quaternion.FromToRotation(rightForearm.position - shoulder, elbow - shoulder)
            * rightUpperArm.rotation;
        var endpoint = shoulder + direction * length;
        rightForearm.rotation = Quaternion.FromToRotation(rightHand.position - rightForearm.position,
            endpoint - rightForearm.position) * rightForearm.rotation;
    }

    public void Play(string key)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        string state = Resolve(key);
        if (state == current) return;
        bool startInPose = current == null && brain != null && brain.IsInStartingRoutineActivity;
        current = state;
        if (startInPose)
        {
            animator.Play(state, 0, 0f);
            return;
        }

        float blend = key == "Attack" ? Mathf.Min(crossFade, AttackCrossFade) : crossFade;
        animator.CrossFadeInFixedTime(state, blend, 0);
    }

    private string Resolve(string key)
    {
        if (!string.IsNullOrEmpty(key) && animator.HasState(0, Animator.StringToHash(key))) return key;
        if (key == "Run") return "Walk";
        if (key == "Attack" || key == "HoldSquirrel" || key == "ThrowSquirrel") return "Stand_Tools";
        if (key == "LookAround") return "Stand_LookWindow";
        var posture = brain != null ? brain.Posture : NpcPosture.Stand;
        return posture == NpcPosture.Sit ? "Sit_TV" : posture == NpcPosture.Lie ? "Lie_Sleep" : "Idle";
    }
}
