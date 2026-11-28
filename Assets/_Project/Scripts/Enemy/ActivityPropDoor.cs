using UnityEngine;

// A furniture door (fridge, wardrobe) that swings open while a resident performs the linked activity and closes
// again when the activity ends or is interrupted. Put it on the hinge transform; the door mesh is its child.
[DisallowMultipleComponent]
public sealed class ActivityPropDoor : MonoBehaviour
{
    [SerializeField] private ActivitySpot activity;
    [SerializeField, Tooltip("Local Y rotation when fully open. The sign picks the swing direction.")]
    private float openAngle = -100f;
    [SerializeField, Min(0.01f)] private float openSeconds = 0.45f;
    [SerializeField, Min(0.01f)] private float closeSeconds = 0.6f;

    private Quaternion closedRotation;
    private float amount;

    public bool IsOpen => amount > 0.001f;

    private void Awake() => closedRotation = transform.localRotation;

    private void OnDisable()
    {
        amount = 0f;
        transform.localRotation = closedRotation;
    }

    private void Update()
    {
        bool open = activity != null && activity.IsPresenting;
        float target = open ? 1f : 0f;
        if (Mathf.Approximately(amount, target)) return;
        amount = Mathf.MoveTowards(amount, target, Time.deltaTime / (open ? openSeconds : closeSeconds));
        transform.localRotation = closedRotation * Quaternion.Euler(0f, openAngle * Mathf.SmoothStep(0f, 1f, amount), 0f);
    }
}
