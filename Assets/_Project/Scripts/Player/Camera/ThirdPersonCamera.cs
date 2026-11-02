using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[RequireComponent(typeof(UnityEngine.Camera))]
[DisallowMultipleComponent]
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.4f, 0f);
    [SerializeField, Min(0.01f)] private float defaultDistance = 4.5f;
    [SerializeField, Min(0.01f)] private float minDistance = 2f;
    [SerializeField, Min(0.01f)] private float maxDistance = 8f;
    [SerializeField] private float initialPitch = 20f;
    [SerializeField] private float minPitch = -15f;
    [SerializeField] private float maxPitch = 70f;
    [SerializeField, Min(0f)] private float rotationSensitivity = 0.15f;
    [SerializeField, Min(0f)] private float zoomSensitivity = 0.02f;
    [SerializeField, Min(0f)] private float smoothTime = 0.05f;
    [SerializeField, Min(0.01f)] private float collisionRadius = 0.25f;
    [SerializeField] private LayerMask collisionMask = ~0;

    private InputAction rotateAction;
    private InputAction deltaAction;
    private InputAction zoomAction;
    private bool initialized;
    private bool reportedMissingTarget;
    private bool zoomDragging;
    private bool ownsCursor;
    private float yaw;
    private float pitch;
    private float desiredDistance;
    private float currentDistance;
    private float distanceVelocity;
    private Vector3 smoothedPivot;
    private Vector3 pivotVelocity;

    private void OnEnable()
    {
        if (rotateAction == null)
        {
            rotateAction = new InputAction("Camera Rotate", InputActionType.Button, "<Mouse>/rightButton");
            deltaAction = new InputAction("Camera Delta", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            zoomAction = new InputAction("Camera Zoom", InputActionType.Button, "<Mouse>/leftButton");
        }

        rotateAction.Enable();
        deltaAction.Enable();
        zoomAction.Enable();
        initialized = false;
        reportedMissingTarget = false;
    }

    private void OnDisable()
    {
        rotateAction?.Disable();
        deltaAction?.Disable();
        zoomAction?.Disable();
        zoomDragging = false;
        ReleaseCursor();
    }

    private void OnDestroy()
    {
        ReleaseCursor();
        rotateAction?.Dispose();
        deltaAction?.Dispose();
        zoomAction?.Dispose();
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            if (!reportedMissingTarget)
            {
                Debug.LogError("[ThirdPersonCamera] Missing target; camera update skipped.", this);
                reportedMissingTarget = true;
            }

            initialized = false;
            zoomDragging = false;
            ReleaseCursor();
            return;
        }

        reportedMissingTarget = false;
        if (!initialized)
        {
            yaw = target.eulerAngles.y;
            pitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);
            desiredDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
            currentDistance = desiredDistance;
            smoothedPivot = target.position + pivotOffset;
            pivotVelocity = Vector3.zero;
            distanceVelocity = 0f;
            initialized = true;
        }

        var delta = deltaAction.ReadValue<Vector2>();
        if (rotateAction.IsPressed())
        {
            yaw = Mathf.Repeat(yaw + delta.x * rotationSensitivity, 360f);
            pitch = Mathf.Clamp(pitch - delta.y * rotationSensitivity, minPitch, maxPitch);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ownsCursor = true;
        }
        else
        {
            ReleaseCursor();
        }

        if (zoomAction.WasPressedThisFrame())
            zoomDragging = EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
        if (!zoomAction.IsPressed())
            zoomDragging = false;
        if (zoomDragging)
            desiredDistance = Mathf.Clamp(desiredDistance - delta.y * zoomSensitivity, minDistance, maxDistance);

        var pivot = target.position + pivotOffset;
        smoothedPivot = Vector3.SmoothDamp(smoothedPivot, pivot, ref pivotVelocity, smoothTime);
        currentDistance = Mathf.SmoothDamp(currentDistance, desiredDistance, ref distanceVelocity, smoothTime);
        var rotation = Quaternion.Euler(pitch, yaw, 0f);
        var backward = rotation * Vector3.back;
        float safeDistance = currentDistance;
        var hits = Physics.SphereCastAll(smoothedPivot, collisionRadius, backward, currentDistance,
            collisionMask, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.collider.transform == target || hit.collider.transform.IsChildOf(target))
                continue;

            safeDistance = Mathf.Min(safeDistance, Mathf.Max(0f, hit.distance - 0.02f));
        }

        if (safeDistance < currentDistance)
        {
            currentDistance = safeDistance;
            distanceVelocity = 0f;
        }

        transform.SetPositionAndRotation(smoothedPivot + backward * currentDistance, rotation);
    }

    private void ReleaseCursor()
    {
        if (!ownsCursor)
            return;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ownsCursor = false;
    }

    private void OnValidate()
    {
        minDistance = Mathf.Max(0.01f, minDistance);
        maxDistance = Mathf.Max(minDistance, maxDistance);
        defaultDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
        minPitch = Mathf.Clamp(minPitch, -89f, 89f);
        maxPitch = Mathf.Clamp(maxPitch, minPitch, 89f);
        initialPitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);
    }
}
