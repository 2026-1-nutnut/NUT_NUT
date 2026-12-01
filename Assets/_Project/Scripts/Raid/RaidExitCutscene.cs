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
        playing = false;
        for (int i = restoreStage.Count - 1; i >= 0; i--) restoreStage[i]();
        restoreStage.Clear();
    }

    private void OnDisable()
    {
        if (gameObject.scene.isLoaded && GameManager.Instance?.CurrentPhase == DayPhase.NightRaid) Cancel();
        else restoreStage.Clear();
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
        // first-person views hide the body; this is a third-person shot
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
