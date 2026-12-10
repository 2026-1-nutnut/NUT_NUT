using UnityEngine;
using UnityEngine.Rendering;

namespace NutNut.Multiplayer
{
    internal sealed class RaidBat : MonoBehaviour
    {
        public const float SwingDuration = .45f;
        private Mesh mesh;
        private Material wood;
        private Transform hand;
        private float swingStarted = float.NegativeInfinity;

        public static RaidBat Create(Transform owner, Transform hand)
        {
            var bat = new GameObject("House owner bat").AddComponent<RaidBat>();
            bat.transform.SetParent(owner, false);
            bat.hand = hand;
            bat.mesh = CreateMesh();
            var filter = bat.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = bat.mesh;
            var renderer = bat.gameObject.AddComponent<MeshRenderer>();
            bat.wood = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(.58f, .32f, .15f)
            };
            bat.wood.SetFloat("_Smoothness", .23f);
            renderer.sharedMaterial = bat.wood;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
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

        private static Mesh CreateMesh()
        {
            // Bat length and radius along the grip, taper and barrel.
            var profile = new[]
            {
                new Vector2(-.08f, 0f), new Vector2(-.07f, .028f), new Vector2(-.04f, .028f),
                new Vector2(-.035f, .017f), new Vector2(.19f, .019f), new Vector2(.42f, .043f),
                new Vector2(.66f, .051f), new Vector2(.72f, .038f), new Vector2(.73f, 0f)
            };
            const int sides = 12;
            var vertices = new Vector3[profile.Length * sides];
            var triangles = new int[(profile.Length - 1) * sides * 6];
            int index = 0;
            for (int ring = 0; ring < profile.Length; ring++)
            for (int side = 0; side < sides; side++)
            {
                float angle = side * (2f * Mathf.PI / sides);
                int current = ring * sides + side;
                vertices[current] = new Vector3(Mathf.Cos(angle) * profile[ring].y, profile[ring].x,
                    Mathf.Sin(angle) * profile[ring].y);
                if (ring == profile.Length - 1) continue;
                int next = ring * sides + (side + 1) % sides;
                triangles[index++] = current;
                triangles[index++] = current + sides;
                triangles[index++] = next;
                triangles[index++] = next;
                triangles[index++] = current + sides;
                triangles[index++] = next + sides;
            }
            var batMesh = new Mesh { name = "Wooden bat", vertices = vertices, triangles = triangles };
            batMesh.RecalculateNormals();
            return batMesh;
        }

        private void OnDestroy()
        {
            if (Application.isPlaying)
            {
                Destroy(mesh);
                Destroy(wood);
            }
            else
            {
                DestroyImmediate(mesh);
                DestroyImmediate(wood);
            }
        }
    }
}
