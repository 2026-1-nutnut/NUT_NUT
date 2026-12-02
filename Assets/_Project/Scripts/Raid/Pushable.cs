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
    [SerializeField] private bool keepOnSupport;
    private readonly RaycastHit[] obstacleHits = new RaycastHit[16];
    private BoxCollider[] sweepShapes;
    private float currentSpeed = 0f;
    public float CurrentSpeed => currentSpeed;
    internal BoxCollider StepShape => box != null ? box : GetComponent<BoxCollider>();
    internal bool CanPush => isActiveAndEnabled && box != null && box.enabled && rb != null && rb.isKinematic;
    // Imported furniture keeps its mesh collider. Same-object trigger boxes describe its sweep and seat.
    internal bool IsSweepShape(BoxCollider shape) => shape.enabled && shape.attachedRigidbody == rb &&
        (!shape.isTrigger || (box != null && box.isTrigger && shape.transform == box.transform));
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

    internal bool CanFollowPushSegment(Vector3 startOffset, Vector3 offset, Transform ignoredActor)
    {
        if (!CanPush) return false;
        var shapes = sweepShapes ?? GetComponentsInChildren<BoxCollider>();
        float distance = offset.magnitude;
        Vector3 direction = offset.normalized;
        // Use the same contact rules as the live push without moving the scene object.
        const float segmentLength = 0.08f;
        for (float moved = 0f; moved < distance - 0.001f; moved += segmentLength)
        {
            float segment = Mathf.Min(segmentLength, distance - moved);
            var start = startOffset + direction * moved;
            if (GetAllowedDistance(shapes, direction, segment, start, ignoredActor) < segment - 0.001f ||
                (keepOnSupport && !HasSupportAt(start + direction * segment))) return false;
        }
        return true;
    }

    private float GetAllowedDistance(BoxCollider[] shapes, Vector3 direction, float requestedDistance,
        Vector3 offset, Transform ignoredActor)
    {
        float allowed = requestedDistance;
        // A chair needs a low seat plus a separate back, rather than a solid
        // full-height box that the squirrel cannot jump onto.
        foreach (var shape in shapes)
        {
            if (!IsSweepShape(shape)) continue;
            Vector3 center = shape.transform.TransformPoint(shape.center) + offset;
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
                if (hit.collider == null || hit.rigidbody == rb ||
                    (ignoredActor != null && hit.transform.IsChildOf(ignoredActor))) continue;
                if (shape.isTrigger && CanClearAuthoredContact(shape, hit, direction, allowed, offset)) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - clearance));
            }
        }
        return allowed;
    }

    private static bool CanClearAuthoredContact(BoxCollider shape, RaycastHit hit, Vector3 direction,
        float distance, Vector3 offset)
    {
        // Some scene furniture starts on a thin rug or against a fixed prop.
        if (hit.collider.bounds.max.y <= shape.bounds.min.y + 0.025f) return true;
        if (hit.distance > 0.0001f || distance <= 0f) return false;
        var pose = shape.transform;
        var obstacle = hit.collider.transform;
        var start = pose.position + offset;
        bool startedOverlapping = Physics.ComputePenetration(shape, start, pose.rotation,
            hit.collider, obstacle.position, obstacle.rotation, out var outward, out var initialDepth);
        if (startedOverlapping && Vector3.Dot(direction, outward) < -0.01f) return false;
        bool endsOverlapping = Physics.ComputePenetration(shape, start + direction * distance,
            pose.rotation, hit.collider, obstacle.position, obstacle.rotation, out _, out var endDepth);
        return !endsOverlapping || (startedOverlapping && endDepth <= initialDepth + 0.0001f);
    }

    private bool HasSupportAt(Vector3 offset)
    {
        Bounds bounds = box.bounds;
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + 0.025f, bounds.center.z) + offset;
        // Check the bottom center so a crate can slide on a shelf without hovering off its edge.
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, obstacleHits, 0.085f, obstacleMask,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (obstacleHits[i].rigidbody != rb && obstacleHits[i].normal.y >= 0.6f)
                return true;
        return false;
    }

    public float Move(Vector3 pushDirection, float deltaTime)
    {
        if (!CanPush || deltaTime <= 0f || pushDirection.sqrMagnitude < 0.0001f)
            return 0f;

        UpdatePushSpeed(deltaTime);

        Vector3 direction = pushDirection.normalized;
        float requestedDistance = CurrentSpeed * deltaTime;
        float allowedDistance = GetAllowedDistance(sweepShapes, direction, requestedDistance, Vector3.zero, null);

        if (allowedDistance <= 0f || (keepOnSupport && !HasSupportAt(direction * allowedDistance)))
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
