using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// Over-the-right-shoulder follow camera for the raid.
// - Free mouse look (cursor locked while playing); Esc frees the cursor, left click takes it back.
// - Shoulder offset is horizontal in yaw space, so pitching never tilts it, and it shrinks as you zoom in.
// - Collision in three legs: pivot -> shoulder (a wall on that side slides the camera to the centre),
//   shoulder -> back (obstacles pull in immediately, a wider "soft" probe eases in before contact and eases
//   back out slowly), and a final check from the character's centre pivot to the camera.
// - Horizontal follow is exact; only height is smoothed. Smoothing horizontal position made the camera's lag
//   depend on frame time, which showed up as on-screen judder whenever the frame time spiked (W3-2 diagnosis).
[RequireComponent(typeof(UnityEngine.Camera))]
[DisallowMultipleComponent]
public class ThirdPersonCamera : MonoBehaviour
{
    public enum LookMode
    {
        MouseMove,       // move the mouse to look (cursor locked)
        RightMouseDrag   // hold the right mouse button to look
    }

    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField, Tooltip("Pivot above the target root (character centre line).")]
    private Vector3 pivotOffset = new Vector3(0f, 1.5f, 0f);
    [SerializeField, Tooltip("Multiply pivot, distances and shoulder offset by the target's height scale.")]
    private bool scaleWithTarget = true;

    [Header("Shoulder view")]
    [SerializeField, Tooltip("Metres to the camera's horizontal right (+ = right shoulder).")]
    private float shoulderOffset = 0.55f;
    [SerializeField, Range(0f, 1f), Tooltip("Fraction of the shoulder offset kept at Min Distance.")]
    private float shoulderAtMinDistance = 0.45f;

    [Header("Distance")]
    [SerializeField, Min(0.01f)] private float defaultDistance = 3.5f;
    [SerializeField, Min(0.01f)] private float minDistance = 2.2f;
    [SerializeField, Min(0.01f)] private float maxDistance = 6f;
    [SerializeField, Min(0f), Tooltip("Metres per mouse wheel input unit.")]
    private float zoomSensitivity = 0.5f;

    [Header("Look")]
    [SerializeField] private LookMode lookMode = LookMode.MouseMove;
    [SerializeField] private float initialPitch = 15f;
    [SerializeField] private float minPitch = -15f;
    [SerializeField] private float maxPitch = 70f;
    [SerializeField, Min(0f), Tooltip("Degrees per mouse pixel.")]
    private float rotationSensitivity = 0.15f;
    [SerializeField] private bool invertY;

    [Header("Smoothing")]
    [SerializeField, Min(0f), Tooltip("SmoothDamp time for the pivot height and zoom distance.")]
    private float smoothTime = 0.05f;
    [SerializeField, Min(0f), Tooltip("Seconds to ease back out after an obstacle clears.")]
    private float collisionRecoverTime = 0.35f;

    [Header("Collision")]
    [SerializeField, Min(0.01f)] private float collisionRadius = 0.25f;
    [SerializeField] private LayerMask collisionMask = ~0;
    [SerializeField, Min(1f), Tooltip("Soft probe radius multiplier; the camera starts easing in before it touches.")]
    private float softProbeScale = 1.8f;
    [SerializeField, Min(0f), Tooltip("Hide the character (shadows stay) when the camera is closer than this to the pivot.")]
    private float hideCharacterDistance = 0.6f;

    [Header("First person (Roblox-style zoom)")]
    [SerializeField, Tooltip("Wheel in past Min Distance enters first person; wheel out returns to the follow view.")]
    private bool firstPersonZoom;
    [SerializeField, Tooltip("Eye position in the target's local space (multiplied by the height scale).")]
    private Vector3 eyeOffset = new Vector3(0f, 0.8f, 0.3f);
    [SerializeField, Range(10f, 89f)] private float firstPersonPitchLimit = 80f;
    [SerializeField, Tooltip("Treat the wheel as notches (one notch = Zoom Per Notch) instead of raw scroll units.")]
    private bool useNotchZoom;
    [SerializeField, Min(0.01f), Tooltip("Distance per wheel notch (multiplied by the height scale).")]
    private float zoomPerNotch = 0.5f;

    [Header("Lens")]
    [SerializeField, Range(30f, 100f)] private float fieldOfView = 60f;
    [SerializeField, Min(0f), Tooltip("Extra FOV as the player approaches the configured speed.")]
    private float speedFovBoost = 0f;
    [SerializeField, Min(0.1f)] private float speedForFullBoost = 10f;
    [SerializeField, Min(0.001f)] private float nearClip = 0.05f;

    private UnityEngine.Camera cam;
    private InputAction rotateAction;
    private InputAction deltaAction;
    private InputAction scrollAction;
    private InputAction releaseCursorAction;
    private InputAction recaptureAction;
    private bool initialized;
    private bool reportedMissingTarget;
    private bool ownsCursor;
    private bool cursorReleasedByUser;
    private bool settingsWereOpen;
    private bool waitForRightButtonRelease;
    private float yaw;
    private float pitch;
    private float desiredDistance;
    private float currentDistance;
    private float distanceVelocity;
    private float softDistance;
    private float softVelocity;
    private float pivotHeight;
    private float pivotHeightVelocity;
    private Vector3 lastTargetPosition;
    private float smoothedSpeed;
    private bool characterHidden;
    private Renderer[] targetRenderers;
    private ShadowCastingMode[] targetShadowModes;
    private InventoryToggle[] cursorPanels;
    private readonly RaycastHit[] hits = new RaycastHit[16];

    private bool firstPerson;
    private bool hideBoxView;
    private bool acornAim;
    private float acornAimBlend;
    private float acornRecoil;

    public float Yaw => yaw;
    internal bool OrbitInputLocked { get; set; }
    public float Pitch => pitch;
    public bool IsFirstPerson => firstPerson || hideBoxView || acornAim;
    internal bool IsAcornAiming => acornAim;
    internal float AcornAimBlend => acornAimBlend;
    internal bool IsPlayingAcornShot { get; private set; }

    internal void SetAcornShotPlaying(bool playing) => IsPlayingAcornShot = playing;

    internal void SetAcornAim(bool enabled)
    {
        if (acornAim == enabled) return;
        acornAim = enabled;
        if (enabled) cursorReleasedByUser = false;
        else if (!IsFirstPerson) pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    internal void KickAcornShot() => acornRecoil = 1.5f;

    internal void SetHideBoxView(bool enabled)
    {
        hideBoxView = enabled;
        if (!IsFirstPerson) pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    private void Awake()
    {
        cam = GetComponent<UnityEngine.Camera>();
    }

    private void OnEnable()
    {
        if (rotateAction == null)
        {
            rotateAction = new InputAction("Camera Rotate", InputActionType.Button, "<Mouse>/rightButton");
            deltaAction = new InputAction("Camera Delta", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            scrollAction = new InputAction("Camera Zoom", InputActionType.Value, "<Mouse>/scroll/y", expectedControlType: "Axis");
            releaseCursorAction = new InputAction("Camera Release Cursor", InputActionType.Button, "<Keyboard>/escape");
            recaptureAction = new InputAction("Camera Recapture", InputActionType.Button, "<Mouse>/leftButton");
        }

        rotateAction.Enable();
        deltaAction.Enable();
        scrollAction.Enable();
        releaseCursorAction.Enable();
        recaptureAction.Enable();
        cursorPanels = FindObjectsByType<InventoryToggle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        initialized = false;
        reportedMissingTarget = false;
        cursorReleasedByUser = false;
        settingsWereOpen = false;
        waitForRightButtonRelease = false;
    }

    private void OnDisable()
    {
        SetAcornAim(false);
        SetAcornShotPlaying(false);
        acornAimBlend = acornRecoil = 0f;
        rotateAction?.Disable();
        deltaAction?.Disable();
        scrollAction?.Disable();
        releaseCursorAction?.Disable();
        recaptureAction?.Disable();
        ReleaseCursor();
        SetCharacterHidden(false);
    }

    private void OnDestroy()
    {
        ReleaseCursor();
        SetCharacterHidden(false);
        rotateAction?.Dispose();
        deltaAction?.Dispose();
        scrollAction?.Dispose();
        releaseCursorAction?.Dispose();
        recaptureAction?.Dispose();
    }

    private void LateUpdate()
    {
        if (RaidTutorial.IsOpen) return;

        if (target == null)
        {
            if (!reportedMissingTarget)
            {
                Debug.LogError("[ThirdPersonCamera] Missing target; camera update skipped.", this);
                reportedMissingTarget = true;
            }

            initialized = false;
            ReleaseCursor();
            SetCharacterHidden(false);
            return;
        }

        reportedMissingTarget = false;
        float dt = Time.deltaTime;
        float scale = scaleWithTarget ? Mathf.Abs(target.lossyScale.y) : 1f;
        if (scale < 0.0001f) scale = 1f;

        if (!initialized)
            Initialize(scale);

        if (OrbitInputLocked)
            ReleaseCursor();
        else if (!SettingsBlockCameraInput() && !IsPlayingAcornShot)
        {
            UpdateLook();
            if (!hideBoxView && !acornAim) UpdateZoom(scale);
        }

        acornAimBlend = Mathf.MoveTowards(acornAimBlend, acornAim ? 1f : 0f, dt * 8f);
        acornRecoil = Mathf.MoveTowards(acornRecoil, 0f, dt * 9f);
        float targetDistance = acornAim ? 0f : desiredDistance;
        currentDistance = Mathf.SmoothDamp(currentDistance, targetDistance, ref distanceVelocity, smoothTime, Mathf.Infinity, dt);
        // 0 = follow view, 1 = fully at the eyes. Grows as the boom shrinks below Min Distance.
        float fpBlend = hideBoxView ? 1f : (firstPersonZoom || acornAimBlend > 0f)
            ? 1f - Mathf.Clamp01(currentDistance / (minDistance * scale)) : 0f;

        // Follow: exact on the ground plane, smoothed in height (jump/step bob only).
        var targetPos = target.position;
        var flatForward = target.forward; flatForward.y = 0f;
        if (flatForward.sqrMagnitude > 0.0001f) flatForward.Normalize();
        var flatTargetRight = Vector3.Cross(Vector3.up, flatForward);
        float pivotY = targetPos.y + Mathf.Lerp(pivotOffset.y, eyeOffset.y, fpBlend) * scale;
        if (hideBoxView)
        {
            pivotHeight = pivotY;
            pivotHeightVelocity = 0f;
        }
        pivotHeight = Mathf.SmoothDamp(pivotHeight, pivotY, ref pivotHeightVelocity, smoothTime, Mathf.Infinity, dt);
        var pivot = new Vector3(targetPos.x + pivotOffset.x * scale, pivotHeight, targetPos.z + pivotOffset.z * scale);
        pivot += (flatForward * eyeOffset.z + flatTargetRight * eyeOffset.x) * (scale * fpBlend);
        var rotation = Quaternion.Euler(pitch - acornRecoil, yaw, 0f);
        var back = rotation * Vector3.back;
        var flatRight = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;

        // Shoulder shrinks towards Min Distance so the camera never ends up inside the character.
        float zoomT = Mathf.InverseLerp(minDistance * scale, defaultDistance * scale, currentDistance);
        float shoulder = shoulderOffset * scale * Mathf.Lerp(shoulderAtMinDistance, 1f, zoomT) * (1f - fpBlend);

        if (fpBlend > 0.995f)
        {
            // First person: sit at the eyes, no boom, no collision, character hidden (shadow stays).
            transform.SetPositionAndRotation(pivot, rotation);
            UpdateLens(targetPos, dt);
            SetCharacterHidden(true);
            return;
        }

        float radius = collisionRadius * scale;

        // 1) Shoulder: a wall on the shoulder side slides the camera towards the centre line
        //    instead of collapsing the whole camera onto the character.
        float shoulderSign = Mathf.Sign(shoulder);
        float shoulderAbs = Mathf.Abs(shoulder);
        // Extra margin so the boom cast below never starts touching the wall (a touching cast reports 0).
        if (shoulderAbs > 0.0001f)
            shoulderAbs = Mathf.Min(shoulderAbs,
                CastDistance(pivot, flatRight * shoulderSign, shoulderAbs, radius + 0.05f * scale));
        var shoulderPoint = pivot + flatRight * (shoulderSign * shoulderAbs);

        // 2) Boom: from the shoulder point straight back. Soft probe eases in/out, hard probe is instant.
        float hard = CastDistance(shoulderPoint, back, currentDistance, radius);
        // The wide soft probe often starts overlapping a nearby wall; those hits are ignored (the hard probe
        // still prevents clipping), otherwise standing next to a wall would slowly collapse the camera.
        float soft = CastDistance(shoulderPoint, back, currentDistance, radius * softProbeScale, ignoreStartOverlap: true);
        float softTarget = Mathf.Min(currentDistance, soft);
        float softTime = softTarget < softDistance ? smoothTime * 2f : collisionRecoverTime;
        softDistance = Mathf.SmoothDamp(softDistance, softTarget, ref softVelocity, softTime, Mathf.Infinity, dt);
        if (softDistance > currentDistance) softDistance = currentDistance;
        if (hard < softDistance)
        {
            softDistance = hard;
            softVelocity = 0f;
        }

        var position = shoulderPoint + back * softDistance;

        // 3) Final check from the character's centre pivot to the camera (corners the two legs above miss).
        var toCamera = position - pivot;
        float length = toCamera.magnitude;
        if (length > 0.0001f)
        {
            var dir = toCamera / length;
            float clear = CastDistance(pivot, dir, length, radius);
            if (clear < length)
                position = pivot + dir * clear;
        }

        transform.SetPositionAndRotation(position, rotation);

        UpdateLens(targetPos, dt);
        SetCharacterHidden(fpBlend > 0.6f || Vector3.Distance(position, pivot) < hideCharacterDistance * scale);
    }

    private void Initialize(float scale)
    {
        yaw = target.eulerAngles.y;
        pitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);
        desiredDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance) * scale;
        currentDistance = desiredDistance;
        firstPerson = false;
        softDistance = desiredDistance;
        softVelocity = 0f;
        distanceVelocity = 0f;
        pivotHeight = target.position.y + pivotOffset.y * scale;
        pivotHeightVelocity = 0f;
        lastTargetPosition = target.position;
        smoothedSpeed = 0f;
        targetRenderers = target.GetComponentsInChildren<Renderer>(true);
        targetShadowModes = new ShadowCastingMode[targetRenderers.Length];
        for (int i = 0; i < targetRenderers.Length; i++)
            targetShadowModes[i] = targetRenderers[i].shadowCastingMode;
        characterHidden = false;
        if (cam != null)
            cam.nearClipPlane = nearClip;
        initialized = true;
    }

    private void UpdateLook()
    {
        bool uiNeedsCursor = RaidExtraction.ChoosingReturn || AnyCursorPanelOpen();
        bool canLook;
        if (lookMode == LookMode.MouseMove)
        {
            if (releaseCursorAction.WasPressedThisFrame())
                cursorReleasedByUser = true;
            else if (cursorReleasedByUser && recaptureAction.WasPressedThisFrame() && !PointerOverUI())
                cursorReleasedByUser = false;

            canLook = !uiNeedsCursor && !cursorReleasedByUser;
        }
        else
        {
            canLook = !uiNeedsCursor && !waitForRightButtonRelease && rotateAction.IsPressed();
        }

        float lowPitch = IsFirstPerson ? -firstPersonPitchLimit : minPitch;
        float highPitch = IsFirstPerson ? firstPersonPitchLimit : maxPitch;
        if (canLook)
        {
            var delta = deltaAction.ReadValue<Vector2>();
            float sensitivity = rotationSensitivity * GameSettings.MouseSensitivity * Mathf.Lerp(1f, 0.42f, acornAimBlend);
            yaw = Mathf.Repeat(yaw + delta.x * sensitivity, 360f);
            float dy = invertY ? -delta.y : delta.y;
            pitch = Mathf.Clamp(pitch - dy * sensitivity, lowPitch, highPitch);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ownsCursor = true;
        }
        else
        {
            ReleaseCursor();
        }
    }

    private bool SettingsBlockCameraInput()
    {
        if (DebugPanel_TEMP.BlocksEscape)
        {
            ReleaseCursor();
            return true;
        }
        if (SettingsController.IsOpen)
        {
            // Settings owns the cursor while visible. Do not consume this frame's look or zoom.
            settingsWereOpen = true;
            return true;
        }

        if (settingsWereOpen)
        {
            settingsWereOpen = false;
            waitForRightButtonRelease = rotateAction.IsPressed();
            if (lookMode == LookMode.RightMouseDrag) ReleaseCursor();
            // Ignore any motion or scrolling from the frame that dismissed the overlay.
            return true;
        }

        if (waitForRightButtonRelease && !rotateAction.IsPressed()) waitForRightButtonRelease = false;
        return false;
    }

    private void UpdateZoom(float scale)
    {
        if (PointerOverUI())
            return;
        float wheel = scrollAction.ReadValue<float>();
        if (wheel == 0f)
            return;

        float delta; // + = zoom in
        if (useNotchZoom)
        {
            // Windows reports 120 per notch; precision touchpads report small values.
            float notches = Mathf.Abs(wheel) >= 10f ? wheel / 120f : wheel;
            delta = notches * zoomPerNotch * scale;
        }
        else
        {
            delta = wheel * zoomSensitivity * scale;
        }

        float min = minDistance * scale, max = maxDistance * scale;
        if (!firstPersonZoom)
        {
            desiredDistance = Mathf.Clamp(desiredDistance - delta, min, max);
            return;
        }

        if (firstPerson)
        {
            if (delta < 0f)
            {
                firstPerson = false;
                desiredDistance = min;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }
            return;
        }

        float next = desiredDistance - delta;
        if (delta > 0f && next < min - 0.0001f)
        {
            // Stop at Min Distance first; the next notch in goes to first person (like Roblox).
            if (desiredDistance <= min + 0.0001f)
            {
                firstPerson = true;
                desiredDistance = 0f;
            }
            else
            {
                desiredDistance = min;
            }
            return;
        }

        desiredDistance = Mathf.Clamp(next, min, max);
    }

    private void UpdateLens(Vector3 targetPos, float dt)
    {
        if (cam == null)
            return;
        if (dt > 0f)
        {
            var moved = targetPos - lastTargetPosition;
            moved.y = 0f;
            float speed = moved.magnitude / dt;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, 1f - Mathf.Exp(-8f * dt));
        }

        lastTargetPosition = targetPos;
        float boost = speedFovBoost * Mathf.Clamp01(smoothedSpeed / speedForFullBoost);
        cam.fieldOfView = Mathf.Lerp(fieldOfView + boost, fieldOfView * 0.42f, acornAimBlend);
    }

    private float CastDistance(Vector3 origin, Vector3 dir, float length, float radius, bool ignoreStartOverlap = false)
    {
        int count = Physics.SphereCastNonAlloc(origin, radius, dir, hits, length, collisionMask,
            QueryTriggerInteraction.Ignore);
        float best = length;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.collider == null)
                continue;
            var t = hit.collider.transform;
            if (t == target || t.IsChildOf(target))
                continue;
            if (ignoreStartOverlap && hit.distance <= 0f && hit.point == Vector3.zero)
                continue;
            // A cast that starts overlapping reports distance 0; treat that as fully blocked.
            best = Mathf.Min(best, Mathf.Max(0f, hit.distance - 0.02f));
        }

        return best;
    }

    private bool AnyCursorPanelOpen()
    {
        if (cursorPanels == null)
            return false;
        foreach (var panel in cursorPanels)
        {
            if (panel != null && panel.isActiveAndEnabled && panel.IsVisible)
                return true;
        }

        return false;
    }

    private static bool PointerOverUI()
    {
        return Cursor.lockState != CursorLockMode.Locked &&
               EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void SetCharacterHidden(bool hidden)
    {
        if (hidden == characterHidden || targetRenderers == null)
            return;
        for (int i = 0; i < targetRenderers.Length; i++)
        {
            var r = targetRenderers[i];
            if (r == null)
                continue;
            r.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : targetShadowModes[i];
        }

        characterHidden = hidden;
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
