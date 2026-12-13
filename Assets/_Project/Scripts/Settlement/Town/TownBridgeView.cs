using UnityEngine;

// A low view from the bridge can hide the entire line behind the handrail.
// Reframe only an obstructed deck cast. The normal orbit still handles all
// input, zoom and collision, and supplies the unmodified pose each frame.
internal sealed class TownBridgeView
{
    private readonly Camera camera;
    private readonly ThirdPersonCamera orbit;
    private bool casting, follow;
    private Vector3 eye, focus, start;
    private float yaw, pitch, distance, blend;

    internal TownBridgeView(Camera camera)
    {
        this.camera = camera;
        orbit = camera.GetComponent<ThirdPersonCamera>();
    }

    internal void Frame(TownFishing fishing, Vector3 foot)
    {
        bool deck = fishing.TryGetDeckCast(out var near, out var far, out var geometry);
        if (!deck && blend <= 0)
        {
            casting = false;
            return;
        }
        if (!orbit || !orbit.isActiveAndEnabled || orbit.IsFirstPerson || TownInputLock.IsCameraLocked ||
            (blend > 0 && (foot - start).sqrMagnitude > 1f))
        {
            casting = deck;
            follow = false;
            blend = 0;
            return;
        }

        Transform view = camera.transform;
        Vector3 original = view.position;
        if (deck && !casting)
        {
            start = foot;
            yaw = orbit.Yaw;
            pitch = orbit.Pitch;
            distance = Vector3.Distance(foot, original);
            follow = distance > 1 && (!Visible(near) || !Visible(far)) && FindSide(original, near, far, geometry);
        }
        casting = deck;
        if (blend == 0 && !follow) return;

        // Never pull a player back onto the rail after they moved the camera.
        if (!deck || Mathf.Abs(Mathf.DeltaAngle(yaw, orbit.Yaw)) > 1.5f || Mathf.Abs(pitch - orbit.Pitch) > 1.5f ||
            Mathf.Abs(distance - Vector3.Distance(foot, original)) > .2f || (foot - start).sqrMagnitude > .09f)
            follow = false;

        blend = Mathf.MoveTowards(blend, follow ? 1 : 0, Time.deltaTime / (follow ? .69f : .34f));
        if (blend == 0) return;
        float t = Mathf.SmoothStep(0, 1, blend);
        Vector3 position = Vector3.Lerp(original, eye, t) + Vector3.up * (3.6f * t * (1 - t));
        // Interpolate the point of interest as the eye lifts. Merely rotating
        // the camera on the arc lets the squirrel drop behind the fishing HUD.
        Vector3 originalAim = original + view.forward * Vector3.Distance(foot, original);
        Vector3 aim = Vector3.Lerp(originalAim, focus, t);
        view.SetPositionAndRotation(position, Quaternion.LookRotation(aim - position));
    }

    private bool Visible(Vector3 point)
    {
        Vector3 p = camera.WorldToViewportPoint(point);
        return p.z > 0 && p.x > .08f && p.x < .92f && p.y > .28f && p.y < .90f &&
               Clear(camera.transform.position, point);
    }

    private bool FindSide(Vector3 original, Vector3 near, Vector3 far, TownFishingCast geometry)
    {
        Vector3 forward = Vector3.ProjectOnPlane(far - start, Vector3.up).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        if (Vector3.Dot(original - start, side) < 0) side = -side;
        focus = Vector3.Lerp(start, far, .48f) + Vector3.up * .14f;
        for (int sign = 1; sign >= -1; sign -= 2)
        {
            eye = start + forward * (Vector3.Dot(near - start, forward) + .24f) +
                  side * (sign * 3.65f) + Vector3.up * 2.62f;
            if (Clear(eye, near) && Clear(eye, far) && geometry.ClearSegment(eye, start + Vector3.up * .32f) &&
                geometry.ClearSegment(original, eye)) return true;
        }
        return false;
    }

    private static bool Clear(Vector3 from, Vector3 to) =>
        !Physics.Linecast(from, to, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
}
