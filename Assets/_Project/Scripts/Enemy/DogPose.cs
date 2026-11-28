using UnityEngine;

[DisallowMultipleComponent]
public sealed class DogPose : MonoBehaviour
{
    [SerializeField] private Transform body;
    [SerializeField] private Transform head;
    [SerializeField] private Transform jaw;
    [SerializeField] private Transform tail;
    [SerializeField] private Transform[] legs;

    private Vector3 bodyRest;
    private float gait;
    private bool walking;
    private bool alert;
    private bool resting = true;
    private float barkAt = float.NegativeInfinity;

    private void Awake()
    {
        if (body != null) bodyRest = body.localPosition;
    }

    internal void SetPose(bool isWalking, bool isAlert, bool isResting)
    {
        walking = isWalking;
        alert = isAlert;
        resting = isResting;
    }

    internal void Bark() => barkAt = Time.time;

    private void LateUpdate()
    {
        if (body == null || head == null || jaw == null || tail == null || legs == null) return;
        float now = Time.time;
        float blend = 1f - Mathf.Exp(-Time.deltaTime * 13f);
        gait = Mathf.MoveTowards(gait, walking ? 1f : 0f, Time.deltaTime * 6f);
        float step = now * 15f;
        float bark = Mathf.Sin(Mathf.PI * Mathf.Clamp01((now - barkAt) / 0.32f));
        float bob = Mathf.Sin(now * 3f) * 0.009f + Mathf.Sin(step * 2f) * 0.018f * gait;
        float crouch = resting ? 0.09f : 0f;
        body.localPosition = Vector3.Lerp(body.localPosition, bodyRest + Vector3.up * (bob - crouch), blend);
        body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(step) * 2f * gait);
        head.localRotation = Quaternion.Slerp(head.localRotation,
            Quaternion.Euler((resting ? 12f : alert ? -8f : 0f) - bark * 18f, 0f, 0f), blend);
        jaw.localRotation = Quaternion.Euler(bark * 24f, 0f, 0f);
        tail.localRotation = Quaternion.Euler(resting ? 17f : -12f, Mathf.Sin(now * (alert ? 9f : 5f)) * 16f, 0f);
        for (int i = 0; i < legs.Length; i++)
        {
            float swing = Mathf.Sin(step + (i is 0 or 3 ? 0f : Mathf.PI)) * 24f * gait;
            float fold = resting ? (i % 2 == 0 ? 38f : -38f) : 0f;
            legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, Quaternion.Euler(fold + swing, 0f, 0f), blend);
        }
    }
}
