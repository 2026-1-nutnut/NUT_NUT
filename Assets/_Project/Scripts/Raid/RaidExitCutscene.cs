using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Starts at the exterior marker and moves ahead of the squirrel for a low, front three-quarter tracking shot.
[DisallowMultipleComponent]
public sealed class RaidExitCutscene : MonoBehaviour
{
    [SerializeField] private RaidExtraction extraction;
    [SerializeField] private RaidDoor frontDoor;
    [SerializeField, Tooltip("Where the outside camera starts (looks back at the door).")]
    private Transform cameraPoint;
    [SerializeField] private Transform player;
    [SerializeField] private NpcBrain homeowner;
    [SerializeField] private Camera shotCamera;

    [Header("Timing (seconds)")]
    [SerializeField, Min(0.1f)] private float doorSwing = 0.42f;
    [SerializeField, Min(0f)] private float squirrelDelay = 0.22f;
    [SerializeField, Min(0.5f)] private float shotLength = 2.35f;
    [SerializeField, Min(0.1f)] private float fadeDuration = 0.45f;

    [Header("Motion")]
    [SerializeField, Min(0.5f)] private float squirrelSpeed = 4.6f;
    [SerializeField, Tooltip("Sideways drift of the run, away from the camera (m).")]
    private float runSideOffset = 0.55f;
    [SerializeField, Min(0.1f)] private float homeownerSpeed = 1.6f;
    [SerializeField, Min(10f)] private float fieldOfView = 48f;

    private TitleScreenFade defeatFade;
    private Action recoverDefeat;
    private bool holdsDefeatInput;

    private bool playing;
    private readonly List<Action> restoreStage = new();
    private static readonly int Run = Animator.StringToHash("Base Layer.Run");
    private static readonly int OwnerLook = Animator.StringToHash("Base Layer.LookAround");

    public bool IsPlaying => playing;
    internal float FadeDuration => fadeDuration;

    private void Reset()
    {
        extraction = GetComponent<RaidExtraction>();
    }

    // Returns false when the shot cannot be staged; the caller then leaves the old way (straight fade).
    internal bool TryPlay(Action onFinished)
    {
        if (playing || !isActiveAndEnabled) return false;
        if (extraction == null || frontDoor == null || cameraPoint == null || player == null) return false;
        if (shotCamera == null) shotCamera = Camera.main;
        if (shotCamera == null) return false;
        playing = true;
        StartCoroutine(Play(onFinished));
        return true;
    }

    internal void Cancel()
    {
        StopAllCoroutines();
        if (defeatFade != null) defeatFade.Cancel();
        defeatFade = null;
        recoverDefeat = null;
        playing = false;
        RestoreStage();
    }

    private void RestoreStage()
    {
        for (int i = restoreStage.Count - 1; i >= 0; i--) restoreStage[i]();
        restoreStage.Clear();
    }

    private void OnDisable()
    {
        if (gameObject.scene.isLoaded && GameManager.Instance?.CurrentPhase == DayPhase.NightRaid)
        {
            if (recoverDefeat != null) recoverDefeat();
            else Cancel();
        }
        else
        {
            if (defeatFade != null) defeatFade.Cancel();
            ReleaseDefeatInput();
            restoreStage.Clear();
            recoverDefeat = null;
        }
    }

    private IEnumerator Play(Action onFinished)
    {
        Vector3 doorPoint = extraction.transform.position;
        Vector3 outward = Vector3.ProjectOnPlane(extraction.Outward, Vector3.up).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, outward);
        // run away from the side the camera sits on, so the squirrel passes beside the lens rather than into it
        float camSide = Mathf.Sign(Vector3.Dot(cameraPoint.position - doorPoint, side));
        if (camSide == 0f) camSide = 1f;
        Vector3 runSide = -side * camSide;

        RememberPose(player);
        FreezePlayer();
        var squirrelAnimator = player.GetComponentInChildren<Animator>();
        PrepareAnimator(squirrelAnimator);
        bool squirrelRunStarted = false;
        HideHud();

        // --- squirrel: back inside the doorway, facing out
        Vector3 start = Ground(doorPoint - outward * 0.55f);
        player.SetPositionAndRotation(start, Quaternion.LookRotation(outward, Vector3.up));

