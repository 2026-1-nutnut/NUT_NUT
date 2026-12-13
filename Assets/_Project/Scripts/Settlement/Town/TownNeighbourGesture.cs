using UnityEngine;

// Add a small working gesture on top of the existing legacy idle animation.
// The dialogue camera, interaction point and root transform are never moved.
[DisallowMultipleComponent]
public sealed class TownNeighbourGesture : MonoBehaviour
{
    [SerializeField] private bool unfoldCloth;
    [SerializeField] private Transform leftArm;
    [SerializeField] private Transform rightArm;
    [SerializeField] private Transform work;
    [SerializeField] private Transform viewer;

    private Quaternion leftRest, rightRest;
    private Vector3 workRest, scale;
    private bool applied;
    private float response;

    private void Awake()
    {
        if (!leftArm || !rightArm || !work || !viewer)
        {
            enabled = false;
            return;
        }
        workRest = work.localPosition;
        scale = work.localScale;
    }

    // Update runs before the next legacy animation evaluation. Restoring the
    // unmodified pose also prevents drift on a culled or paused animation.
    private void Update() => Restore();
    private void OnDisable() => Restore();

    private void Restore()
    {
        if (!applied) return;
        if (leftArm) leftArm.localRotation = leftRest;
        if (rightArm) rightArm.localRotation = rightRest;
        if (work)
        {
            work.localPosition = workRest;
            work.localScale = scale;
        }
        applied = false;
    }

    private void LateUpdate()
    {
        if (!viewer || !work || !leftArm || !rightArm) return;
        float d2 = (viewer.position - transform.position).sqrMagnitude;
        float target = TownInputLock.IsCameraLocked ? 0 : 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(144, 324, d2));
        response = Mathf.MoveTowards(response, target, Time.deltaTime * 4);
        if (response == 0) return;
        float t = Mathf.Repeat(Time.time + (unfoldCloth ? 1.1f : 0), unfoldCloth ? 6.8f : 5.7f);
        float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.1f, .68f, t)) *
                     (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.13f, 1.94f, t))) * response;
        if (lift <= .001f) return;
        leftRest = leftArm.localRotation;
        rightRest = rightArm.localRotation;
        applied = true;
        Vector3 axis = transform.right;
        if (unfoldCloth)
        {
            leftArm.rotation = Quaternion.AngleAxis(-23 * lift, axis) * leftArm.rotation;
            rightArm.rotation = Quaternion.AngleAxis(-11 * lift, axis) * rightArm.rotation;
            work.localPosition = workRest + new Vector3(0, .056f, .026f) * lift;
            work.localScale = Vector3.Scale(scale, new Vector3(1 + .27f * lift, 1 + .18f * lift, 1));
        }
        else
        {
            rightArm.rotation = Quaternion.AngleAxis(17 * lift, axis) * rightArm.rotation;
            work.localPosition = workRest + new Vector3(.021f, .037f, 0) * lift;
        }
    }
}
