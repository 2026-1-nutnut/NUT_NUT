using System.Collections.Generic;
using UnityEngine;

// A place the squirrel can hide in (under a dining table or a desk): a trigger box covering the space under the
// furniture. Residents cannot see a squirrel inside one unless they saw it go in, or it moves right next to them
// (NpcBrain.CanSeeSquirrel). Hiding never blocks a grab that is already under way.
[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
public sealed class HidingSpot : MonoBehaviour
{
    private static readonly List<HidingSpot> active = new List<HidingSpot>();
    private BoxCollider box;

    public static IReadOnlyList<HidingSpot> Active => active;

    private void Awake()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true;
    }

    private void OnEnable() { if (!active.Contains(this)) active.Add(this); }
    private void OnDisable() => active.Remove(this);

    public bool Contains(Vector3 point)
    {
        if (box == null) box = GetComponent<BoxCollider>();
        var local = transform.InverseTransformPoint(point) - box.center;
        var half = box.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    public static bool IsHidden(Vector3 point)
    {
        for (int i = 0; i < active.Count; i++)
            if (active[i] != null && active[i].Contains(point)) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active.Clear();

    private void OnDrawGizmos()
    {
        var b = GetComponent<BoxCollider>();
        if (b == null) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.35f, 0.75f, 1f, 0.25f);
        Gizmos.DrawCube(b.center, b.size);
        Gizmos.color = new Color(0.35f, 0.75f, 1f, 0.9f);
        Gizmos.DrawWireCube(b.center, b.size);
    }
}