        // --- door: back to closed, then it bursts open on screen
        frontDoor.GetClosedPose(out Vector3 closedPos, out Quaternion closedRot, out Vector3 closedScale);
        Transform leaf = frontDoor.transform;
        RememberPose(leaf);
        Suspend(frontDoor);
        Quaternion openRot = closedRot * Quaternion.Euler(0f, 90f, 0f);
        leaf.localPosition = closedPos; leaf.localRotation = closedRot; leaf.localScale = closedScale;

        // --- homeowner: glimpsed in the hall behind, running for the door, too late
        Transform owner = null;
        Animator ownerAnim = null;
        Vector3 ownerStart = default, ownerStop = default;
        if (homeowner != null)
        {
            owner = homeowner.transform;
            RememberPose(owner);
            Suspend(homeowner);
            Suspend(homeowner.GetComponentInChildren<NpcAnimatorBridge>());
            ownerAnim = homeowner.GetComponentInChildren<Animator>();
            PrepareAnimator(ownerAnim);
            if (ownerAnim != null)
            {
                RememberPose(ownerAnim.transform);
                ownerAnim.transform.localPosition = Vector3.zero;
            }
            ownerStart = Ground(doorPoint - outward * 3.55f + runSide * 0.36f);
            ownerStop = Ground(doorPoint - outward * 1.65f + runSide * 0.25f);
            owner.SetPositionAndRotation(ownerStart, Quaternion.LookRotation(outward, Vector3.up));
        }

