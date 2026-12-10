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

[Serializable]
internal sealed class NpcActivityEffectPreset
{
    [SerializeField] private string[] activityIds = Array.Empty<string>();
    [SerializeField] private string animationKey;
    [SerializeField] private GameObject prefab;
    [SerializeField] private ActivityEffectBinding[] bindings = Array.Empty<ActivityEffectBinding>();
    [SerializeField] private Color indicatorColor = Color.white;
    [SerializeField] private GameObject completionPrefab;
    [SerializeField] private Sprite icon;

    internal string[] ActivityIds => activityIds;
    internal string AnimationKey => animationKey;
    internal GameObject Prefab => prefab;
    internal ActivityEffectBinding[] Bindings => bindings;
    internal Color IndicatorColor => indicatorColor;
    internal GameObject CompletionPrefab => completionPrefab;
    internal Sprite Icon => icon;
}

// Runs after the animator bridge has aligned the hips and hands to the activity pose.
[DefaultExecutionOrder(100), DisallowMultipleComponent]
public sealed class NpcActivityEffects : MonoBehaviour
{
    [SerializeField] private NpcBrain brain;
    [SerializeField] private Animator animator;

    private Transform head, rightHand, leftHand;
    private ActivitySpot visibleSpot;
    private NpcActivityEffectPreset visiblePreset;
    private GameObject instance;
    private GameObject activityIcon;
    private RuntimeBinding[] bindings = Array.Empty<RuntimeBinding>();
    private Transform drivenProp, propDriver;
    private Vector3 propRestPosition;
    private NpcActivityCue cue;
    private Camera viewCamera;
    private readonly List<GameObject> completions = new List<GameObject>();

    internal Func<ActivitySpot, NpcActivityEffectPreset> FallbackEffect { get; set; }
    internal float HeadIndicatorLift { get; set; }
    internal Sprite HeadIconBackground { get; set; }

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
        bool suppressed = Suppressed;
        if (suppressed || desired == null || !desired.isActiveAndEnabled)
        {
            ClearActivity();
            if (suppressed) ClearCompletions();
            return;
        }

        var preset = desired.ActivityEffectPrefab == null ? FallbackEffect?.Invoke(desired) : null;
        var prefab = preset != null ? preset.Prefab : desired.ActivityEffectPrefab;
        var icon = preset?.Icon;
        if (prefab == null && icon == null)
        {
            ClearActivity();
            return;
        }

        if (visibleSpot != desired || visiblePreset != preset ||
            (prefab != null && instance == null) || (icon != null && activityIcon == null))
        {
            ClearActivity();
            visibleSpot = desired;
            visiblePreset = preset;
            visibleSpot.BeginPresenting();
            if (prefab != null) StartPrefab(desired, preset, prefab);
            if (icon != null) CreateIcon(icon);
        }

