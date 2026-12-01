using UnityEngine;

// Owns the main camera pose only while the shop holds the town input lock.
internal sealed class ShopkeeperCameraShot
{
    private Camera camera;
    private CapsuleCollider shopkeeper;
    private Pose previousPose;
    private bool previousOrthographic;
    private float previousFieldOfView;

    public void Begin(Camera townCamera, CapsuleCollider subject)
    {
        if (camera != null || townCamera == null || subject == null) return;
        camera = townCamera;
        shopkeeper = subject;
        previousPose = new Pose(camera.transform.position, camera.transform.rotation);
        previousOrthographic = camera.orthographic;
        previousFieldOfView = camera.fieldOfView;
        Frame();
    }

    public void Frame()
    {
        if (camera == null || shopkeeper == null || camera.pixelHeight <= 0 || camera.pixelWidth <= 0) return;
        camera.orthographic = false;
        camera.fieldOfView = 38f;

        // The UI uniformly fits a 1920 x 1080 stage. Aim at the space above the speech bubble.
        float fit = Mathf.Min(camera.pixelWidth / 1920f, camera.pixelHeight / 1080f);
        float stageHeight = 1080f * fit / camera.pixelHeight;
        float halfFov = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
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
        camera.transform.SetPositionAndRotation(focus + toCamera * (depth * screenRay.magnitude), rotation);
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
    }
}
