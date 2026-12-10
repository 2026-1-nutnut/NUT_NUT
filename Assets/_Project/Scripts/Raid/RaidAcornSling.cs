using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(75), DisallowMultipleComponent]
internal sealed class RaidAcornSling : MonoBehaviour
{
    private const float ShotRange = 14f;
    private const float ShotSpeed = 28f;
    private const float ShotRadius = 0.028f;
    private const float FireInterval = 0.48f;
    private const float StunSeconds = 3f;
    private readonly RaycastHit[] hits = new RaycastHit[32];

    private PlayerController player;
    private CharacterController body;
    private ThirdPersonCamera cameraRig;
    private Camera view;
    private InventoryToggle inventoryToggle;
    private PlayerInteractor interactor;
    private PlayerInventory inventory;
    private RaidAcornEffects effects;
    private RaidAcornScope scope;
    private RaidAcornShotCamera shotCamera;
    private bool started;
    private ItemData aimedRound;
    private int aimSlot;
    private bool fireRequested;
    private float nextShotAt;
    private float remainingFlight;
    private Vector3 shotPosition;
    private Vector3 shotDirection;
    private static bool acornHintShown;
    private static bool fireworkHintShown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPickupHints() => acornHintShown = fireworkHintShown = false;

    internal static bool IsAcorn(ItemData item) => item != null && item.id == "acorn";

    internal void Initialize(PlayerController owner, CharacterController controller, ThirdPersonCamera rig, Camera cameraView)
    {
        player = owner;
        body = controller;
        cameraRig = rig;
        view = cameraView;
        shotCamera = new RaidAcornShotCamera(rig, cameraView, transform);
    }

    private void Start()
    {
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
        interactor = GetComponent<PlayerInteractor>();
        started = true;
        WatchPlayer();
    }

    private void OnEnable()
    {
        if (started) WatchPlayer();
    }

    private void WatchPlayer()
    {
        if (interactor != null) interactor.OnPickedUp += HandlePickedUp;
        InventoryProvider.OnCurrentChanged += BindInventory;
        BindInventory(InventoryProvider.Current);
    }

    private void HandlePickedUp(ItemData item)
    {
        if (inventoryToggle == null) return;
        if (IsAcorn(item) && player.SupportsRaidLocomotion && !acornHintShown) acornHintShown = true;
        else if (RaidUtilityItems.IsFirework(item) && !fireworkHintShown) fireworkHintShown = true;
        else return;
        inventoryToggle.ShowRangedControlsHint(item);
    }

    private void BindInventory(IInventory current)
    {
        var next = current as PlayerInventory;
        if (ReferenceEquals(inventory, next)) return;
        shotCamera?.Stop();
        StopAiming();
        inventory = next;
    }

    private void Update()
    {
        var mouse = Mouse.current;
        bool escape = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
        bool canAim = CanAim();
        if (escape || !canAim) shotCamera?.Stop();
        if (mouse == null || !mouse.rightButton.isPressed || !canAim || escape ||
            !TryGetSelectedRound(out var selected))
        {
            StopAiming();
            return;
        }

        if (aimedRound != null && (inventory.SelectedQuickSlot != aimSlot || selected.Item != aimedRound))
            StopAiming();
        if (aimedRound == null)
        {
            if (shotCamera.IsPlaying || !mouse.rightButton.wasPressedThisFrame) return;
            if (RaidUtilityItems.IsFirework(selected.Item))
            {
                if (!RaidUtilityItems.Current.PrepareFireworkAim((RaidUtilityItemData)selected.Item)) return;
            }
            else
            {
                scope ??= RaidAcornScope.Create(transform);
                if (cameraRig != null) cameraRig.SetAcornAim(true);
            }
            aimedRound = selected.Item;
            aimSlot = inventory.SelectedQuickSlot;
        }
        fireRequested = !shotCamera.IsPlaying && mouse.leftButton.wasPressedThisFrame;
    }

