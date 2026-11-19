using System.Reflection;
using UnityEngine;

// TEMP adapter: lets NPCs read and close a RaidDoor without editing RaidDoor while its player-side work is
// in progress. Opening goes through RaidDoor.TryOpen (the NPC asks from the handle like the squirrel).
// Closing: DoorPassage animates the leaf back to RaidDoor's own closed pose, then MarkClosed resets the
// door so the squirrel can open it again.
// Replace with RaidDoor.Close()/IsOpen once RaidDoor exposes them, then delete this file.
public static class RaidDoorNpcAccess
{
    private static readonly FieldInfo OpenedField = Field("opened");
    private static readonly FieldInfo OpeningField = Field("opening");
    private static readonly FieldInfo ProgressField = Field("progress");
    private static readonly FieldInfo ClosedPositionField = Field("closedPosition");
    private static readonly FieldInfo ClosedRotationField = Field("closedRotation");
    private static readonly FieldInfo ClosedScaleField = Field("closedScale");
    private static readonly FieldInfo ClimbableField = Field("climbable");

    private static FieldInfo Field(string name) =>
        typeof(RaidDoor).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

    public static bool IsAvailable => OpenedField != null && OpeningField != null && ProgressField != null &&
                                      ClosedRotationField != null && ClosedPositionField != null;

    public static bool IsOpened(RaidDoor door) => (bool)OpenedField.GetValue(door);
    public static bool IsOpening(RaidDoor door) => (bool)OpeningField.GetValue(door);
    public static bool IsOpenOrOpening(RaidDoor door) => IsOpened(door) || IsOpening(door);

    public static bool TryOpenFrom(RaidDoor door, Vector3 standPoint)
    {
        if (IsOpenOrOpening(door)) return true;
        var leaf = door.GetComponent<BoxCollider>();
        bool positive = door.transform.InverseTransformPoint(standPoint).z > leaf.center.z;
        // Ask from the handle on the NPC's side so the squirrel-sized reach check passes.
        var origin = door.GetHandlePosition(positive) + door.GetHandleOutward(positive) * 0.05f;
        return door.TryOpen(origin, out _);
    }

    public static void GetClosedPose(RaidDoor door, out Vector3 localPosition, out Quaternion localRotation, out Vector3 localScale)
    {
        localPosition = (Vector3)ClosedPositionField.GetValue(door);
        localRotation = (Quaternion)ClosedRotationField.GetValue(door);
        localScale = ClosedScaleField != null ? (Vector3)ClosedScaleField.GetValue(door) : door.transform.localScale;
        // RaidDoor.Awake has not run (edit mode): the door is in its authored, closed pose.
        if (localRotation.x == 0f && localRotation.y == 0f && localRotation.z == 0f && localRotation.w == 0f)
        {
            var t = door.transform;
            localPosition = t.localPosition; localRotation = t.localRotation; localScale = t.localScale;
        }
    }

    public static void MarkClosed(RaidDoor door)
    {
        OpenedField.SetValue(door, false);
        OpeningField.SetValue(door, false);
        ProgressField.SetValue(door, 0f);
        if (ClimbableField != null && ClimbableField.GetValue(door) is Behaviour climbable)
            climbable.enabled = true;
    }

    // Nothing but the door (and the asking NPC) where the closed leaf goes.
    public static bool CanClose(RaidDoor door, Transform ignoreRoot)
    {
        var leaf = door.GetComponent<BoxCollider>();
        var t = door.transform;
        var parent = t.parent;
        GetClosedPose(door, out var closedPosition, out var closedRotation, out _);
        var worldRot = parent != null ? parent.rotation * closedRotation : closedRotation;
        var worldPos = parent != null ? parent.TransformPoint(closedPosition) : closedPosition;
        var center = worldPos + worldRot * Vector3.Scale(leaf.center, t.lossyScale);
        var half = Vector3.Scale(leaf.size, t.lossyScale) * 0.5f;
        half.z += 0.25f; // a little room on both faces
        foreach (var c in Physics.OverlapBox(center, half, worldRot, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (c == leaf || c.transform.IsChildOf(t) || (parent != null && c.transform == parent)) continue;
            if (c is CharacterController || c.GetComponentInParent<NpcBrain>() != null) return false;
        }
        // The final closed pose alone misses a resident standing in the swing arc.
        // Include the requesting NPC: the leaf must never sweep through their body.
        int samples = Mathf.Max(1, Mathf.CeilToInt(Quaternion.Angle(t.localRotation, closedRotation) / 8f));
        var sweepHalf = Vector3.Scale(leaf.size, t.lossyScale) * 0.5f + Vector3.one * 0.035f;
        for (int i = 0; i <= samples; i++)
        {
            float progress = i / (float)samples;
            var localRotation = Quaternion.Slerp(t.localRotation, closedRotation, progress);
            var localPosition = Vector3.Lerp(t.localPosition, closedPosition, progress);
            var rotation = parent != null ? parent.rotation * localRotation : localRotation;
            var position = parent != null ? parent.TransformPoint(localPosition) : localPosition;
            var sweepCenter = position + rotation * Vector3.Scale(leaf.center, t.lossyScale);
            foreach (var c in Physics.OverlapBox(sweepCenter, sweepHalf, rotation,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (c == leaf || c.transform.IsChildOf(t)) continue;
                if (c is CharacterController || c.GetComponentInParent<NpcBrain>() != null ||
                    c.GetComponentInParent<PlayerController>() != null) return false;
            }
        }
        return true;
    }
}
