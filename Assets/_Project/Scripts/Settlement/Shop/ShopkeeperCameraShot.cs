using UnityEngine;

// Owns the main camera pose only while the shop holds the town input lock.
// Begin records the current camera; Advance + Frame ease it from there to the shopkeeper shot
// (moveSeconds, smooth-step), so the camera glides in instead of cutting. IsSettled turns true on arrival.
internal sealed class ShopkeeperCameraShot
{
    private const float ShotFieldOfView = 38f;

    private Camera camera;
    private CapsuleCollider shopkeeper;
    private Pose previousPose;
    private bool previousOrthographic;
    private float previousFieldOfView;
    private float moveSeconds;
    private float blend = 1f;

    // 카메라가 상점 시점에 다 도착했는지. 카메라나 비버가 없으면 기다릴 것이 없으므로 true.
    public bool IsSettled => camera == null || blend >= 1f;

    public void Begin(Camera townCamera, CapsuleCollider subject, float glideSeconds = 0f)
    {
        if (camera != null || townCamera == null || subject == null) return;
        camera = townCamera;
        shopkeeper = subject;
        previousPose = new Pose(camera.transform.position, camera.transform.rotation);
        previousOrthographic = camera.orthographic;
        previousFieldOfView = camera.fieldOfView;
        moveSeconds = Mathf.Max(0f, glideSeconds);
        blend = moveSeconds > 0f ? 0f : 1f;
        Frame();
    }

    public void Advance(float deltaTime)
    {
        if (camera == null) return;
        blend = moveSeconds > 0f ? Mathf.Min(1f, blend + deltaTime / moveSeconds) : 1f;
    }

    public void Frame()
    {
        if (camera == null || shopkeeper == null || camera.pixelHeight <= 0 || camera.pixelWidth <= 0) return;
        camera.orthographic = false;

        // The UI uniformly fits a 1920 x 1080 stage. Aim at the space above the speech bubble.
        // The shot is solved for the final field of view so the target pose does not drift during the glide.
        float fit = Mathf.Min(camera.pixelWidth / 1920f, camera.pixelHeight / 1080f);
        float stageHeight = 1080f * fit / camera.pixelHeight;
        float halfFov = Mathf.Tan(ShotFieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector3 screenRay = new Vector3(
            (1662f - 960f) * fit * 2f / camera.pixelWidth * camera.aspect * halfFov,
            (540f - 550f) * fit * 2f / camera.pixelHeight * halfFov, 1f);

        Transform model = shopkeeper.transform;
        float height = model.TransformVector(Vector3.up * shopkeeper.height).magnitude;
        Vector3 focus = model.TransformPoint(shopkeeper.center
            + shopkeeper.height * new Vector3(0, 0.16f, 0.18f));
        Vector3 front = Vector3.ProjectOnPlane(model.forward, Vector3.up).normalized;
        Vector3 toCamera = (Quaternion.AngleAxis(-12f, Vector3.up) * front + 0.12f * Vector3.up).normalized;
        float depth = height / (2f * halfFov * 0.56f * stageHeight);
        Quaternion rotation = Quaternion.LookRotation(-toCamera, Vector3.up)
            * Quaternion.FromToRotation(screenRay, Vector3.forward);
        Vector3 position = focus + toCamera * (depth * screenRay.magnitude);

        float t = Mathf.SmoothStep(0f, 1f, blend);
        camera.fieldOfView = Mathf.Lerp(previousFieldOfView, ShotFieldOfView, t);
        camera.transform.SetPositionAndRotation(
            Vector3.Lerp(previousPose.position, position, t),
            Quaternion.Slerp(previousPose.rotation, rotation, t));
    }

    public void End()
    {
        if (camera != null)
        {
            camera.transform.SetPositionAndRotation(previousPose.position, previousPose.rotation);
            camera.fieldOfView = previousFieldOfView;
            camera.orthographic = previousOrthographic;
        }
        camera = null;
        shopkeeper = null;
        blend = 1f;
    }
}