    private bool CanAim() =>
        inventory != null && player != null && player.isActiveAndEnabled && body.enabled &&
        view != null && view.isActiveAndEnabled && (cameraRig == null || cameraRig.isActiveAndEnabled) &&
        Time.timeScale > 0f &&
        (player.Machine?.Current is PlayerGroundedState or PlayerAirborneState) &&
        !SettingsController.IsOpen && !TitleMenu_TEMP.IsVisible && !TitleScreenFade.IsActive &&
        !RaidExtraction.ChoosingReturn && !TownInputLock.IsLocked && !DebugPanel_TEMP.BlocksEscape &&
        (inventoryToggle == null || !inventoryToggle.IsVisible) &&
        RaidUtilityItems.Current?.GetOccupiedBox(player) == null;

    private bool TryGetSelectedRound(out InventoryPlacement placement) =>
        inventory.TryGetQuickItem(out placement) &&
        (IsAcorn(placement.Item) && player.SupportsRaidLocomotion ||
         RaidUtilityItems.IsFirework(placement.Item) && RaidUtilityItems.Current != null);

    private void StopAiming()
    {
        if (aimedRound == null) return;
        if (RaidUtilityItems.IsFirework(aimedRound)) RaidUtilityItems.Current?.HideFireworkTrajectory();
        else if (cameraRig != null) cameraRig.SetAcornAim(false);
        aimedRound = null;
        fireRequested = false;
    }

    private void LateUpdate()
    {
        if (remainingFlight > 0f)
        {
            if (shotCamera.IsPlaying) Physics.SyncTransforms();
            AdvanceShot(Time.deltaTime);
        }
        if (aimedRound != null)
        {
            if (!CanAim() || !TryGetSelectedRound(out var selected) || selected.Item != aimedRound ||
                inventory.SelectedQuickSlot != aimSlot)
                StopAiming();
            else if (RaidUtilityItems.IsFirework(aimedRound))
            {
                if (RaidUtilityItems.Current.AimFirework(inventory, selected, fireRequested && Time.time >= nextShotAt))
                    nextShotAt = Time.time + FireInterval;
            }
            else if (fireRequested)
                FireAcorn(selected);
        }
        fireRequested = false;
        effects?.UpdateDizzyEffects(Time.deltaTime);
        shotCamera?.Draw(shotPosition);
        if (RaidUtilityItems.IsFirework(aimedRound)) scope?.Show(0f);
        else scope?.Show(cameraRig != null ? cameraRig.AcornAimBlend : (aimedRound != null ? 1f : 0f),
                shotCamera.IsPlaying);
    }

    private void FireAcorn(InventoryPlacement selected)
    {
        if (Time.time < nextShotAt || remainingFlight > 0f || shotCamera.IsPlaying) return;
        effects ??= new RaidAcornEffects(gameObject.scene, view);
        if (!(selected.Count == 1 ? inventory.TryDiscardPlacement(selected.Id, out _) : inventory.Remove(selected.Item)))
        {
            effects.PlayDry();
            nextShotAt = Time.time + 0.2f;
            return;
        }

        Physics.SyncTransforms();
        Ray reticle = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 aimPoint = TryFindHit(reticle.origin, reticle.direction, ShotRange + 1.5f, 0f, out var visible)
            ? visible.point : reticle.GetPoint(ShotRange + 1.5f);
        // The scope selects the point; the acorn still has to travel from the squirrel to get there.
        shotPosition = body.bounds.center + Vector3.up * Mathf.Min(0.07f, body.bounds.extents.y * 0.25f);
        Vector3 toAimPoint = aimPoint - shotPosition;
        shotDirection = toAimPoint.sqrMagnitude > 0.0025f && Vector3.Dot(toAimPoint, reticle.direction) > 0f
            ? toAimPoint.normalized : reticle.direction;
        remainingFlight = ShotRange;
        nextShotAt = Time.time + FireInterval;
        bool followShot = TryPredictTarget(out var expected, out var subject) &&
            shotCamera.Begin(shotDirection, expected.point, subject, expected.distance / ShotSpeed);
        effects.BeginShot(shotPosition, shotDirection, followShot);
        cameraRig.KickAcornShot();
        NoiseBus.Emit(shotPosition, 1.1f, 0.14f, gameObject, "AcornLaunch");
    }

