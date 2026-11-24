using UnityEngine;
using UnityEngine.AI;

[DisallowMultipleComponent, RequireComponent(typeof(DogPose), typeof(AudioSource))]
public sealed class DogBrain : MonoBehaviour, IThreatSource
{
    private enum Behavior { Sleeping, Idle, Patrol, Notice, Bark, Calm }

    private const float WakeNoiseThreshold = 8f;

    [SerializeField] private Transform[] patrolSpots;
    [SerializeField] private Transform eyes;
    [SerializeField] private AudioClip barkClip;
    [SerializeField, Min(0.1f)] private float walkSpeed = 1.15f;
    [SerializeField, Min(0.5f)] private float sightRange = 5f;
    [SerializeField, Range(20f, 180f)] private float sightAngle = 110f;
    [SerializeField, Min(0.1f)] private float noticeTime = 0.5f;
    [SerializeField, Min(0.1f)] private float barkInterval = 0.8f;
    [SerializeField, Min(1)] private int maxBarks = 3;
    [SerializeField, Min(0.1f)] private float calmTime = 4f;
    [SerializeField, Min(0f)] private float barkLoudness = 8f;

    private readonly RaycastHit[] sightHits = new RaycastHit[32];
    private NavMeshPath path;
    private Vector3[] corners;
    private int corner;
    private int patrolIndex;
    private Vector3 idleDirection;
    private float floorHeight;
    private float until;
    private int barks;
    private PlayerController player;
    private CharacterController playerBody;
    private NpcBrain resident;
    private DogPose pose;
    private AudioSource barkSource;
    private Behavior behavior;

    // ThreatHud: "?" while it is making up its mind (fills over noticeTime), "!" while barking.
    public bool ThreatActive => isActiveAndEnabled;
    public ThreatLevel ThreatLevel => behavior switch
    {
        Behavior.Bark => ThreatLevel.Alert,
        Behavior.Notice => ThreatLevel.Curious,
        _ => ThreatLevel.None,
    };
    public float ThreatFill => behavior == Behavior.Notice
        ? Mathf.Clamp01(1f - (until - Time.time) / Mathf.Max(0.01f, noticeTime)) : 1f;
    public Vector3 ThreatAnchor =>
        (eyes != null ? eyes.position : transform.position + Vector3.up * 0.55f) + Vector3.up * 0.4f;

    private void Start()
    {
        ThreatHud.Register(this, gameObject);
        pose = GetComponent<DogPose>();
        barkSource = GetComponent<AudioSource>();
        player = FindFirstObjectByType<PlayerController>();
        if (player != null) playerBody = player.GetComponent<CharacterController>();
        resident = FindFirstObjectByType<NpcBrain>();
        path = new NavMeshPath();
        idleDirection = transform.forward;

        floorHeight = transform.position.y;
        if (TryGround(transform.position, out Vector3 floor))
        {
            transform.position = floor;
            floorHeight = floor.y;
        }
        SetBehavior(Behavior.Sleeping);
    }

    private void Update()
    {
        var house = HouseNavigation.Current;
        if (house == null || !house.IsBuilt || Time.deltaTime <= 0f) return;
        float now = Time.time;

        if (behavior == Behavior.Sleeping)
        {
            if (resident == null || resident.AccumulatedPickupNoise < WakeNoiseThreshold) return;
            SetBehavior(Behavior.Idle);
            until = now;
        }

        if (behavior == Behavior.Calm)
        {
            if (now >= until) ResumePatrol();
            return;
        }

        if (CanSeePlayer(house))
        {
            Face(playerBody.bounds.center);
            switch (behavior)
            {
                case Behavior.Notice when now >= until:
                    behavior = Behavior.Bark;
                    barks = 0;
                    Bark(now);
                    break;
                case Behavior.Bark when now >= until:
                    if (barks >= maxBarks) BeginCalm(now);
                    else Bark(now);
                    break;
                case Behavior.Idle:
                case Behavior.Patrol:
                    SetBehavior(Behavior.Notice);
                    until = now + noticeTime;
                    break;
            }
            return;
        }

        if (behavior == Behavior.Bark) { BeginCalm(now); return; }
        if (behavior == Behavior.Notice) ResumePatrol();
        if (behavior == Behavior.Patrol) FollowPath(house, now);
        else
        {
            Face(transform.position + idleDirection);
            if (now >= until) PlanNextSpot(house, now);
        }
    }

    private void SetBehavior(Behavior next)
    {
        behavior = next;
        pose.SetPose(next == Behavior.Patrol, next is Behavior.Notice or Behavior.Bark,
            next == Behavior.Sleeping);
    }

    private void ResumePatrol() => SetBehavior(corners != null ? Behavior.Patrol : Behavior.Idle);

    private void BeginCalm(float now)
    {
        SetBehavior(Behavior.Calm);
        until = now + calmTime;
    }

