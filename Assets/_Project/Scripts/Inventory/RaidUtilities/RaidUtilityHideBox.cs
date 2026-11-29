using System.Collections.Generic;
using UnityEngine;

public sealed class RaidUtilityHideBox : MonoBehaviour
{
    private static readonly Quaternion LidOpen = Quaternion.Euler(-106f, 0f, 0f);
    private readonly HashSet<NpcBrain> witnesses = new();
    private readonly List<Collider> ignoredColliders = new();
    private PlayerController player;
    private CharacterController body;
    private PlayerCaptureResponse capture;
    private ThirdPersonCamera raidCamera;
    private NpcBrain[] residents;
    private Transform lid;
    private HidingSpot hiding;
    private WorldItem worldItem;
    private bool entered;
    private Vector3 entryPoint;

    internal bool OpenedByResident { get; private set; }
    internal bool ContainsPlayer => entered && body != null && body.enabled && hiding.Contains(PlayerPoint);
    internal bool IsOpenForGrab => OpenedByResident && (lid == null || Quaternion.Angle(lid.localRotation, LidOpen) < 1f);
    internal bool WasSeenEnteringBy(NpcBrain resident) => witnesses.Contains(resident);
    private Vector3 InteractionPoint => transform.TransformPoint(Vector3.up * .45f);
    private Vector3 PlayerPoint => capture != null ? capture.BodyPosition : body.bounds.center;

    internal void Initialize(PlayerController controller, CharacterController character, ThirdPersonCamera camera,
        NpcBrain[] knownResidents, WorldItem source = null)
    {
        player = controller;
        body = character;
        raidCamera = camera;
        capture = player.GetComponent<PlayerCaptureResponse>();
        residents = knownResidents;
        worldItem = source;
        lid = transform.Find("Lid");

        var inside = new GameObject("Box hiding volume");
        inside.transform.SetParent(transform, false);
        var trigger = inside.AddComponent<BoxCollider>();
        trigger.center = Vector3.up * .46f;
        trigger.size = new Vector3(.91f, .96f, .78f);
        trigger.isTrigger = true;
        hiding = inside.AddComponent<HidingSpot>();
        hiding.enabled = false;
    }

    internal void TryExit()
    {
        if (!ContainsPlayer) return;
        if (Physics.Raycast(entryPoint + Vector3.up * .55f, Vector3.down, out var hit, 1.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            hit.normal.y >= .65f && !RaidUtilityItems.BlockedBetween(PlayerPoint, entryPoint + Vector3.up * .45f,
                player.transform, worldItem != null ? worldItem.transform : transform))
        {
            MovePlayer(hit.point);
            LeaveBox();
        }
    }

    internal bool TryEnter()
    {
        if (entered || body == null || !body.enabled ||
            RaidUtilityItems.BlockedBetween(PlayerPoint, InteractionPoint, player.transform,
                worldItem != null ? worldItem.transform : transform)) return false;
        // Record who saw the squirrel at the entrance, before the box hides it or moves it.
        witnesses.Clear();
        foreach (var resident in residents)
            if (resident != null && resident.CanWitnessBoxEntry(player)) witnesses.Add(resident);
        entryPoint = new Vector3(player.transform.position.x, body.bounds.min.y, player.transform.position.z);
        MovePlayer(transform.position);
        if (!hiding.Contains(PlayerPoint))
        {
            MovePlayer(entryPoint);
            witnesses.Clear();
            return false;
        }
        if (worldItem != null) IgnoreCollisionsWith(worldItem.transform);
        // A resident must not push a hidden squirrel out of the box.
        foreach (var resident in residents)
            if (resident != null) IgnoreCollisionsWith(resident.transform);
        entered = true;
        OpenedByResident = false;
        if (lid != null) lid.localRotation = Quaternion.identity;
        hiding.enabled = true;
        if (raidCamera != null) raidCamera.SetHideBoxView(true);
        return true;
    }

    private void MovePlayer(Vector3 floor)
    {
        float footOffset = player.transform.position.y - body.bounds.min.y;
        body.enabled = false;
        player.transform.position = floor + Vector3.up * (footOffset + .015f);
        body.enabled = true;
        Physics.SyncTransforms();
    }

    private void LateUpdate()
    {
        if (body == null || hiding == null) return;
        if (entered && !ContainsPlayer)
        {
            LeaveBox();
            return;
        }
        if (entered && !OpenedByResident)
        {
            foreach (var resident in witnesses)
            {
                if (!IsClose(resident)) continue;
                if (RaidUtilityItems.BlockedBetween(resident.transform.position + Vector3.up, InteractionPoint,
                        resident.transform, player.transform, worldItem != null ? worldItem.transform : null)) continue;
                OpenedByResident = true;
                break;
            }
        }

        if (lid != null)
        {
            Quaternion destination = OpenedByResident || (!entered && worldItem == null) ? LidOpen : Quaternion.identity;
            lid.localRotation = Quaternion.RotateTowards(lid.localRotation, destination, 260f * Time.deltaTime);
        }
        if (IsOpenForGrab) hiding.enabled = false;
    }

    private void LeaveBox()
    {
        ClearOccupant();
        if (worldItem == null) Destroy(gameObject);
        else if (worldItem.RemainingUses == 0) worldItem.RemoveFromWorld();
    }

    private void OnDisable() => ClearOccupant();

    private void ClearOccupant()
    {
        if (!entered) return;
        entered = false;
        OpenedByResident = false;
        hiding.enabled = false;
        witnesses.Clear();
        foreach (var collider in ignoredColliders)
            if (body != null && collider != null) Physics.IgnoreCollision(body, collider, false);
        ignoredColliders.Clear();
        if (raidCamera != null) raidCamera.SetHideBoxView(false);
    }

    private void IgnoreCollisionsWith(Transform root)
    {
        foreach (var collider in root.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger || Physics.GetIgnoreCollision(body, collider)) continue;
            Physics.IgnoreCollision(body, collider);
            ignoredColliders.Add(collider);
        }
    }

    private bool IsClose(NpcBrain resident) => resident != null && resident.isActiveAndEnabled &&
        !resident.IsSleeping && (resident.transform.position - transform.position).sqrMagnitude < 2.56f;
}