    private void AdvanceShot(float deltaTime)
    {
        if (remainingFlight <= 0f || deltaTime <= 0f) return;
        float step = Mathf.Min(remainingFlight, ShotSpeed * deltaTime);
        if (TryFindHit(shotPosition, shotDirection, step, ShotRadius, out var hit))
        {
            remainingFlight = 0f;
            var resident = hit.collider.GetComponentInParent<NpcBrain>();
            var dog = hit.collider.GetComponentInParent<DogBrain>();
            bool stunned = (resident != null && resident.TryStunWithAcorn(StunSeconds)) ||
                (dog != null && dog.TryStunWithAcorn(StunSeconds));
            effects.Impact(hit.point, hit.normal, stunned, shotCamera.IsPlaying);
            if (stunned)
            {
                IThreatSource impactSubject = (IThreatSource)resident ?? dog;
                effects.ShowDizzy(impactSubject);
                scope.ConfirmHit();
                shotCamera.Impact(hit.point, impactSubject);
            }
            else shotCamera.Stop();
            NoiseBus.Emit(hit.point, 1.7f, 0.16f, gameObject, "AcornImpact");
            return;
        }

        remainingFlight -= step;
        shotPosition += shotDirection * step;
        effects.MoveShot(shotPosition, deltaTime);
        if (remainingFlight <= 0f) effects.EndShot();
        if (!shotCamera.IsPlaying) return;
        if (TryPredictTarget(out var expected, out var subject))
            shotCamera.TrackPrediction(expected.point, subject);
        else
            shotCamera.Stop();
    }

    private bool TryPredictTarget(out RaycastHit hit, out IThreatSource subject)
    {
        subject = null;
        if (remainingFlight <= 0f || !TryFindHit(shotPosition, shotDirection, remainingFlight, ShotRadius, out hit))
        {
            hit = default;
            return false;
        }

        var resident = hit.collider.GetComponentInParent<NpcBrain>();
        var dog = hit.collider.GetComponentInParent<DogBrain>();
        if (resident != null && resident.ThreatActive && !resident.IsHolding) subject = resident;
        else if (dog != null && dog.ThreatActive) subject = dog;
        return subject != null;
    }

    private bool TryFindHit(Vector3 origin, Vector3 direction, float length, float radius, out RaycastHit nearest)
    {
        int count = radius > 0f
            ? Physics.SphereCastNonAlloc(origin, radius, direction, hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
            : Physics.RaycastNonAlloc(origin, direction, hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        var candidates = hits;
        if (count == hits.Length)
        {
            candidates = radius > 0f
                ? Physics.SphereCastAll(origin, radius, direction, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                : Physics.RaycastAll(origin, direction, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            count = candidates.Length;
        }

        float distance = float.PositiveInfinity;
        nearest = default;
        for (int i = 0; i < count; i++)
        {
            var hit = candidates[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.distance >= distance)
                continue;
            if (hit.collider.isTrigger && (!hit.collider.TryGetComponent<DogBrain>(out var dog) || dog.AcornHitbox != hit.collider))
                continue;
            nearest = hit;
            distance = hit.distance;
        }
        return nearest.collider != null;
    }

    private void OnDisable()
    {
        if (interactor != null) interactor.OnPickedUp -= HandlePickedUp;
        InventoryProvider.OnCurrentChanged -= BindInventory;
        BindInventory(null);
        shotCamera?.Stop();
        StopAiming();
        remainingFlight = 0f;
        effects?.EndShot();
        if (scope != null) scope.Show(0f);
    }

    private void OnDestroy()
    {
        effects?.Dispose();
        if (scope != null) Destroy(scope.transform.parent.gameObject);
    }
}