        if (instance != null)
        {
            var origin = desired.EffectOrigin;
            instance.transform.SetPositionAndRotation(origin != null ? origin.position : desired.AnimationPosition,
                origin != null ? origin.rotation : FacingRotation());
            foreach (var binding in bindings) UpdateBinding(binding);
            if (drivenProp != null && propDriver != null)
            {
                Vector3 offset = instance.transform.TransformVector(propDriver.localPosition);
                if (drivenProp.parent != null) offset = drivenProp.parent.InverseTransformVector(offset);
                drivenProp.localPosition = propRestPosition + offset;
            }
        }
        if (activityIcon != null) UpdateIcon();
        UpdateCue();
    }

    private void StartPrefab(ActivitySpot desired, NpcActivityEffectPreset preset, GameObject prefab)
    {
        instance = Instantiate(prefab, transform);
        instance.name = "ActivityEffect_" + desired.AnimationKey;
        var settings = preset != null ? preset.Bindings : desired.EffectBindings;
        var resolved = new List<RuntimeBinding>();
        if (settings != null)
            foreach (var binding in settings)
            {
                if (string.IsNullOrEmpty(binding.path)) continue;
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
                main.startColor = preset != null ? preset.IndicatorColor : desired.IndicatorColor;
                var renderer = particles.GetComponent<ParticleSystemRenderer>();
                if (renderer != null) renderer.minParticleSize = particles.name.StartsWith("SleepZ", StringComparison.Ordinal) ? 0.017f : 0.025f;
            }

        drivenProp = desired.AnimatedProp;
        propDriver = string.IsNullOrEmpty(desired.AnimatedPropDriverPath) ? null :
            instance.transform.Find(desired.AnimatedPropDriverPath);
        if (drivenProp != null) propRestPosition = drivenProp.localPosition;
    }

    private void CreateIcon(Sprite sprite)
    {
        activityIcon = new GameObject("Activity Image");
        activityIcon.SetActive(false);
        if (HeadIconBackground != null)
        {
            activityIcon.AddComponent<UnityEngine.Rendering.SortingGroup>();
            AddIconLayer(activityIcon.transform, "Speech Bubble", HeadIconBackground, 0.49f, Vector3.zero, 0);
            AddIconLayer(activityIcon.transform, "Activity Glyph", sprite, 0.207f, new Vector3(0f, 0.02f, 0.002f), 1);
        }
        else
        {
            AddIconLayer(activityIcon.transform, "Activity Glyph", sprite, 0.24f, Vector3.zero, 0);
        }
    }

    private static void AddIconLayer(Transform parent, string name, Sprite sprite, float size, Vector3 offset, int order)
    {
        var layer = new GameObject(name);
        layer.transform.SetParent(parent, false);
        var renderer = layer.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        float extent = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        float scale = size / Mathf.Max(0.01f, extent);
        layer.transform.localScale = Vector3.one * scale;
        layer.transform.localPosition = offset - sprite.bounds.center * scale;
    }

    private void UpdateIcon()
    {
        if (viewCamera == null || !viewCamera.isActiveAndEnabled) viewCamera = Camera.main;
        activityIcon.SetActive(viewCamera != null);
        if (viewCamera == null) return;

        var headPosition = head != null ? head.position : brain.transform.position + Vector3.up * 1.55f;
        activityIcon.transform.SetPositionAndRotation(headPosition + Vector3.up * (0.38f + HeadIndicatorLift),
            viewCamera.transform.rotation * Quaternion.Euler(0f, 180f, 0f));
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
        cue.Show(viewCamera, head.position + Vector3.up * HeadIndicatorLift, coversNoise, seconds);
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
        if (visiblePreset != null && settings.target == null && settings.attachment == ActivityEffectAttachment.Spot &&
            visibleSpot.EffectOrigin != null)
        {
            var origin = visibleSpot.EffectOrigin;
            binding.transform.SetPositionAndRotation(origin.position, origin.rotation);
            return;
        }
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
            if (settings.attachment == ActivityEffectAttachment.Head && settings.path == "HeadAnchor")
                position += Vector3.up * HeadIndicatorLift;
        }
        binding.transform.SetPositionAndRotation(position + rotation * settings.offset,
            rotation * Quaternion.Euler(settings.rotation));
    }

    private Vector3 HandPosition(Transform hand) => hand != null ? hand.position :
        brain.transform.position + brain.transform.forward * 0.45f + Vector3.up;

    private void OnActivityEnded(ActivitySpot spot, bool completed)
    {
        // End is raised before the next state begins, so even a chase in this frame cannot leave a light on.
        var preset = visibleSpot == spot ? visiblePreset : null;
        if (visibleSpot == spot) ClearActivity();
        if (!completed || !isActiveAndEnabled || Suppressed) return;
        var prefab = spot.CompletionEffectPrefab;
        if (prefab == null && preset != null) prefab = preset.CompletionPrefab;
        if (prefab == null) return;

        var origin = spot.CompletionEffectOrigin != null ? spot.CompletionEffectOrigin : spot.EffectOrigin;
        var effect = Instantiate(prefab,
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
        if (activityIcon != null)
        {
            activityIcon.SetActive(false);
            Destroy(activityIcon);
        }
        activityIcon = null;
        if (visibleSpot != null) visibleSpot.EndPresenting();
        visibleSpot = null;
        visiblePreset = null;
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
