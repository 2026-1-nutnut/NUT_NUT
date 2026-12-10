using UnityEngine;

namespace NutNut.Multiplayer
{
    internal sealed class RaidBat : MonoBehaviour
    {
        public const float SwingDuration = .45f;
        private Transform hand;
        private float swingStarted = float.NegativeInfinity;

        public static RaidBat Create(Transform owner, Transform hand, GameObject model)
        {
            var bat = Instantiate(model, owner).AddComponent<RaidBat>();
            bat.name = "House owner bat";
            bat.hand = hand;
            foreach (var renderer in bat.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bat.Pose(null);
            return bat;
        }

        public void Swing() => swingStarted = Time.unscaledTime;

        public void Pose(Transform view)
        {
            bool firstPerson = view != null;
            var pivot = firstPerson ? view : transform.parent;
            Vector3 grip = firstPerson ? new Vector3(.21f, -.21f, .43f) : new Vector3(.32f, .94f, .24f);
            var rest = Quaternion.Euler(24f, 0f, -23f);
            var windup = Quaternion.Euler(-15f, 0f, -64f);
            var followThrough = Quaternion.Euler(47f, -38f, 73f);
            float t = Mathf.Clamp01((Time.unscaledTime - swingStarted) / SwingDuration);
            Quaternion pose;
            if (t < .23f)
                pose = Quaternion.Slerp(rest, windup, Mathf.SmoothStep(0f, 1f, t / .23f));
            else if (t < .60f)
                pose = Quaternion.Slerp(windup, followThrough, Mathf.SmoothStep(0f, 1f, (t - .23f) / .37f));
            else
                pose = Quaternion.Slerp(followThrough, rest, Mathf.SmoothStep(0f, 1f, (t - .60f) / .40f));
            grip.x -= .20f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .23f) / .77f));
            transform.localScale = Vector3.one * (firstPerson ? .63f : 1f);
            Vector3 position = !firstPerson && hand != null ? hand.position : pivot.TransformPoint(grip);
            transform.SetPositionAndRotation(position, pivot.rotation * pose);
        }
    }
}
