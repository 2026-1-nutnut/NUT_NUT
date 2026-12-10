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

        if (primaryLeaf.IsOpenOrOpening)
            secondaryLeaf.BeginOpening();
        else if (secondaryLeaf.IsOpenOrOpening)
            primaryLeaf.BeginOpening();
    }

    [ContextMenu("Open Doorway in Play Mode")]
    public void OpenForPreview()
    {
        if (!Application.isPlaying)
            return;

        primaryLeaf?.BeginOpening();
        secondaryLeaf?.BeginOpening();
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
