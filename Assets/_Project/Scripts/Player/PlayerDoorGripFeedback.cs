using UnityEngine;

// Apply a small visual tremble after the normal animation update. Physics and
// the camera remain stable, and the offset is removed before the next pose.
[DefaultExecutionOrder(1000), DisallowMultipleComponent]
public sealed class PlayerDoorGripFeedback : MonoBehaviour
{
    private PlayerController player;
    private Transform visual;
    private Vector3 previousOffset;
    private Vector3 lastWrittenPosition;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        var animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.transform != transform) visual = animator.transform;
    }

    private void Update() => RemoveOffset();

    private void LateUpdate()
    {
        if (visual == null || player == null || player.DoorGripWarning <= 0f) return;
        var scale = visual.parent != null ? visual.parent.lossyScale : Vector3.one;
        previousOffset = Vector3.right * (Mathf.Sin(Time.time * 56f) * 0.005f * player.DoorGripWarning /
            Mathf.Max(0.001f, Mathf.Abs(scale.x)));
        visual.localPosition += previousOffset;
        lastWrittenPosition = visual.localPosition;
    }

    private void OnDisable() => RemoveOffset();

    private void RemoveOffset()
    {
        // Capture/disable may already have restored the animation's rest pose.
        if (visual != null && (visual.localPosition - lastWrittenPosition).sqrMagnitude < 0.00000001f)
            visual.localPosition -= previousOffset;
        previousOffset = Vector3.zero;
    }
}
