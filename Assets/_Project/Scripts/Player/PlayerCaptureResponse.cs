using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(60), DisallowMultipleComponent]
[RequireComponent(typeof(PlayerController), typeof(CharacterController))]
public sealed class PlayerCaptureResponse : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Behaviour visualDriver;
    [SerializeField, Min(0.2f)] private float stunDuration = 1.15f;
    [SerializeField, Min(0.1f)] private float immunityAfterRecovery = 2.5f;
    [SerializeField, Min(0.1f)] private float throwSpeed = 2.6f;

    [Header("Lives per raid")]
    [SerializeField, Min(1)] private int startingLives = 2;
    [SerializeField, Min(0.05f)] private float defeatFadeSeconds = .8f;

    private PlayerController player;
    private CharacterController character;
    private PlayerInteractor interactor;
    private Rigidbody body;
    private CapsuleCollider ragdollShape;
    private bool thrown;
    private bool activeCapture;
    private float releasedAt;
    private float immuneUntil;
    private bool animatorWasEnabled;
    private bool driverWasEnabled;
    private bool interactorWasEnabled;
    private readonly Collider[] recoveryHits = new Collider[64];
    private Vector3 priorPosition;
    private Vector3 caughtBodyOffset;
    private int capturesTaken;
    private RaidHealthHud healthHud;
    private RaidExtraction extraction;
    private bool returningToTown;

    public NpcBrain Captor { get; private set; }
    public int RemainingLives => Mathf.Max(0, startingLives - capturesTaken);
    public bool IsReturningToTown => returningToTown;
    public bool CanBeCaught => RemainingLives > 0 && !activeCapture && Time.time >= immuneUntil && isActiveAndEnabled;
    public bool IsCaptured => activeCapture;
    public bool IsThrown => thrown;
    internal bool DefeatPoseControlled { get; set; }
    internal bool FaceSidewaysWhileHeld { get; set; }
    public Vector3 BodyPosition => character != null && character.enabled
        ? character.bounds.center : body != null ? body.worldCenterOfMass : transform.position;
    public Vector3 HeadPosition => character != null && character.enabled
        ? character.bounds.center + Vector3.up * character.bounds.extents.y * 0.7f : BodyPosition;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        character = GetComponent<CharacterController>();
        interactor = GetComponent<PlayerInteractor>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (visualDriver == null) visualDriver = GetComponent("SandboxSquirrelAnimation") as Behaviour;
        body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.mass = 0.35f;
        // CharacterController owns the normal Update pose. Physics interpolation
        // would overwrite it with an older pose, making the player lag behind a
        // pushed object and repeatedly leave/re-enter the push state.
        body.interpolation = RigidbodyInterpolation.None;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.linearDamping = 0.25f;
        body.angularDamping = 1.2f;
        var shape = new GameObject("Capture Physics");
        shape.transform.SetParent(transform, false);
        ragdollShape = shape.AddComponent<CapsuleCollider>();
        ragdollShape.center = character.center;
        ragdollShape.height = character.height;
        ragdollShape.radius = character.radius;
        ragdollShape.enabled = false;
    }

    private void OnEnable()
    {
        healthHud ??= new RaidHealthHud(gameObject.scene, startingLives);
        healthHud.Show(RemainingLives);
    }

    internal bool TryCatch(NpcBrain npc)
    {
        if (!CanBeCaught || npc == null) return false;
        Captor = npc;
        activeCapture = true;
        thrown = false;
        priorPosition = transform.position;
        caughtBodyOffset = transform.position - character.bounds.center;
        animatorWasEnabled = animator != null && animator.enabled;
        driverWasEnabled = visualDriver != null && visualDriver.enabled;
        interactorWasEnabled = interactor != null && interactor.enabled;
        player.BeginCaptured();
        if (visualDriver != null) visualDriver.enabled = false;
        if (animator != null) animator.enabled = false;
        if (interactor != null) interactor.enabled = false;
        character.enabled = false;
        ragdollShape.enabled = false;
        capturesTaken++;
        healthHud.Show(RemainingLives);
        if (RemainingLives == 0)
        {
            if (extraction == null) extraction = FindFirstObjectByType<RaidExtraction>();
            if (extraction != null && !extraction.HasFrontDoor)
                returningToTown = extraction.TryReturnToTown(RaidEndReason.Caught, DiscardItemsOnExpulsion, AllowRecovery,
                    Mathf.Max(.05f, defeatFadeSeconds));
        }
        return true;
    }

    internal bool TryPlayDefeat()
    {
        if (returningToTown) return true;
        if (RemainingLives != 0 || Captor == null) return false;
        if (extraction == null) extraction = FindFirstObjectByType<RaidExtraction>();
        returningToTown = extraction != null &&
            extraction.TryPlayDefeat(Captor, this, DiscardItemsOnExpulsion, RecoverAfterDefeat,
                Mathf.Max(.05f, defeatFadeSeconds));
        return returningToTown;
    }

    internal void Throw(Vector3 forward)
    {
        if (!activeCapture || thrown || IsReturningToTown) return;
        Captor = null;
        thrown = true;
        releasedAt = Time.time;
        ragdollShape.enabled = true;
        body.useGravity = true;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.linearVelocity = Vector3.ProjectOnPlane(forward, Vector3.up).normalized * throwSpeed
            + Vector3.down * 2f;
        body.angularVelocity = transform.right * 10f + Vector3.up * 3.5f;
        body.WakeUp();
        if (RemainingLives == 0) AllowRecovery();
    }

    private void LateUpdate()
    {
        healthHud.UpdateSafeArea();
        if (!activeCapture || DefeatPoseControlled) return;
        if (!thrown)
        {
            if (Captor == null || !Captor.isActiveAndEnabled) { Throw(transform.forward); return; }
            Vector3 facing = FaceSidewaysWhileHeld ? Captor.transform.right : -Captor.transform.forward;
            transform.SetPositionAndRotation(Captor.CatchHandPosition + caughtBodyOffset,
                Quaternion.LookRotation(facing, Vector3.up) * Quaternion.Euler(0, 0, 20));
            return;
        }
        if (returningToTown) return;
        bool settled = Time.time - releasedAt >= stunDuration &&
            Physics.Raycast(body.worldCenterOfMass, Vector3.down, 0.35f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (!settled && Time.time - releasedAt < 5f) return;
        TryRecover();
    }

    private void TryRecover()
    {
        Vector3 feet = body.position;
        if (Physics.Raycast(body.worldCenterOfMass + Vector3.up * 0.15f, Vector3.down, out RaycastHit ground,
            2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            feet = ground.point + Vector3.up * 0.025f;
        else if (Time.time - releasedAt >= 5f)
            feet = priorPosition;
        float radius = character.radius * Mathf.Abs(transform.lossyScale.x);
        float height = character.height * Mathf.Abs(transform.lossyScale.y);
        Vector3 low = feet + Vector3.up * radius;
        Vector3 high = feet + Vector3.up * Mathf.Max(radius, height - radius);
        int count = Physics.OverlapCapsuleNonAlloc(low, high, radius * 0.9f, recoveryHits,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == recoveryHits.Length) return;
        for (int i = 0; i < count; i++)
            if (!recoveryHits[i].transform.IsChildOf(transform)) return;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        body.useGravity = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        ragdollShape.enabled = false;
        transform.SetPositionAndRotation(feet, Quaternion.Euler(0, transform.eulerAngles.y, 0));
        activeCapture = false;
        thrown = false;
        character.enabled = true;
        immuneUntil = Time.time + immunityAfterRecovery;
        if (animator != null) animator.enabled = animatorWasEnabled;
        if (visualDriver != null) visualDriver.enabled = driverWasEnabled;
        if (interactor != null) interactor.enabled = interactorWasEnabled;
        player.EndCaptured();
    }

    private void AllowRecovery()
    {
        capturesTaken = Mathf.Max(0, startingLives - 1);
        if (isActiveAndEnabled) healthHud.Show(RemainingLives);
        returningToTown = false;
    }

    private void RecoverAfterDefeat()
    {
        AllowRecovery();
        Throw(Captor != null ? Captor.transform.forward : transform.forward);
    }

    private static void DiscardItemsOnExpulsion()
    {
        var inventory = InventoryProvider.Current;
        if (inventory is PlayerInventory playerInventory)
        {
            playerInventory.DiscardItemsOnExpulsion();
            return;
        }
        if (inventory == null) return;

        // Snapshot each unit before removing: GetItems is a live bag-only view,
        // and repeated references represent multiple items in a stack.
        var items = new List<ItemData>(inventory.GetItems());
        foreach (var item in items) inventory.Remove(item);
    }

    private void OnDisable()
    {
        healthHud?.Hide();
        returningToTown = false;
        DefeatPoseControlled = false;
        FaceSidewaysWhileHeld = false;
        if (!activeCapture || player == null) return;
        Captor = null;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        body.useGravity = false;
        ragdollShape.enabled = false;
        activeCapture = false;
        thrown = false;
        character.enabled = true;
        if (animator != null) animator.enabled = animatorWasEnabled;
        if (visualDriver != null) visualDriver.enabled = driverWasEnabled;
        if (interactor != null) interactor.enabled = interactorWasEnabled;
        player.EndCaptured();
    }

    private void OnDestroy() => healthHud?.Dispose();
}
