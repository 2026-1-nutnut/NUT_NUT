using UnityEngine;

internal sealed class RaidAcornShotCamera
{
    private const float FlightScreenSeconds = 0.68f;
    private const float MaximumScreenSeconds = 1.65f;
    private const float ImpactScreenSeconds = 0.45f;
    private const float LensClearance = 0.065f;
    private static RaidAcornShotCamera active;
    private readonly ThirdPersonCamera rig;
    private readonly Camera view;
    private readonly Transform player;
    private readonly RaycastHit[] cameraHits = new RaycastHit[16];
    private float previousScale;
    private float appliedScale;
    private float deadline;
    private float impactUntil;
    private Vector3 direction;
    private Vector3 contact;
    private Vector3 framePosition;
    private Vector3 frameFocus;
    private float frameFov;
    private IThreatSource target;
    private bool hasFrame;

    internal bool IsPlaying => active == this;
    internal static bool IsActive => active != null;
    internal static void Interrupt() => active?.Stop();

    internal RaidAcornShotCamera(ThirdPersonCamera cameraRig, Camera cameraView, Transform shooter)
    {
        rig = cameraRig;
        view = cameraView;
        player = shooter;
    }

    internal bool Begin(Vector3 shotDirection, Vector3 hitPoint, IThreatSource subject, float flightSeconds)
    {
        if (IsActive || !Mathf.Approximately(Time.timeScale, 1f)) return false;
        target = subject;
        direction = shotDirection;
        contact = hitPoint;
        previousScale = Time.timeScale;
        appliedScale = Mathf.Clamp(flightSeconds / FlightScreenSeconds, 0.065f, 0.52f);
        deadline = Time.unscaledTime + MaximumScreenSeconds;
        impactUntil = 0f;
        hasFrame = false;
        active = this;
        Time.timeScale = appliedScale;
        rig.SetAcornShotPlaying(true);
        return true;
    }

    internal void Impact(Vector3 hitPoint, IThreatSource subject)
    {
        if (!IsPlaying) return;
        target = subject;
        contact = hitPoint;
        impactUntil = Time.unscaledTime + ImpactScreenSeconds;
        deadline = impactUntil;
    }

    internal void TrackPrediction(Vector3 hitPoint, IThreatSource subject)
    {
        contact = hitPoint;
        target = subject;
    }

    internal void Draw(Vector3 projectile)
    {
        if (!IsPlaying) return;
        if (Time.unscaledTime >= deadline || !Mathf.Approximately(Time.timeScale, appliedScale) ||
            view == null || rig == null || target is not Component subject || subject == null || !target.ThreatActive)
        {
            Stop();
            return;
        }

        bool impact = impactUntil > 0f;
        Vector3 forward = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);

        Vector3 position;
        Vector3 focus;
        float fov;
        if (impact)
        {
            Vector3 head = target.ThreatAnchor;
            float rise = Mathf.Clamp(head.y - contact.y, 0.25f, 2.2f);
            bool lying = subject is NpcBrain { Posture: NpcPosture.Lie };
            focus = Vector3.Lerp(contact, head - Vector3.up * 0.16f, 0.50f);
            if (lying) focus = Vector3.Lerp(focus, subject.transform.position + Vector3.up * 0.35f, 0.42f);
            float distance = 1.05f + rise * 0.54f + (lying ? 0.42f : 0f);
            Vector3 back = -forward * distance + Vector3.up * (0.14f + rise * 0.10f);
            position = FrameSide(focus, back, right * (0.52f + rise * 0.16f), subject.transform);
            fov = 58f;
        }
        else
        {
            float remaining = Vector3.Distance(projectile, contact);
            Vector3 anchor = projectile + Vector3.up * 0.04f;
            Vector3 back = -forward * 0.58f + Vector3.up * 0.16f;
            position = FrameSide(anchor, back, right * 0.31f, subject.transform);
            focus = projectile + direction * Mathf.Min(remaining * 0.24f, 0.58f);
            focus.y += Mathf.Min(remaining * 0.06f, 0.14f);
            fov = 51f;
        }

        // Hold the last clear view if the projectile or impact adjoins a wall.
        if ((focus - position).sqrMagnitude < 0.065f)
        {
            if (hasFrame) ApplyFrame();
            return;
        }

        if (impact && hasFrame)
        {
            float blend = 1f - Mathf.Exp(-24f * Time.unscaledDeltaTime);
            Vector3 blended = Vector3.Lerp(framePosition, position, blend);
            if (Clearance(focus, blended - focus, subject.transform) >= (blended - focus).magnitude - 0.01f)
                position = blended;
            focus = Vector3.Lerp(frameFocus, focus, blend);
            fov = Mathf.Lerp(frameFov, fov, blend);
        }
        framePosition = position;
        frameFocus = focus;
        frameFov = fov;
        hasFrame = true;
        ApplyFrame();
    }

    private Vector3 FrameSide(Vector3 anchor, Vector3 rear, Vector3 sideways, Transform subject)
    {
        Vector3 preferred = rear + sideways;
        float first = Clearance(anchor, preferred, subject);
        if (first >= preferred.magnitude - 0.01f) return anchor + preferred;
        Vector3 alternate = rear - sideways;
        float second = Clearance(anchor, alternate, subject);
        return second > first + 0.07f
            ? anchor + alternate.normalized * second
            : anchor + preferred.normalized * first;
    }

    private float Clearance(Vector3 anchor, Vector3 offset, Transform subject)
    {
        float length = offset.magnitude;
        if (length < 0.001f) return 0f;
        Vector3 heading = offset / length;
        int count = Physics.SphereCastNonAlloc(anchor, LensClearance, heading, cameraHits, length,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        var results = cameraHits;
        if (count == results.Length)
        {
            results = Physics.SphereCastAll(anchor, LensClearance, heading, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            count = results.Length;
        }
        for (int i = 0; i < count; i++)
        {
            var hit = results[i];
            if (hit.collider == null || hit.transform.IsChildOf(player) || hit.transform.IsChildOf(subject)) continue;
            length = Mathf.Min(length, Mathf.Max(0f, hit.distance - 0.03f));
        }
        return length;
    }

    private void ApplyFrame()
    {
        Vector3 look = frameFocus - framePosition;
        if (look.sqrMagnitude < 0.0001f) return;
        view.transform.SetPositionAndRotation(framePosition, Quaternion.LookRotation(look, Vector3.up));
        view.fieldOfView = frameFov;
    }

    internal void Stop()
    {
        if (!IsPlaying) return;
        if (Mathf.Approximately(Time.timeScale, appliedScale)) Time.timeScale = previousScale;
        if (rig != null) rig.SetAcornShotPlaying(false);
        active = null;
        target = null;
    }
}
