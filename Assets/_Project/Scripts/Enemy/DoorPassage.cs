using UnityEngine;

// One doorway the NPC can walk through. Sits next to the door leaf's RaidDoor.
// HouseNavigation connects the two sides with a NavMesh link; NpcBrain stops at the link, opens the door
// if needed, walks through, then closes it or leaves it open according to the room policies.
[DisallowMultipleComponent]
public sealed class DoorPassage : MonoBehaviour
{
    [SerializeField] private RaidDoor door;
    [SerializeField, Min(0.3f), Tooltip("Distance of each link end from the door plane (clear of the swinging leaf).")]
    private float sideDistance = 1.0f;
    [SerializeField] private bool overridePolicy;
    [SerializeField] private DoorPolicy policyOverride = DoorPolicy.LeaveOpen;
    [SerializeField, Min(0.05f)] private float closeDuration = 0.6f;

    private Transform leafTransform;
    private Vector3 planeCenter;
    private Vector3 planeNormal;
    private bool closing;
    private float closeT;
    private Vector3 closeFromPos, closeToPos, closeFromScale, closeToScale;
    private Quaternion closeFromRot, closeToRot;

    public RaidDoor Door => door;
    public RoomZone PositiveRoom { get; private set; }
    public RoomZone NegativeRoom { get; private set; }
    public bool IsClosing => closing;
    public bool IsOpen => door != null && RaidDoorNpcAccess.IsOpenOrOpening(door) && !closing;
    public bool IsMoving => closing || (door != null && RaidDoorNpcAccess.IsOpening(door));
    public bool HasPolicyOverride => overridePolicy;
    public DoorPolicy PolicyOverride => policyOverride;
    public int OpenCount { get; private set; }
    public int CloseCount { get; private set; }

    public void Configure(RaidDoor raidDoor) => door = raidDoor;

    private void Awake() => Cache();

    public void Cache(bool resetLinkEnds = false)
    {
        if (door == null) door = GetComponentInChildren<RaidDoor>(true);
        if (door == null) return;
        if (resetLinkEnds || leafTransform != door.transform) hasLinkEnds = false;
        leafTransform = door.transform;
        var leaf = door.GetComponent<BoxCollider>();
        RaidDoorNpcAccess.GetClosedPose(door, out var pos, out var rot, out _);
        var parent = leafTransform.parent;
        var worldRot = parent != null ? parent.rotation * rot : rot;
        var worldPos = parent != null ? parent.TransformPoint(pos) : pos;
        planeCenter = worldPos + worldRot * Vector3.Scale(leaf.center, leafTransform.lossyScale);
        planeCenter.y = worldPos.y; // floor level of the doorway
        planeNormal = worldRot * Vector3.forward; planeNormal.y = 0f; planeNormal.Normalize();
    }

    private bool hasLinkEnds;
    private Vector3 linkPositive, linkNegative;

    // Link end on the +normal (positive) or -normal side, at floor level (the NavMesh point once linked).
    public Vector3 EndPoint(bool positive)
    {
        if (hasLinkEnds) return positive ? linkPositive : linkNegative;
        return planeCenter + planeNormal * (positive ? sideDistance : -sideDistance);
    }

    public void SetLinkEnds(Vector3 positive, Vector3 negative)
    {
        linkPositive = positive; linkNegative = negative; hasLinkEnds = true;
    }
    public Vector3 Center => planeCenter;
    public Vector3 Normal => planeNormal;
    public bool IsPositiveSide(Vector3 point) => Vector3.Dot(point - planeCenter, planeNormal) > 0f;

    public void ResolveRooms(System.Collections.Generic.IList<RoomZone> rooms)
    {
        PositiveRoom = NegativeRoom = null;
        var p = EndPoint(true) + Vector3.up * 0.5f;
        var n = EndPoint(false) + Vector3.up * 0.5f;
        foreach (var r in rooms)
        {
            if (PositiveRoom == null && r.Contains(p)) PositiveRoom = r;
            if (NegativeRoom == null && r.Contains(n)) NegativeRoom = r;
        }
    }

    public bool RequestOpen(Vector3 from)
    {
        if (door == null || closing) return false;
        if (RaidDoorNpcAccess.IsOpenOrOpening(door)) return true;
        bool ok = RaidDoorNpcAccess.TryOpenFrom(door, from);
        if (ok) OpenCount++;
        return ok;
    }

    public bool CanClose(Transform asker) => door != null && !closing && RaidDoorNpcAccess.IsOpened(door) &&
                                              RaidDoorNpcAccess.CanClose(door, asker);

    public bool BeginClose(Transform asker)
    {
        if (!CanClose(asker)) return false;
        RaidDoorNpcAccess.GetClosedPose(door, out closeToPos, out closeToRot, out closeToScale);
        closeFromPos = leafTransform.localPosition;
        closeFromRot = leafTransform.localRotation;
        closeFromScale = leafTransform.localScale;
        closeT = 0f;
        closing = true;
        CloseCount++;
        return true;
    }

    private void Update() => Tick(Time.deltaTime);

    public void Tick(float deltaTime)
    {
        if (!closing) return;
        closeT = Mathf.MoveTowards(closeT, 1f, deltaTime / closeDuration);
        float e = Mathf.SmoothStep(0f, 1f, closeT);
        leafTransform.localPosition = Vector3.Lerp(closeFromPos, closeToPos, e);
        leafTransform.localRotation = Quaternion.Slerp(closeFromRot, closeToRot, e);
        leafTransform.localScale = Vector3.Lerp(closeFromScale, closeToScale, e);
        if (closeT < 1f) return;
        closing = false;
        RaidDoorNpcAccess.MarkClosed(door);
    }

    private void OnDrawGizmos()
    {
        if (door == null) return;
        if (!Application.isPlaying) Cache();
        Gizmos.color = new Color(1f, 0.85f, 0.2f);
        Gizmos.DrawLine(EndPoint(true), EndPoint(false));
        Gizmos.DrawWireSphere(EndPoint(true), 0.12f);
        Gizmos.DrawWireSphere(EndPoint(false), 0.12f);
    }
}
