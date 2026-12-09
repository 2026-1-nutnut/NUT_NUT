using UnityEngine;

namespace NutNut.Multiplayer
{
    /// <summary>Place at the inside face of a window, with local +Z pointing outdoors.</summary>
    [DisallowMultipleComponent]
    public sealed class MultiplayerWindowPassage : MonoBehaviour
    {
        [SerializeField] private Material frameMaterial;
        [SerializeField, Min(.25f)] private float halfWidth = .58f;
        [SerializeField, Min(.4f)] private float approachDepth = 1.22f;
        [SerializeField] private float floorOffset = -.145f;
        [SerializeField, Min(.2f)] private float outsideDepth = .95f;
        private Transform sash;

        public bool IsOpen { get; private set; }
        public Vector3 InsideApproach => transform.TransformPoint(0f, floorOffset, -.85f);
        public Vector3 OutsideLanding => transform.TransformPoint(0f, floorOffset, outsideDepth);

        private void Awake()
        {
            enabled = MultiplayerRoomServices.ActiveRound.HasValue;
            if (!enabled) return;

            // Draw a distinct operable sash on the inside of the existing house mesh.
            // Only the multiplayer vault moves a pawn across the static exterior shell.
            sash = new GameObject("Hinged window sash").transform;
            sash.SetParent(transform, false);
            sash.localPosition = new Vector3(0f, .94f, -.34f);
            float width = 2f * halfWidth;
            const float height = .71f;
            AddRail("Upper rail", new Vector3(0, 0, 0), new Vector3(width, .055f, .055f));
            AddRail("Lower rail", new Vector3(0, -height, 0), new Vector3(width, .075f, .055f));
            AddRail("Left stile", new Vector3(-halfWidth, -height / 2f, 0), new Vector3(.055f, height, .055f));
            AddRail("Right stile", new Vector3(halfWidth, -height / 2f, 0), new Vector3(.055f, height, .055f));
            AddRail("Handle", new Vector3(0, -height, -.065f), new Vector3(.16f, .04f, .11f));
        }

        private void AddRail(string partName, Vector3 offset, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            var solid = part.GetComponent<BoxCollider>();
            solid.enabled = false;
            Destroy(solid);
            part.transform.SetParent(sash, false);
            part.transform.localPosition = offset;
            part.transform.localScale = size;
            if (frameMaterial != null) part.GetComponent<MeshRenderer>().sharedMaterial = frameMaterial;
        }

        public void SetOpen(bool open)
        {
            IsOpen = open;
            if (sash != null) sash.localRotation = Quaternion.Euler(open ? -82f : 0f, 0f, 0f);
        }

        public bool CanUse(Vector3 feet, CharacterController body)
        {
            if (!isActiveAndEnabled || body == null) return false;
            Vector3 local = transform.InverseTransformPoint(feet);
            if (Mathf.Abs(local.x) > halfWidth || local.z < -approachDepth || local.z > -.18f ||
                Mathf.Abs(local.y - floorOffset) > .4f) return false;

            // The grip is on the room side of the fixed glass and the curtain clearance collider.
            Vector3 grip = transform.TransformPoint(0f, .23f, -.46f);
            Vector3 eyes = feet + transform.up * Mathf.Clamp(body.height * .68f, .14f, 1.15f);
            Vector3 delta = grip - eyes;
            foreach (var hit in Physics.RaycastAll(eyes, delta.normalized, delta.magnitude,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == body || hit.collider.transform.IsChildOf(transform)) continue;
                return false;
            }
            return true;
        }

        public bool CrossedOutward(Vector3 from, Vector3 to)
        {
            if (!isActiveAndEnabled || !IsOpen) return false;
            Vector3 inside = transform.InverseTransformPoint(from);
            Vector3 outside = transform.InverseTransformPoint(to);
            if (inside.z >= 0f || outside.z <= 0f) return false;
            Vector3 crossing = Vector3.Lerp(inside, outside, -inside.z / (outside.z - inside.z));
            return Mathf.Abs(crossing.x) <= halfWidth && crossing.y >= floorOffset - .25f &&
                   crossing.y <= floorOffset + 1.15f;
        }
    }
}
