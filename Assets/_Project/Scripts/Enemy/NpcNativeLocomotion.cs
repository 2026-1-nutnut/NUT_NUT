using UnityEngine;

// Supplies the original transform poses for locomotion on controllers whose
// activity and combat states still need a Humanoid avatar.
public sealed class NpcNativeLocomotion : StateMachineBehaviour
{
    private static readonly int Walk = Animator.StringToHash("Walk");
    private static readonly int Run = Animator.StringToHash("Run");

    [SerializeField] private AnimationClip walk;
    [SerializeField] private AnimationClip run;

    private Transform[] joints;
    private JointPose[] previousPose;
    private float transitionDuration;
    private float transitionElapsed;

    internal bool TryPlay(Animator animator, string previous, string state, float blend)
    {
        transitionDuration = 0f;
        if (!(previous is "Walk" or "Run" || state is "Walk" or "Run")) return false;

        // Blend from the last displayed pose. A Humanoid crossfade would use
        // the retargeted gait before we could replace it with the source pose.
        if (blend > 0f) RememberPose(animator);
        transitionElapsed = 0f;
        transitionDuration = blend;
        animator.Play(state, 0, 0f);
        return true;
    }

    internal void ApplyPose(Animator animator, float deltaTime)
    {
        if (!animator.isInitialized) return;

        var state = animator.GetCurrentAnimatorStateInfo(0);
        var current = ClipFor(state.shortNameHash);
        if (current != null) Sample(animator, current, state.normalizedTime);
        if (transitionDuration <= 0f) return;

        transitionElapsed += deltaTime * Mathf.Max(0f, animator.speed);
        float weight = Mathf.Clamp01(transitionElapsed / transitionDuration);
        BlendPose(weight);
        if (weight >= 1f) transitionDuration = 0f;
    }

    private AnimationClip ClipFor(int state) => state == Walk ? walk : state == Run ? run : null;

    private static void Sample(Animator animator, AnimationClip clip, float phase)
    {
        // Navigation and placement own the model root. Sample only its pose.
        Transform root = animator.transform;
        var rootPose = new JointPose(root);
        clip.SampleAnimation(animator.gameObject, Mathf.Repeat(phase, 1f) * clip.length);
        root.SetLocalPositionAndRotation(rootPose.Position, rootPose.Rotation);
        root.localScale = rootPose.Scale;
    }

    private void RememberPose(Animator animator)
    {
        if (joints == null)
        {
            joints = animator.GetComponentsInChildren<Transform>(true);
            previousPose = new JointPose[joints.Length];
        }
        for (int i = 1; i < joints.Length; i++)
            if (joints[i] != null) previousPose[i] = new JointPose(joints[i]);
    }

    private void BlendPose(float weight)
    {
        for (int i = 1; i < joints.Length; i++)
        {
            Transform joint = joints[i];
            if (joint == null) continue;
            var previous = previousPose[i];
            joint.SetLocalPositionAndRotation(Vector3.Lerp(previous.Position, joint.localPosition, weight),
                Quaternion.Slerp(previous.Rotation, joint.localRotation, weight));
            joint.localScale = Vector3.Lerp(previous.Scale, joint.localScale, weight);
        }
    }

    private readonly struct JointPose
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly Vector3 Scale;

        public JointPose(Transform joint)
        {
            Position = joint.localPosition;
            Rotation = joint.localRotation;
            Scale = joint.localScale;
        }
    }
}
