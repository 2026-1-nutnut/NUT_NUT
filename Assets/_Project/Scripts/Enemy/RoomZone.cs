using System.Collections.Generic;
using UnityEngine;

// A room of the house. The trigger box marks its area; ActivitySpots under it belong to it.
// Door policies decide what the NPC does with a door after passing through it:
//   entering this room -> enterPolicy,  leaving this room into a hall -> exitPolicy.
[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
public sealed class RoomZone : MonoBehaviour
{
    [SerializeField] private string roomId = "Room";
    [SerializeField] private int floor = 1;
    [SerializeField, Tooltip("Halls are passed through, not destinations for door decisions.")]
    private bool isHall;
    [SerializeField] private DoorPolicy enterPolicy = DoorPolicy.LeaveOpen;
    [SerializeField] private DoorPolicy exitPolicy = DoorPolicy.LeaveOpen;
    [SerializeField, Range(0f, 1f), Tooltip("Close probability used by the Chance policy.")]
    private float closeChance = 0.5f;
    [SerializeField, Range(0f, 3f), Tooltip("Daytime preference multiplier for this room.")]
    private float preference = 1f;

    private readonly List<ActivitySpot> spots = new List<ActivitySpot>();
    private BoxCollider area;

    public string RoomId => roomId;
    public int Floor => floor;
    public bool IsHall => isHall;
    public DoorPolicy EnterPolicy => enterPolicy;
    public DoorPolicy ExitPolicy => exitPolicy;
    public float CloseChance => closeChance;
    public float Preference => preference;
    public IReadOnlyList<ActivitySpot> Spots => spots;

    public void Configure(string id, int floorNumber, bool hall, DoorPolicy enter, DoorPolicy exit, float chance, float pref)
    {
        roomId = id; floor = floorNumber; isHall = hall;
        enterPolicy = enter; exitPolicy = exit; closeChance = chance; preference = pref;
    }

    private void Awake() => Collect();

    public void Collect()
    {
        area = GetComponent<BoxCollider>();
        area.isTrigger = true;
        spots.Clear();
        GetComponentsInChildren(true, spots);
        foreach (var spot in spots)
            spot.Room = this;
    }

    public bool Contains(Vector3 point)
    {
        if (area == null) area = GetComponent<BoxCollider>();
        var local = transform.InverseTransformPoint(point) - area.center;
        var half = area.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = isHall ? new Color(0.6f, 0.6f, 0.6f, 0.25f) : new Color(0.2f, 0.7f, 1f, 0.25f);
        Gizmos.DrawWireCube(box.center, box.size);
    }
}
