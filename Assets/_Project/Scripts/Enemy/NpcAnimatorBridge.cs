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
    [SerializeField, Tooltip("Allow authored stair states and per-activity travel states.")]
    private bool useRoutineMovementClips;
    [Header("Generic rig bones")]
    [SerializeField] private Transform rightUpperArm;
    [SerializeField] private Transform rightForearm;
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform head;

    private string current;
    private string stairClip;
    private NpcNativeLocomotion nativeLocomotion;
    private Transform hips;
    private Vector3 modelRestPosition;
    private Vector3 lastPosition;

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
            nativeLocomotion = animator.GetBehaviour<NpcNativeLocomotion>();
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
        lastPosition = transform.position;
        stairClip = null;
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
        Vector3 from = lastPosition;
        lastPosition = brain.transform.position;
        if (brain.IsAcornStunned)
        {
            animator.speed = 0f;
            return;
        }
        if (useRoutineMovementClips)
        {
            string key = brain.AnimationKey;
            if (key is not ("Walk" or "Run")) stairClip = null;
            else if (brain.Speed > 0.01f)
            {
                int direction = HouseNavigation.Current != null
                    ? HouseNavigation.Current.StairTravelDirection(from, lastPosition) : 0;
                stairClip = direction > 0 ? "StairUp" : direction < 0 ? "StairDown" : null;
            }
            Play(key);
        }

        float authoredSpeed = current switch
        {
            "Walk" => walkClipSpeed,
            "StairUp" => 0.55f,
            "StairDown" => 0.50f,
            "CarryDishes" => 0.46f,
            _ => 0f
        };
        if (authoredSpeed <= 0f) animator.speed = 1f;
        else if (brain.IsPausingForAttention || (current != "Walk" && brain.Speed <= 0.01f)) animator.speed = 0f;
        else animator.speed = Mathf.Clamp(brain.Speed / authoredSpeed, 0.5f, current == "Walk" ? 2.3f : 3f);
    }

    private void LateUpdate()
    {
        if (animator == null || brain == null) return;
        animator.transform.localPosition = modelRestPosition;
        if (nativeLocomotion != null) nativeLocomotion.ApplyPose(animator, Time.deltaTime);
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
        string previous = current;
        current = state;
        if (startInPose)
        {
            animator.Play(state, 0, 0f);
            return;
        }

        float blend = key == "Attack" ? Mathf.Min(crossFade, AttackCrossFade) : crossFade;
        if (nativeLocomotion != null && nativeLocomotion.TryPlay(animator, previous, state, blend)) return;
        animator.CrossFadeInFixedTime(state, blend, 0);
    }

    private string Resolve(string key)
    {
        if (useRoutineMovementClips && brain != null)
        {
            if (key == "Walk" || (key == "Idle" && brain.IsArrivingAtActivity))
            {
                string travel = brain.Target != null ? brain.Target.MoveAnimationKey : null;
                if (HasState(travel)) return travel;
            }
            if ((key is "Walk" or "Run") && HasState(stairClip)) return stairClip;
        }
        if (HasState(key)) return key;
        if (key == "Run") return "Walk";
        if (key == "Attack" || key == "HoldSquirrel" || key == "ThrowSquirrel") return "Stand_Tools";
        if (key == "LookAround") return "Stand_LookWindow";
        var posture = brain != null ? brain.Posture : NpcPosture.Stand;
        return posture == NpcPosture.Sit ? "Sit_TV" : posture == NpcPosture.Lie ? "Lie_Sleep" : "Idle";
    }

    private bool HasState(string key) => !string.IsNullOrEmpty(key) && animator.HasState(0, Animator.StringToHash(key));
}