    private void Bark(float now)
    {
        barks++;
        until = now + barkInterval;
        pose.Bark();
        if (barkClip != null)
        {
            barkSource.clip = barkClip;
            barkSource.Play();
        }
        NoiseBus.Emit(transform.position, barkLoudness, barkInterval, gameObject, NoiseBus.DogBark);
    }

    private bool CanSeePlayer(HouseNavigation house)
    {
        if (player == null || !player.isActiveAndEnabled || playerBody == null || !playerBody.enabled ||
            house.RoomAt(player.transform.position)?.Floor != 1) return false;

        Vector3 origin = eyes != null ? eyes.position : transform.position + Vector3.up * 0.55f;
        Bounds body = playerBody.bounds;
        Vector3 offset = body.center - origin;
        if (offset.sqrMagnitude > sightRange * sightRange) return false;
        Vector3 horizontal = Vector3.ProjectOnPlane(offset, Vector3.up);
        if (horizontal.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, horizontal) > sightAngle * 0.5f)
            return false;
        return ClearView(origin, body.center) || ClearView(origin, body.center + Vector3.up * body.extents.y * 0.7f);
    }

    private bool ClearView(Vector3 from, Vector3 target)
    {
        var delta = target - from;
        float length = delta.magnitude;
        if (length < 0.001f) return true;
        int count = Physics.RaycastNonAlloc(from, delta / length, sightHits, length,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == sightHits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var hit = sightHits[i].transform;
            if (!hit.IsChildOf(transform) && !hit.IsChildOf(player.transform)) return false;
        }
        return true;
    }

    private void Face(Vector3 target)
    {
        Vector3 flat = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        if (flat.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 420f * Time.deltaTime);
    }

    private bool TryGround(Vector3 candidate, out Vector3 position)
    {
        position = default;
        if (!NavMesh.SamplePosition(candidate, out var hit, 0.55f, NavMesh.AllAreas) ||
            Mathf.Abs(hit.position.y - floorHeight) > 0.35f ||
            HouseNavigation.Current?.RoomAt(hit.position)?.Floor != 1) return false;
        position = hit.position;
        return true;
    }

    private void PlanNextSpot(HouseNavigation house, float now)
    {
        until = now + 0.9f;
        if (patrolSpots == null || patrolSpots.Length < 2) return;
        patrolIndex = (patrolIndex + 1) % patrolSpots.Length;
        var spot = patrolSpots[patrolIndex];
        if (spot == null || !TryGround(spot.position, out var goal) ||
            !NavMesh.CalculatePath(transform.position, goal, NavMesh.AllAreas, path) ||
            path.status != NavMeshPathStatus.PathComplete) return;

        Vector3[] planned = path.corners;
        for (int i = 0; i < planned.Length; i++)
        {
            if (Mathf.Abs(planned[i].y - floorHeight) > 0.35f) return;
            if (i > 0 && BlockedDoor(house, planned[i - 1], planned[i])) return;
        }
        if (planned.Length < 2) return;

        corners = planned;
        corner = 1;
        SetBehavior(Behavior.Patrol);
    }

    private static bool BlockedDoor(HouseNavigation house, Vector3 from, Vector3 to)
    {
        var door = house.DoorNear(from, to) ?? house.DoorOnSegment(from, to);
        return door != null && (!door.IsOpen || door.IsMoving);
    }

    private void FollowPath(HouseNavigation house, float now)
    {
        Vector3 goal = corners[corner];
        if (!BlockedDoor(house, transform.position, goal))
        {
            Face(goal);
            transform.position = Vector3.MoveTowards(transform.position, goal, walkSpeed * Time.deltaTime);
            if (transform.position != goal || ++corner < corners.Length) return;
        }

        corners = null;
        SetBehavior(Behavior.Idle);
        idleDirection = transform.forward;
        if (patrolSpots[patrolIndex] != null &&
            (patrolSpots[patrolIndex].position - transform.position).sqrMagnitude < 0.4f)
            idleDirection = patrolSpots[patrolIndex].forward;
        until = now + (patrolIndex == 0 ? 3f : 0.9f);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = eyes != null ? eyes.position : transform.position + Vector3.up * 0.55f;
        Gizmos.color = new Color(1f, 0.78f, 0.35f);
        Gizmos.DrawRay(origin, Quaternion.AngleAxis(sightAngle * -0.5f, Vector3.up) * transform.forward * sightRange);
        Gizmos.DrawRay(origin, Quaternion.AngleAxis(sightAngle * 0.5f, Vector3.up) * transform.forward * sightRange);
        Gizmos.color = new Color(0.44f, 0.88f, 0.74f);
        if (patrolSpots == null) return;
        foreach (var spot in patrolSpots)
            if (spot != null) Gizmos.DrawWireSphere(spot.position, 0.15f);
    }
}
