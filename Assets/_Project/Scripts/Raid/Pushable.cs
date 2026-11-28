using UnityEngine;

[DisallowMultipleComponent]
public class Pushable : MonoBehaviour
{
    [SerializeField] private float maxSpeed = 2f;
    [SerializeField] private float timeToMaxSpeed = 2f;
    [SerializeField] private float startSpeed = 0.3f;
    [SerializeField] private float clearance = 0.01f;
    [SerializeField] private Rigidbody rb;
    [SerializeField] private BoxCollider box;
    [SerializeField] private LayerMask obstacleMask;
    private readonly RaycastHit[] obstacleHits = new RaycastHit[16];
    private BoxCollider[] sweepShapes;
    private float currentSpeed = 0f;
    public float CurrentSpeed => currentSpeed;
    internal BoxCollider StepShape => box != null ? box : GetComponent<BoxCollider>();
    internal bool CanPush => isActiveAndEnabled && box != null && box.enabled && rb != null && rb.isKinematic;
    private float pushTime;
    private void Awake(){
        if(rb == null){
            rb = GetComponent<Rigidbody>();
        }
        if(box == null){
            box = GetComponent<BoxCollider>();
        }
        sweepShapes = GetComponentsInChildren<BoxCollider>();
        // The pushing CharacterController runs in Update. Keep this swept,
        // kinematic body on that same clock instead of rendering a delayed pose.
        if (rb != null && rb.isKinematic)
            rb.interpolation = RigidbodyInterpolation.None;
    }

    private void UpdatePushSpeed(float deltaTime)
    {
        float limit = Mathf.Max(0f, maxSpeed);
        float start = Mathf.Clamp(startSpeed, 0f, limit);

        if (timeToMaxSpeed <= 0f)
        {
            currentSpeed = limit;
            return;
        }

        pushTime += deltaTime;
        float progress = Mathf.Clamp01(pushTime / timeToMaxSpeed);
        float speedRatio = progress;

        float halfSpeed = limit * 0.5f;
        if (start < halfSpeed)
        {
            float halfSpeedRatio = (halfSpeed - start) / (limit - start);
            float exponent = Mathf.Log(halfSpeedRatio) / Mathf.Log(0.7f);
            speedRatio = Mathf.Pow(progress, exponent);
        }

        currentSpeed = Mathf.Lerp(start, limit, speedRatio);
    }
 
    public void ResetSpeed(){ // 속도 리셋
        currentSpeed = startSpeed;
        pushTime = 0f;
    }

    private float GetAllowedDistance(Vector3 direction, float requestedDistance) // Pushable의 미는 경로에서 뒤에 장애물이 있는지 확인하고, 장애물과 pushable 사이가 clearance(간격) 보다 작아지지 않도록 allowedData를 반환
    {
        float allowed = requestedDistance;
        // A chair needs a low seat plus a separate back, rather than a solid
        // full-height box that the squirrel cannot jump onto.
        foreach (var shape in sweepShapes)
        {
            if (!shape.enabled || shape.isTrigger || shape.attachedRigidbody != rb) continue;
            Vector3 center = shape.transform.TransformPoint(shape.center);
            Vector3 scale = shape.transform.lossyScale;
            Vector3 halfExtents = Vector3.Scale(shape.size,
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * 0.5f;
            halfExtents.y = Mathf.Max(0.001f, halfExtents.y - 0.01f);
            int count = Physics.BoxCastNonAlloc(center, halfExtents, direction, obstacleHits,
                shape.transform.rotation, requestedDistance + clearance, obstacleMask, QueryTriggerInteraction.Ignore);
            if (count == obstacleHits.Length) return 0f;
            for (int i = 0; i < count; i++)
            {
                var hit = obstacleHits[i];
                if (hit.collider != null && hit.rigidbody != rb)
                    allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - clearance));
            }
        }
        return allowed;
    }

    public float Move(Vector3 pushDirection, float deltaTime)
    {
        if (!CanPush || deltaTime <= 0f || pushDirection.sqrMagnitude < 0.0001f)
            return 0f;

        UpdatePushSpeed(deltaTime);

        Vector3 direction = pushDirection.normalized;
        float requestedDistance = CurrentSpeed * deltaTime;
        float allowedDistance = GetAllowedDistance(direction, requestedDistance);

        if (allowedDistance <= 0f)
        {
            ResetSpeed();
            return 0f;
        }

        // BoxCast already limits the move. Apply it immediately so the player's
        // same-frame CharacterController.Move sees the new collider position.
        // MovePosition would wait for PhysX, blocking the player against the old
        // pose until the box outruns reach and the push acceleration restarts.
        rb.position += direction * allowedDistance;
        rb.PublishTransform();
        Physics.SyncTransforms();
        return allowedDistance;
    }
}
