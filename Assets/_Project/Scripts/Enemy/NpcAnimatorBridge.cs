using UnityEngine;

// Plays NpcBrain's AnimationKey on an Animator whose states are named after the keys (one state per clip,
// no transitions). Missing keys fall back by posture so a new model with fewer clips still works.
[DefaultExecutionOrder(25), DisallowMultipleComponent]
public sealed class NpcAnimatorBridge : MonoBehaviour
{
    [SerializeField] private NpcBrain brain;
    [SerializeField] private Animator animator;
    [SerializeField, Min(0f)] private float crossFade = 0.25f;
    [SerializeField, Tooltip("Speed the Walk clip was authored for (m/s).")]
    private float walkClipSpeed = 1.35f;

    private string current;
    private Transform rightUpperArm, rightForearm, rightHand, chest, hips, head;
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
                chest = animator.GetBoneTransform(HumanBodyBones.Spine);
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
        if (!brain.IsGrabbing && !brain.IsHolding) return;
        if (rightUpperArm == null || rightForearm == null || rightHand == null) return;
        Vector3 target;
        if (brain.IsGrabbing)
        {
            float reach = brain.GrabReach;
            float preparation = brain.GrabPreparation;
            var aim = brain.GrabTarget;
            float height = aim.y - brain.transform.position.y;
            float low = Mathf.Clamp01((1.0f - height) / 0.85f);
            animator.transform.localPosition = modelRestPosition + Vector3.down * ((0.24f * preparation + 0.62f * reach) * low);
            if (chest != null) chest.rotation *= Quaternion.Euler((20f * preparation + 40f * reach) * low, 0, 0);
            var pullBack = rightUpperArm.position + brain.transform.right * 0.27f -
                           brain.transform.forward * 0.22f - Vector3.up * 0.18f;
            target = Vector3.Lerp(Vector3.Lerp(rightHand.position, aim, reach), pullBack, preparation);
        }
        else
        {
            target = brain.transform.position + brain.transform.forward * 0.48f + Vector3.up * 1.18f;
            if (brain.AnimationKey == "ThrowSquirrel")
                target += brain.transform.forward * 0.25f + Vector3.down * 0.25f;
        }
        AimArm(target);
        if (brain.IsGrabbing) brain.SampleGrabHand(rightForearm.position, rightHand.position);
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
        current = state;
        animator.CrossFadeInFixedTime(state, crossFade, 0);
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
