using System;
using System.Collections.Generic;
using UnityEngine;

public enum ActivityEffectAttachment
{
    Spot,
    Head,
    RightHand,
    LeftHand,
    Hands,
    Face
}

[Serializable]
public struct ActivityEffectBinding
{
    public string path;
    public ActivityEffectAttachment attachment;
    public Transform target;
    public Vector3 offset;
    public Vector3 rotation;
}

// Runs after the animator bridge has aligned the hips and hands to the activity pose.
[DefaultExecutionOrder(100), DisallowMultipleComponent]
public sealed class NpcActivityEffects : MonoBehaviour
{
    [SerializeField] private NpcBrain brain;
    [SerializeField] private Animator animator;

    private Transform head, rightHand, leftHand;
    private ActivitySpot visibleSpot;
    private GameObject instance;
    private RuntimeBinding[] bindings = Array.Empty<RuntimeBinding>();
    private Transform drivenProp, propDriver;
    private Vector3 propRestPosition;
    private NpcActivityCue cue;
    private Camera viewCamera;
    private readonly List<GameObject> completions = new List<GameObject>();

    private struct RuntimeBinding
    {
        public Transform transform;
        public ActivityEffectBinding settings;
    }

    private void Awake()
    {
        if (brain == null) brain = GetComponentInParent<NpcBrain>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        }
    }

    private void OnEnable()
    {
        if (brain == null) return;
        brain.OnActivityPresentationEnded += OnActivityEnded;
        brain.OnAlertLevelChanged += OnAlertChanged;
    }

    private void OnDisable()
    {
        if (brain != null)
        {
            brain.OnActivityPresentationEnded -= OnActivityEnded;
            brain.OnAlertLevelChanged -= OnAlertChanged;
        }
        ClearActivity();
        ClearCompletions();
    }

    private void OnDestroy() => cue?.Dispose();

    private bool Suppressed => brain == null || !brain.isActiveAndEnabled ||
        brain.AlertLevel >= NpcAlertLevel.Searching || brain.ThreatLevel != ThreatLevel.None ||
        brain.IsPausingForAttention || brain.IsAcornStunned;

    private void LateUpdate()
    {
        for (int i = completions.Count - 1; i >= 0; i--)
            if (completions[i] == null) completions.RemoveAt(i);

        ActivitySpot desired = brain != null ? brain.PresentationActivity : null;
        if (Suppressed || desired == null || !desired.isActiveAndEnabled || desired.ActivityEffectPrefab == null)
        {
            ClearActivity();
            if (Suppressed) ClearCompletions();
            return;
        }

        if (instance == null || visibleSpot != desired)
        {
            ClearActivity();
            visibleSpot = desired;
            visibleSpot.BeginPresenting();
            instance = Instantiate(desired.ActivityEffectPrefab, transform);
            instance.name = "ActivityEffect_" + desired.AnimationKey;
            var settings = desired.EffectBindings;
            var resolved = new List<RuntimeBinding>();
            if (settings != null)
                foreach (var binding in settings)
                {
                    var anchor = instance.transform.Find(binding.path);
                    if (anchor != null)
                        resolved.Add(new RuntimeBinding { transform = anchor, settings = binding });
                }
            bindings = resolved.ToArray();

            var indicators = instance.transform.Find("HeadAnchor");
            if (indicators != null)
                foreach (var particles in indicators.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (particles.name == "WaterDrop") continue;
                    var main = particles.main;
                    main.startColor = desired.IndicatorColor;
                    var renderer = particles.GetComponent<ParticleSystemRenderer>();
                    if (renderer != null) renderer.minParticleSize = particles.name.StartsWith("SleepZ", StringComparison.Ordinal) ? 0.017f : 0.025f;
                }

            drivenProp = desired.AnimatedProp;
            propDriver = string.IsNullOrEmpty(desired.AnimatedPropDriverPath) ? null :
                instance.transform.Find(desired.AnimatedPropDriverPath);
            if (drivenProp != null) propRestPosition = drivenProp.localPosition;
        }

        var origin = desired.EffectOrigin;
        instance.transform.SetPositionAndRotation(origin != null ? origin.position : desired.AnimationPosition,
            origin != null ? origin.rotation : FacingRotation());
        foreach (var binding in bindings) UpdateBinding(binding);
        UpdateCue();

        if (drivenProp != null && propDriver != null)
        {
            Vector3 offset = instance.transform.TransformVector(propDriver.localPosition);
            if (drivenProp.parent != null) offset = drivenProp.parent.InverseTransformVector(offset);
            drivenProp.localPosition = propRestPosition + offset;
        }
    }

    private void UpdateCue()
    {
        float seconds = brain.ActivitySecondsRemaining;
        bool coversNoise = brain.ActivityCoversMovementNoise;
        if (!coversNoise && (seconds <= 0f || seconds > NpcActivityCue.WarningSeconds))
        {
            cue?.Hide();
            return;
        }

        if (viewCamera == null || !viewCamera.isActiveAndEnabled) viewCamera = Camera.main;
        if (viewCamera == null || head == null)
        {
            cue?.Hide();
            return;
        }

        cue ??= new NpcActivityCue(transform);
        cue.Show(viewCamera, head.position, coversNoise, seconds);
    }

    private Quaternion FacingRotation()
    {
        var forward = Vector3.ProjectOnPlane(brain.transform.forward, Vector3.up);
        return forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward, Vector3.up) : Quaternion.identity;
    }

    private void UpdateBinding(RuntimeBinding binding)
    {
        if (binding.transform == null) return;
        var settings = binding.settings;
        var rotation = FacingRotation();
        Vector3 position;
        if (settings.target != null)
        {
            position = settings.target.position;
            rotation = settings.target.rotation;
        }
        else
        {
            switch (settings.attachment)
            {
                case ActivityEffectAttachment.Head:
                case ActivityEffectAttachment.Face:
                    position = head != null ? head.position : brain.transform.position + Vector3.up * 1.55f;
                    break;
                case ActivityEffectAttachment.RightHand:
                    position = HandPosition(rightHand);
                    break;
                case ActivityEffectAttachment.LeftHand:
                    position = HandPosition(leftHand);
                    break;
                case ActivityEffectAttachment.Hands:
                    position = (HandPosition(rightHand) + HandPosition(leftHand)) * 0.5f;
                    break;
                default:
                    position = visibleSpot.AnimationPosition;
                    break;
            }
        }
        binding.transform.SetPositionAndRotation(position + rotation * settings.offset,
            rotation * Quaternion.Euler(settings.rotation));
    }

    private Vector3 HandPosition(Transform hand) => hand != null ? hand.position :
        brain.transform.position + brain.transform.forward * 0.45f + Vector3.up;

    private void OnActivityEnded(ActivitySpot spot, bool completed)
    {
        // End is raised before the next state begins, so even a chase in this frame cannot leave a light on.
        if (visibleSpot == spot) ClearActivity();
        if (!completed || !isActiveAndEnabled || Suppressed || spot.CompletionEffectPrefab == null) return;

        var origin = spot.CompletionEffectOrigin != null ? spot.CompletionEffectOrigin : spot.EffectOrigin;
        var effect = Instantiate(spot.CompletionEffectPrefab,
            origin != null ? origin.position : spot.AnimationPosition,
            origin != null ? origin.rotation : Quaternion.identity);
        effect.name = "ActivityCompletion_" + spot.AnimationKey;
        completions.Add(effect);
        Destroy(effect, 3f);
    }

    private void OnAlertChanged(NpcBrain source, NpcAlertLevel level)
    {
        if (level >= NpcAlertLevel.Searching || (brain.IsSleeping && level >= NpcAlertLevel.Awake))
        {
            ClearActivity();
            ClearCompletions();
        }
    }

    private void ClearActivity()
    {
        cue?.Hide();
        if (drivenProp != null) drivenProp.localPosition = propRestPosition;
        drivenProp = null;
        propDriver = null;
        if (instance != null)
        {
            instance.SetActive(false);
            Destroy(instance);
        }
        instance = null;
        if (visibleSpot != null) visibleSpot.EndPresenting();
        visibleSpot = null;
        bindings = Array.Empty<RuntimeBinding>();
    }

    private void ClearCompletions()
    {
        foreach (var effect in completions)
            if (effect != null)
            {
                effect.SetActive(false);
                Destroy(effect);
            }
        completions.Clear();
    }
}