        // --- camera: take the main camera over
        RememberPose(shotCamera.transform);
        Suspend(shotCamera.GetComponent<ThirdPersonCamera>());
        float oldFov = shotCamera.fieldOfView;
        restoreStage.Add(() => { if (shotCamera != null) shotCamera.fieldOfView = oldFov; });
        shotCamera.fieldOfView = fieldOfView;
        Transform cam = shotCamera.transform;
        Vector3 cam0 = cameraPoint.position;
        Vector3 lookDoor = doorPoint + Vector3.up * 0.55f;
        cam.SetPositionAndRotation(cam0, Quaternion.LookRotation(lookDoor - cam0, Vector3.up));
        Vector3 look = lookDoor, lookVel = Vector3.zero;
        bool fadeStarted = false;
        float t = 0f;
        Vector3 squirrelPos = start;
        float runDistance = 0f;
        bool ownerRunStarted = false;
        while (t < shotLength)
        {
            float dt = Time.deltaTime;
            t += dt;

            // door swing with a slight overshoot so it bangs open
            float d = Mathf.Clamp01(t / doorSwing);
            float swing = d < 1f ? 1f - Mathf.Pow(1f - d, 3f) : 1f;
            swing += Mathf.Sin(Mathf.Clamp01((t - doorSwing) / 0.25f) * Mathf.PI) * 0.06f * (t > doorSwing ? 1f : 0f);
            leaf.localRotation = Quaternion.SlerpUnclamped(closedRot, openRot, swing);

            // squirrel bolts out once the gap is wide enough, accelerating hard, curving away from the lens
            if (t > squirrelDelay)
            {
                float run = t - squirrelDelay;
                float speed = squirrelSpeed * Mathf.Clamp01(run / 0.18f);
                if (!squirrelRunStarted)
                {
                    squirrelRunStarted = true;
                    PlayState(squirrelAnimator, Run);
                }
                if (squirrelAnimator != null) squirrelAnimator.speed = Mathf.Lerp(1f, 2f, speed / squirrelSpeed);
                runDistance += speed * dt;
                float curve = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.2f, 6.3f, runDistance));
                Vector3 next = Ground(start + outward * runDistance + runSide * (runSideOffset * curve));
                next.y = Mathf.MoveTowards(squirrelPos.y, next.y, dt * 1.8f);
                Vector3 heading = next - squirrelPos; heading.y = 0f;
                squirrelPos = next;
                player.position = next;
                if (heading.sqrMagnitude > 1e-6f)
                    player.rotation = Quaternion.Slerp(player.rotation, Quaternion.LookRotation(heading, Vector3.up), 1f - Mathf.Exp(-14f * dt));
            }

            // homeowner runs up the hall and pulls up short at the doorway
            if (owner != null && t >= squirrelDelay + 0.12f)
            {
                if (!ownerRunStarted)
                {
                    ownerRunStarted = true;
                    PlayState(ownerAnim, Run);
                }
                owner.position = Vector3.MoveTowards(owner.position, ownerStop, homeownerSpeed * dt);
                if (owner.position == ownerStop)
                {
                    PlayState(ownerAnim, OwnerLook);
                    owner = null;
                }
            }

            // Move in from the establishing shot, then match the squirrel's speed from in front of its face.
            float closeUp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 3.2f, runDistance));
            float finish = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.2f, 7f, runDistance));
            Vector3 follow = squirrelPos + outward * Mathf.Lerp(1.32f, 0.72f, finish)
                + side * camSide * Mathf.Lerp(0.76f, 0.45f, finish)
                + Vector3.up * (Mathf.Lerp(0.42f, 0.3f, finish) + 0.018f * Mathf.Sin(t * 12f));
            Vector3 camPos = Vector3.Lerp(cam0, follow, closeUp);
            Vector3 lookTarget = Vector3.Lerp(lookDoor, squirrelPos + Vector3.up * 0.2f, closeUp);
            look = Vector3.SmoothDamp(look, lookTarget, ref lookVel, Mathf.Lerp(0.11f, 0.035f, closeUp),
                Mathf.Infinity, dt);
            Quaternion rot = Quaternion.LookRotation(look - camPos, Vector3.up);
            float doorShock = Mathf.Clamp01(1f - Mathf.Abs(t - doorSwing) * 12f);
            rot *= Quaternion.Euler(Mathf.Sin(t * 46f) * doorShock * 0.8f,
                Mathf.Sin(t * 10f) * closeUp * 0.28f, Mathf.Sin(t * 5f) * closeUp * 1.8f);
            cam.SetPositionAndRotation(camPos, rot);
            shotCamera.fieldOfView = Mathf.Lerp(fieldOfView, fieldOfView - 12f, closeUp);

            if (!fadeStarted && t >= shotLength - fadeDuration)
            {
                fadeStarted = true;
                onFinished?.Invoke();
            }
            yield return null;
        }
        if (!fadeStarted) onFinished?.Invoke();
        playing = false;
    }

    internal bool TryPlayDefeat(NpcBrain captor, PlayerCaptureResponse capture, Action finish, Action recover)
    {
        if (playing || !isActiveAndEnabled || extraction == null || frontDoor == null || cameraPoint == null ||
            capture == null || capture.transform != player || captor == null) return false;
        if (shotCamera == null) shotCamera = Camera.main;
        if (shotCamera == null) return false;
        var animator = captor.GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman) return false;
        var head = animator.GetBoneTransform(HumanBodyBones.Head);
        var thigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        var shin = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        var foot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (head == null || thigh == null || shin == null || foot == null) return false;

        playing = true;
        recoverDefeat = recover;
        StartCoroutine(PlayDefeat(captor, capture, animator, head, thigh, shin, foot, finish));
        return true;
    }

    private IEnumerator PlayDefeat(NpcBrain captor, PlayerCaptureResponse capture, Animator animator,
        Transform head, Transform thigh, Transform shin, Transform foot, Action finish)
    {
        Transform owner = captor.transform;
        var character = capture.GetComponent<CharacterController>();
        Vector3 bodyOffset = character.center;
        Vector3 squirrelFace = bodyOffset + new Vector3(0f, character.height * 0.17f, character.radius * 0.56f);
        var visibleBody = player.GetComponentInChildren<SkinnedMeshRenderer>();
        if (visibleBody != null)
        {
            foreach (var bone in visibleBody.bones)
            {
                if (bone == null || !bone.name.EndsWith("Head", StringComparison.OrdinalIgnoreCase)) continue;
                squirrelFace = player.InverseTransformPoint(bone.position) + Vector3.forward * 0.035f;
                break;
            }
        }

        HideHud();
        Suspend(FindFirstObjectByType<GrabFeedback>());
        Suspend(capture.GetComponent<RaidAcornSling>());
        RevealPlayerModel();
        RememberPose(shotCamera.transform);
        Suspend(shotCamera.GetComponent<ThirdPersonCamera>());
        float previousFov = shotCamera.fieldOfView;
        float previousNearClip = shotCamera.nearClipPlane;
        restoreStage.Add(() =>
        {
            if (shotCamera == null) return;
            shotCamera.fieldOfView = previousFov;
            shotCamera.nearClipPlane = previousNearClip;
        });
        shotCamera.nearClipPlane = 0.035f;
        holdsDefeatInput = true;
        TownInputLock.Lock();
        restoreStage.Add(ReleaseDefeatInput);

        var fillObject = new GameObject("Defeat Close-up Light");
        fillObject.transform.SetParent(transform, false);
        var fill = fillObject.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.color = new Color(1f, 0.87f, 0.72f);
        fill.range = 2f;
        fill.intensity = 0.38f;
        restoreStage.Add(() => { if (fillObject != null) Destroy(fillObject); });

        // Both close-ups happen at the catch location while the hand still drives the squirrel pose.
        capture.FaceSidewaysWhileHeld = true;
        restoreStage.Add(() => { if (capture != null) capture.FaceSidewaysWhileHeld = false; });
        yield return null;
        yield return FrameFace(() => player.TransformPoint(squirrelFace) + Vector3.up * 0.03f,
            () => player.forward, fill, 0.77f, 0.85f, 0.56f, -0.27f);
        capture.FaceSidewaysWhileHeld = false;
        yield return FrameFace(() => head.position + owner.forward * 0.055f + Vector3.up * 0.025f,
            () => owner.forward, fill, 0.82f, 1.20f, 0.72f, 0.25f);
        defeatFade = TitleScreenFade.Begin();
        yield return defeatFade.DipToBlack(0.36f);
        yield return null;
        Destroy(fillObject);

        // Reset the stage behind black. The player remains captured throughout the shot.
        Vector3 doorPoint = extraction.transform.position;
        Vector3 outward = Vector3.ProjectOnPlane(extraction.Outward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, outward);
        Vector3 cameraStart = cameraPoint.position;
        Vector3 cameraSide = right * (Vector3.Dot(cameraStart - doorPoint, right) >= 0f ? 1f : -1f);
        Vector3 doorFocus = doorPoint + Vector3.up * 0.65f;
        Vector3 closer = doorPoint + outward * 2.7f + cameraSide * 0.30f + Vector3.up * 0.45f;
        Quaternion facingOut = Quaternion.LookRotation(outward, Vector3.up);

        RememberPose(owner);
        RememberPose(player);
        capture.DefeatPoseControlled = true;
        restoreStage.Add(() => { if (capture != null) capture.DefeatPoseControlled = false; });
        owner.SetPositionAndRotation(Ground(doorPoint - outward * 0.73f - right * 0.12f), facingOut);

        var bridge = captor.GetComponent<NpcAnimatorBridge>();
        Suspend(bridge);
        PrepareAnimator(animator);
        RememberPose(animator.transform);
        animator.transform.localPosition = Vector3.zero;
        int idle = Animator.StringToHash("Base Layer.Idle");
        if (animator.HasState(0, idle))
        {
            animator.Play(idle, 0, 0f);
            animator.Update(0f);
        }
        Suspend(animator);
        RememberPose(thigh);
        RememberPose(shin);
        Quaternion thighIdle = thigh.localRotation;
        Quaternion shinIdle = shin.localRotation;

        Transform leaf = frontDoor.transform;
        RememberPose(leaf);
        Suspend(frontDoor);
        frontDoor.GetClosedPose(out Vector3 closedPos, out Quaternion closedRot, out Vector3 closedScale);
        leaf.SetLocalPositionAndRotation(closedPos, closedRot);
        leaf.localScale = closedScale;
        Quaternion openRot = closedRot * Quaternion.Euler(0f, 90f, 0f);

        const float kickHipAngle = -59f;
        const float kickKneeAngle = 8f;
        PoseKick(kickHipAngle, kickKneeAngle);
        Vector3 launch = foot.position + outward * 0.12f - Vector3.up * 0.08f;
        PoseKick(0f, 0f);
        Vector3 poisedPosition = new Vector3(launch.x, doorPoint.y + 0.06f, launch.z);
        player.SetPositionAndRotation(poisedPosition, facingOut);
        AimShot(cameraStart, doorFocus, 38f);
        defeatFade.Reveal();
        while (defeatFade != null && TitleScreenFade.IsActive) yield return null;
        defeatFade = null;

        const float impactAt = 0.80f;
        for (float t = 0f; t < impactAt; t += ShotDelta)
        {
            float door = Ease(t / 0.48f);
            leaf.localRotation = Quaternion.Slerp(closedRot, openRot, door);
            float windup = Ease((t - 0.40f) / 0.23f);
            float strike = Ease((t - 0.63f) / (impactAt - 0.63f));
            PoseKick(Mathf.Lerp(21f * windup, kickHipAngle, strike), Mathf.Lerp(44f * windup, kickKneeAngle, strike));
            player.position = Vector3.Lerp(poisedPosition, launch, Mathf.Pow(strike, 3f));
            AimShot(Vector3.Lerp(cameraStart, closer, Ease(t / impactAt)), doorFocus, Mathf.Lerp(38f, 37f, door));
            yield return null;
        }

        PoseKick(kickHipAngle, kickKneeAngle);
        player.SetPositionAndRotation(launch, facingOut);
        captor.PlayExpulsionImpact(player.TransformPoint(bodyOffset));
        const float flightBeforeFade = 0.70f;
        bool fading = false;
        for (float t = 0f; t < flightBeforeFade + fadeDuration; t += ShotDelta)
        {
            float follow = Ease(t / 0.42f);
            float close = Ease(t / flightBeforeFade);
            float recoil = Ease(t / 0.46f);
            PoseKick(Mathf.Lerp(kickHipAngle, 0f, recoil), Mathf.Lerp(kickKneeAngle, 0f, recoil));
            Vector3 airborne = launch + outward * (5.2f * t) - cameraSide * (0.36f * t)
                + Vector3.up * (2.2f * t - 1.45f * t * t);
            player.SetPositionAndRotation(airborne, facingOut * Quaternion.Euler(-18f - 175f * t, 35f * t, 175f * t));
            Vector3 face = player.TransformPoint(squirrelFace);
            Vector3 tracking = airborne + outward * Mathf.Lerp(1.65f, 0.69f, close)
                + cameraSide * Mathf.Lerp(0.46f, 0.38f, close) + Vector3.up * 0.24f;
            AimShot(Vector3.Lerp(closer, tracking, follow), Vector3.Lerp(doorFocus, face, follow),
                Mathf.Lerp(37f, 33f, follow));
            if (!fading && t >= flightBeforeFade)
            {
                fading = true;
                finish();
                if (!playing) yield break;
            }
            yield return null;
        }
        if (!fading) finish();

        void PoseKick(float hipAngle, float kneeAngle)
        {
            thigh.localRotation = thighIdle;
            shin.localRotation = shinIdle;
            thigh.rotation = Quaternion.AngleAxis(hipAngle, right) * thigh.rotation;
            shin.rotation = Quaternion.AngleAxis(kneeAngle, right) * shin.rotation;
        }
    }

    private IEnumerator FrameFace(Func<Vector3> focusOf, Func<Vector3> frontOf, Light fill, float duration, float wide, float close,
        float sideOffset)
    {
        Vector3 initialFocus = focusOf();
        Vector3 front = Vector3.ProjectOnPlane(frontOf(), Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, front);
        Vector3 elevatedFront = front + Vector3.up * 0.07f;
        Vector3 cameraSide = right * sideOffset;
        Vector3 direction = (elevatedFront + cameraSide).normalized;
        Vector3 opposite = (elevatedFront - cameraSide).normalized;
        float room = RoomForCloseUp(initialFocus, direction, wide);
        ChooseAngle(opposite);
        if (room < close)
        {
            ChooseAngle((front + Vector3.up * 0.45f + right * 1.65f).normalized);
            ChooseAngle((front + Vector3.up * 0.45f - right * 1.65f).normalized);
        }

        for (float t = 0f; t < duration; t += ShotDelta)
        {
            float zoom = Ease(t / (duration * 0.8f));
            Vector3 focus = focusOf();
            float desiredDistance = Mathf.Lerp(wide, close, zoom);
            float distance = RoomForCloseUp(focus, direction, desiredDistance);
            float fov = Mathf.Lerp(54f, 45f, zoom);
            if (distance < desiredDistance)
                fov = Mathf.Min(78f, 2f * Mathf.Rad2Deg *
                    Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * desiredDistance / distance));
            fill.transform.position = focus + direction * 0.78f + right * 0.14f + Vector3.up * 0.15f;
            AimShot(focus + direction * distance, focus, fov);
            yield return null;
        }

        void ChooseAngle(Vector3 candidate)
        {
            float candidateRoom = RoomForCloseUp(initialFocus, candidate, wide);
            if (candidateRoom <= room + 0.1f) return;
            room = candidateRoom;
            direction = candidate;
        }
    }

    private static float RoomForCloseUp(Vector3 focus, Vector3 direction, float distance) =>
        Physics.SphereCast(focus, 0.05f, direction, out var obstacle, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? Mathf.Max(0.10f, obstacle.distance - 0.05f) : distance;

    private void AimShot(Vector3 position, Vector3 focus, float fov)
    {
        shotCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position, Vector3.up));
        shotCamera.fieldOfView = fov;
    }

    private void ReleaseDefeatInput()
    {
        if (!holdsDefeatInput) return;
        holdsDefeatInput = false;
        TownInputLock.Unlock();
    }

    private static float Ease(float value) => Mathf.SmoothStep(0f, 1f, value);
    private static float ShotDelta => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

    private void FreezePlayer()
    {
        Suspend(player.GetComponent<PlayerController>());
        Suspend(player.GetComponent<PlayerInputReader>());
        Suspend(player.GetComponent<PlayerInteractor>());
        Suspend(player.GetComponent<PlayerCaptureResponse>());
        Suspend(player.GetComponent<RaidAcornSling>());
        Suspend(player.GetComponent<SandboxSquirrelAnimation>());
        var cc = player.GetComponent<CharacterController>();
        if (cc != null && cc.enabled)
        {
            restoreStage.Add(() => { if (cc != null) cc.enabled = true; });
            cc.enabled = false;
        }
        // Keep interpolation and physics from writing an older pose over the cinematic movement.
        var body = player.GetComponent<Rigidbody>();
        if (body != null)
        {
            var interpolation = body.interpolation;
            bool wasKinematic = body.isKinematic, detectedCollisions = body.detectCollisions;
            restoreStage.Add(() =>
            {
                if (body == null) return;
                body.detectCollisions = detectedCollisions;
                body.isKinematic = wasKinematic;
                body.interpolation = interpolation;
            });
            body.interpolation = RigidbodyInterpolation.None;
            body.isKinematic = true;
            body.detectCollisions = false;
        }
        RevealPlayerModel();
    }

    private void RevealPlayerModel()
    {
        foreach (var r in player.GetComponentsInChildren<Renderer>(true))
        {
            if (r.shadowCastingMode != ShadowCastingMode.ShadowsOnly) continue;
            restoreStage.Add(() => { if (r != null) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; });
            r.shadowCastingMode = ShadowCastingMode.On;
        }
    }

    private void HideHud()
    {
        foreach (var hud in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (hud.gameObject.scene == gameObject.scene && hud.isRootCanvas && hud.renderMode != RenderMode.WorldSpace)
                Suspend(hud);
    }

    private void Suspend(Behaviour behaviour)
    {
        if (behaviour == null || !behaviour.enabled) return;
        restoreStage.Add(() => { if (behaviour != null) behaviour.enabled = true; });
        behaviour.enabled = false;
    }

    private void RememberPose(Transform target)
    {
        Vector3 position = target.localPosition;
        Quaternion rotation = target.localRotation;
        Vector3 scale = target.localScale;
        restoreStage.Add(() =>
        {
            if (target == null) return;
            target.SetLocalPositionAndRotation(position, rotation);
            target.localScale = scale;
        });
    }

    private void PrepareAnimator(Animator animator)
    {
        if (animator == null) return;
        bool rootMotion = animator.applyRootMotion;
        float speed = animator.speed;
        restoreStage.Add(() =>
        {
            if (animator == null) return;
            animator.applyRootMotion = rootMotion;
            animator.speed = speed;
        });
        animator.applyRootMotion = false;
        animator.speed = 1f;
    }

    private static void PlayState(Animator animator, int state)
    {
        if (animator != null && animator.HasState(0, state)) animator.CrossFadeInFixedTime(state, 0.08f, 0);
    }

    private static Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
            p.y = hit.point.y;
        return p;
    }
}
