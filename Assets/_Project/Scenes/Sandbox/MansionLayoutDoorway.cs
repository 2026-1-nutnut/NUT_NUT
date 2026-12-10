using UnityEngine;

[DisallowMultipleComponent]
public sealed class MansionLayoutDoorway : MonoBehaviour
{
    [SerializeField] private RaidDoor primaryLeaf;
    [SerializeField] private RaidDoor secondaryLeaf;

    private void LateUpdate()
    {
        if (primaryLeaf == null || secondaryLeaf == null)
            return;

        if (primaryLeaf.IsOpening)
            OpenLeaf(secondaryLeaf);
        else if (secondaryLeaf.IsOpening)
            OpenLeaf(primaryLeaf);
    }

    [ContextMenu("Open Doorway in Play Mode")]
    public void OpenForPreview()
    {
        if (!Application.isPlaying)
            return;

        OpenLeaf(primaryLeaf);
        OpenLeaf(secondaryLeaf);
    }

    private static void OpenLeaf(RaidDoor leaf)
    {
        if (leaf == null || leaf.IsOpenOrOpening || leaf.Leaf == null)
            return;

        Vector3 center = leaf.Leaf.center;
        if (!leaf.TryOpenFrom(leaf.transform.TransformPoint(center + Vector3.back)))
            leaf.TryOpenFrom(leaf.transform.TransformPoint(center + Vector3.forward));
    }

    [ContextMenu("Reset Doorway in Play Mode")]
    public void ResetForPreview()
    {
        if (!Application.isPlaying)
            return;

        ResetLeaf(primaryLeaf);
        ResetLeaf(secondaryLeaf);
    }

    private static void ResetLeaf(RaidDoor leaf)
    {
        if (leaf == null)
            return;

        leaf.GetClosedPose(out var position, out var rotation, out var scale);
        leaf.transform.SetLocalPositionAndRotation(position, rotation);
        leaf.transform.localScale = scale;
        leaf.MarkClosed();
    }
}
