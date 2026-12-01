using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class RaidUtilityItems : MonoBehaviour
{
    internal static RaidUtilityItems Current { get; private set; }
    internal string LastUseFailure => message;
    internal const string PracticeScenePath = "Assets/_Project/Scenes/Sandbox/Sandbox_HouseRaid_Backup.unity";
    private RaidUtilityHideBox activeBox;
    private bool practiceLayout;
    private PlayerController player;
    private CharacterController body;
    private PlayerInteractor interactor;
    private InventoryToggle inventoryToggle;
    private NpcBrain[] residents;
    private GUIStyle promptStyle;
    private ThirdPersonCamera raidCamera;
    private string message;
    private float showMessageUntil;
    private int useFrame = -1;
    private PlayerInventory fireworkInventory;
    private InventoryPlacement fireworkPlacement;
    private int fireworkAimFrame;
    private int fireworkAimSlot;
    private Material trajectoryMaterial;
    private LineRenderer trajectory;
    private LineRenderer landingRing;
    private readonly Collider[] trajectoryOverlaps = new Collider[8];
    private readonly RaycastHit[] trajectoryHits = new RaycastHit[16];
    private static readonly RaycastHit[] lineHits = new RaycastHit[16];
    private static readonly Vector2[] GroundOffsets =
    {
        new(0f, 1.35f), new(.95f, 1.05f), new(-.95f, 1.05f),
        new(1.25f, .25f), new(-1.25f, .25f), new(.9f, -1.1f), new(-.9f, -1.1f)
    };
    private static readonly Vector3[] PracticeBoxPositions =
    {
        new(-.7f, 0f, 1.2f), new(-4.7f, 0f, -.95f), new(5f, 0f, -1f)
    };
    private static readonly Vector3 PracticeSupplyOrigin = new(2.6f, 0f, 0f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= InitializeRaid;
        SceneManager.sceneLoaded += InitializeRaid;
    }

    private static void InitializeRaid(Scene scene, LoadSceneMode mode)
    {
        bool isPractice = Application.isEditor && scene.path == PracticeScenePath;
        bool isItemRoom = false;
#if UNITY_EDITOR
        isItemRoom = scene.path == GameManager.DebugItemRoomScenePath;
#endif
        if (scene.name != GameManager.DefaultRaidSceneName && !isPractice && !isItemRoom) return;
        var root = new GameObject("Raid Utilities");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<RaidUtilityItems>().practiceLayout = isPractice;
    }

    private void OnEnable() => Current = this;

    private void Start()
    {
        player = FindFirstObjectByType<PlayerController>();
        if (player == null || !player.TryGetComponent(out body)) return;
        interactor = player.GetComponent<PlayerInteractor>();
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
        raidCamera = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        residents = FindObjectsByType<NpcBrain>(FindObjectsSortMode.None);
        if (practiceLayout)
        {
            PlaceAvailableSupplies();
            if (residents.Length > 0) StartCoroutine(PlacePracticeResident(residents[0]));
        }
    }

    private void OnDisable()
    {
        if (Current == this) Current = null;
        StopFireworkAim();
    }

    private void OnDestroy()
    {
        if (trajectoryMaterial != null) Destroy(trajectoryMaterial);
    }

    internal bool TryUse(PlayerInventory inventory, InventoryPlacement placement, RaidUtilityItemData item)
    {
        if (player == null || body == null || !player.isActiveAndEnabled || SettingsController.IsOpen ||
            player.Machine?.Current is PlayerCapturedState or PlayerDoorHangState ||
            !ReferenceEquals(inventory, InventoryProvider.Current) || placement.Count != 1)
            return Fail("지금은 아이템을 사용할 수 없어요.");
        if (!inventory.TryGetPlacement(placement.Id, out var current) || !current.Equals(placement) || current.Item != item)
            return Fail("아이템 상태가 바뀌었어요.");
        if (GetOccupiedBox(player) != null)
            return Fail("상자 밖에서 사용해 주세요.");
        if (item.kind == RaidUtilityItemData.UtilityKind.HideBox)
        {
            string failure = NestInteriorPlacement.StartPlacement(inventory, current, item.pickup);
            if (failure != null) return Fail(failure);
            message = null;
            return true;
        }
        if (item.model == null || !inventory.CanDiscardPlacement(placement.Id))
            return Fail("아이템을 사용할 수 없어요.");
        if (item.kind == RaidUtilityItemData.UtilityKind.Firework)
            return BeginFireworkAim(inventory, current);

        Vector3 forward = GetDirection();
        Quaternion rotation = Quaternion.LookRotation(forward);
        Vector3 origin = new(player.transform.position.x, body.bounds.min.y, player.transform.position.z);
        if (!TryPlaceNear(origin, forward, rotation, item.placementHalfSize, out var position))
            return Fail("주변에 놓을 자리가 없어요.");

        if (!DeployDecoy(inventory, current, item, position, rotation, Vector3.zero)) return false;
        if (inventoryToggle != null) inventoryToggle.Close();
        return true;
    }

    private bool DeployDecoy(PlayerInventory inventory, InventoryPlacement placement, RaidUtilityItemData item,
        Vector3 position, Quaternion rotation, Vector3 velocity)
    {
        if (!inventory.TryDiscardPlacement(placement.Id, out _))
            return Fail("아이템을 사용할 수 없어요.");

        GameObject device = Instantiate(item.model, position, rotation, transform);
        device.name = item.displayName;
        device.AddComponent<RaidUtilityDecoy>().Initialize(item, velocity, player.transform, residents);
        useFrame = Time.frameCount;
        message = null;
        return true;
    }

    private bool BeginFireworkAim(PlayerInventory inventory, InventoryPlacement placement)
    {
        if (fireworkInventory != null) return true;
        if (!CanAimFirework()) return Fail("지금은 폭죽을 던질 수 없어요.");
        if (trajectory == null)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return Fail("폭죽 궤적을 표시할 수 없어요.");
            trajectoryMaterial = new Material(shader);
            trajectory = CreateAimLine("Firework Trajectory", .024f);
            landingRing = CreateAimLine("Firework Landing", .022f);
            landingRing.loop = true;
            landingRing.positionCount = 24;
        }

        fireworkInventory = inventory;
        fireworkPlacement = placement;
        fireworkAimSlot = inventory.SelectedQuickSlot;
        fireworkAimFrame = useFrame = Time.frameCount;
        message = null;
        if (inventoryToggle != null) inventoryToggle.Close();
        return true;
    }

    private LineRenderer CreateAimLine(string label, float width)
    {
        var line = new GameObject(label).AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.sharedMaterial = trajectoryMaterial;
        line.useWorldSpace = true;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.startColor = line.endColor = new Color(1f, .83f, .48f, .95f);
        line.widthMultiplier = width;
        line.enabled = false;
        return line;
    }

    private bool CanAimFirework() => CanInteractWithPlayer() && body.enabled && Time.timeScale > 0f &&
        !TitleMenu_TEMP.IsVisible && !TownInputLock.IsLocked && !RaidAcornShotCamera.IsActive &&
        GetOccupiedBox(player) == null;

    private void StopFireworkAim()
    {
        fireworkInventory = null;
        fireworkPlacement = default;
        if (trajectory != null) trajectory.enabled = false;
        if (landingRing != null) landingRing.enabled = false;
    }

    private void LateUpdate()
    {
        if (fireworkInventory == null) return;
        var mouse = Mouse.current;
        bool acceptInput = Time.frameCount != fireworkAimFrame;
        if (!CanAimFirework() || mouse == null || (inventoryToggle != null && inventoryToggle.IsVisible) ||
            Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
            (acceptInput && mouse.rightButton.wasPressedThisFrame) ||
            !ReferenceEquals(fireworkInventory, InventoryProvider.Current) ||
            fireworkInventory.SelectedQuickSlot != fireworkAimSlot ||
            !fireworkInventory.TryGetPlacement(fireworkPlacement.Id, out var current) ||
            !current.Equals(fireworkPlacement) || !fireworkInventory.CanDiscardPlacement(current.Id))
        {
            StopFireworkAim();
            return;
        }

        Vector3 forward = GetDirection();
        Camera view = Camera.main;
        float pitch = view != null ? view.transform.forward.y : 0f;
        Vector3 origin = body.bounds.center;
        Vector3 velocity = forward * 5.5f + Vector3.up * Mathf.Clamp(3.1f + pitch * 4f, 1f, 5f);
        var flight = new RaidUtilityDecoy.FireworkFlight(origin, velocity, player.transform, null, trajectoryOverlaps);
        trajectory.positionCount = RaidUtilityDecoy.FireworkFlight.MaxSteps + 1;
        trajectory.SetPosition(0, origin);
        int step = 0;
        while (!flight.IsFinished)
        {
            flight.Advance(RaidUtilityDecoy.FireworkFlight.StepTime, player.transform, null, trajectoryHits);
            trajectory.SetPosition(++step, flight.Position);
        }
        trajectory.positionCount = step + 1;
        trajectory.enabled = step > 0;
        landingRing.enabled = flight.HasLanded;
        if (flight.HasLanded)
        {
            Vector3 center = flight.BasePosition + Vector3.up * .018f;
            for (int i = 0; i < landingRing.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / landingRing.positionCount;
                landingRing.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * .16f);
            }
        }

        if (!acceptInput || !mouse.leftButton.wasPressedThisFrame) return;
        if (!flight.HasLanded)
        {
            Fail("폭죽을 던질 바닥이 없어요.");
            return;
        }
        var inventory = fireworkInventory;
        StopFireworkAim();
        DeployDecoy(inventory, current, (RaidUtilityItemData)current.Item, origin, Quaternion.LookRotation(forward), velocity);
    }

    private bool Fail(string text)
    {
        message = text;
        showMessageUntil = Time.unscaledTime + 2.5f;
        return false;
    }

    internal bool TryHandleWorldInteraction(PlayerInteractor requester)
    {
        if (requester != interactor) return false;
        if (useFrame == Time.frameCount) return true;
        if (!CanInteract()) return false;
        var box = GetOccupiedBox(player);
        if (box == null) return false;
        box.TryExit();
        return true;
    }

    internal static bool IsWorldHideBox(WorldItem target) =>
        target != null && target.IsPlacedHideBox;

    internal bool TryEnterWorldBox(PlayerInteractor requester, WorldItem target)
    {
        if (requester != interactor || !CanInteract() || !IsWorldHideBox(target) || !target.isActiveAndEnabled ||
            target.gameObject.scene != gameObject.scene || GetOccupiedBox(player) != null)
            return false;

        var item = (RaidUtilityItemData)target.Item;
        float remaining = (float)(target.ReadyAt - Time.timeAsDouble);
        if (remaining > 0f)
            return Fail($"상자는 {Mathf.CeilToInt(remaining)}초 뒤에 사용할 수 있어요.");
        if (target.RemainingUses == 0) return Fail("사용할 수 있는 상자가 없어요.");

        var model = target.transform.Find("Model_TEMP");
        if (model == null) return Fail("상자에 들어갈 수 없어요.");
        if (!model.TryGetComponent(out RaidUtilityHideBox box))
        {
            box = model.gameObject.AddComponent<RaidUtilityHideBox>();
            box.Initialize(player, body, raidCamera, residents, target);
        }

        if (!box.TryEnter()) return Fail("상자에 들어갈 수 없어요.");
        if (practiceLayout && target.RemainingUses < 0) target.RemainingUses = RaidUtilityItemData.HideBoxUses;
        if (target.RemainingUses > 0) target.RemainingUses--;
        activeBox = box;
        target.ReadyAt = Time.timeAsDouble + item.reuseCooldown;
        useFrame = Time.frameCount;
        message = null;
        return true;
    }

    internal bool HasOtherInteraction()
    {
        return CanInteract() && (GetOccupiedBox(player) != null || interactor?.Target != null);
    }

    private bool CanInteractWithPlayer() => player != null && player.isActiveAndEnabled && body != null && !SettingsController.IsOpen &&
        !TitleScreenFade.IsActive && !DebugPanel_TEMP.BlocksEscape &&
        player.Machine?.Current is not (PlayerCapturedState or PlayerDoorHangState);

    private bool CanInteract() => CanInteractWithPlayer() &&
        (inventoryToggle == null || !inventoryToggle.IsVisible);

    internal RaidUtilityHideBox GetOccupiedBox(PlayerController occupant) =>
        occupant != null && occupant == player && activeBox != null && activeBox.ContainsPlayer ? activeBox : null;

    private Vector3 GetDirection()
    {
        var camera = Camera.main;
        Vector3 forward = Vector3.ProjectOnPlane(camera != null ? camera.transform.forward : player.transform.forward, Vector3.up);
        return forward.sqrMagnitude > .001f ? forward.normalized : player.transform.forward;
    }

    private void PlaceAvailableSupplies()
    {
        var supplies = Resources.LoadAll<RaidUtilityItemData>("RaidUtilities");
        var rooms = FindObjectsByType<RoomZone>(FindObjectsSortMode.None);
        Array.Sort(supplies, (left, right) => left.kind.CompareTo(right.kind));
        Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Quaternion rotation = Quaternion.LookRotation(forward);
        Vector3 feet = PracticeSupplyOrigin;
        for (int i = 0; i < supplies.Length; i++)
        {
            var item = supplies[i];
            if (item.pickup == null) continue;
            bool hideBox = item.kind == RaidUtilityItemData.UtilityKind.HideBox;
            Vector3 half = item.placementHalfSize * (hideBox ? .56f : 1f);
            if (hideBox)
            {
                int placed = 0;
                foreach (var anchor in PracticeBoxPositions)
                {
                    if (!TryGround(anchor, anchor.y, Quaternion.identity, half, out var position, rooms)) continue;
                    var box = Instantiate(item.pickup, position, Quaternion.identity, transform);
                    box.name = item.displayName;
                    box.IsPlacedHideBox = true;
                    placed++;
                }
                if (placed > 0) continue;
            }
            Vector3 offset = forward * (.85f + i * .31f) + right * ((i - 1) * .55f);
            if (TryGround(feet + offset, feet.y, rotation, half, out var point, rooms) ||
                TryPlaceNear(feet + right * (i - 1) * .45f, forward, rotation, half, out point, rooms))
                Instantiate(item.pickup, point, rotation, transform).name = item.displayName + " · 획득";
        }
    }

    private static IEnumerator PlacePracticeResident(NpcBrain resident)
    {
        // Let the resident finish Start() and get out of bed through the normal AI state transition.
        yield return null;
        if (resident == null || !resident.isActiveAndEnabled || HouseNavigation.Current?.IsBuilt != true) yield break;
        if (resident.IsSleeping) resident.SetAlertLevel(NpcAlertLevel.Awake);
        while (resident != null && resident.isActiveAndEnabled && resident.IsSleeping) yield return null;
        if (resident == null || !resident.isActiveAndEnabled) yield break;
        if (NavMesh.SamplePosition(new Vector3(-1.6f, 0f, -1.35f), out var floor, .4f, NavMesh.AllAreas))
            resident.transform.SetPositionAndRotation(floor.position, Quaternion.LookRotation(Vector3.left));
    }

    private bool TryPlaceNear(Vector3 feet, Vector3 forward, Quaternion rotation, Vector3 half, out Vector3 position,
        RoomZone[] indoorRooms = null)
    {
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        foreach (var offset in GroundOffsets)
        {
            Vector3 candidate = feet + right * offset.x + forward * offset.y;
            if (TryGround(candidate, feet.y, rotation, half, out position, indoorRooms) &&
                (indoorRooms != null || !BlockedBetween(body.bounds.center, position + Vector3.up * half.y, player.transform)))
                return true;
        }
        position = default;
        return false;
    }

    private bool TryGround(Vector3 point, float feetY, Quaternion rotation, Vector3 half, out Vector3 position,
        RoomZone[] indoorRooms = null)
    {
        position = default;
        if (!Physics.Raycast(point + Vector3.up * .5f, Vector3.down, out var ground, 1.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            ground.collider.transform.IsChildOf(player.transform) || ground.normal.y < .7f ||
            Mathf.Abs(ground.point.y - feetY) > .48f)
            return false;
        position = ground.point + Vector3.up * .035f;
        if (indoorRooms != null && !IsInsideHouse(position, rotation, half, indoorRooms)) return false;
        foreach (var overlap in Physics.OverlapBox(position + Vector3.up * (half.y + .022f), half,
                     rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            if (!overlap.isTrigger || overlap.GetComponentInParent<WorldItem>() != null) return false;
        return true;
    }

    private bool IsInsideHouse(Vector3 position, Quaternion rotation, Vector3 half, RoomZone[] rooms)
    {
        Vector3 side = rotation * (Vector3.right * half.x);
        Vector3 depth = rotation * (Vector3.forward * half.z);
        foreach (var room in rooms)
            if (room.gameObject.scene == gameObject.scene && room.Contains(position + side + depth) &&
                room.Contains(position + side - depth) && room.Contains(position - side + depth) &&
                room.Contains(position - side - depth)) return true;
        return false;
    }

    internal static bool BlockedBetween(Vector3 from, Vector3 to, Transform ignore, Transform alsoIgnore = null,
        Transform ignoreBox = null)
    {
        Vector3 difference = to - from;
        float length = difference.magnitude;
        if (length <= .01f) return false;
        int count = Physics.RaycastNonAlloc(from, difference / length, lineHits, length,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == lineHits.Length) return true;
        for (int i = 0; i < count; i++)
        {
            var hitTransform = lineHits[i].collider.transform;
            if (ignore != null && hitTransform.IsChildOf(ignore)) continue;
            if (alsoIgnore != null && hitTransform.IsChildOf(alsoIgnore)) continue;
            if (ignoreBox != null && hitTransform.IsChildOf(ignoreBox)) continue;
            return true;
        }
        return false;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        string text = Time.unscaledTime < showMessageUntil ? message : null;
        if (string.IsNullOrEmpty(text) && fireworkInventory != null)
            text = "[좌클릭] 던지기  ·  [우클릭] 취소";
        if (string.IsNullOrEmpty(text) && CanInteract())
        {
            var occupied = GetOccupiedBox(player);
            if (occupied != null)
            {
                string exit = $"[{KeyboardBindings.Current.Label(KeyboardAction.Interact)}] 상자에서 나오기";
                text = occupied.OpenedByResident ? $"들켰어요 · {exit}" : exit;
            }
        }
        if (string.IsNullOrEmpty(text)) return;
        if (promptStyle == null)
        {
            var font = Resources.Load<Font>("Fonts/Jua-Regular");
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo" }, 17);
            promptStyle = new GUIStyle(GUI.skin.box) { font = font, alignment = TextAnchor.MiddleCenter, fontSize = 17 };
        }
        GUI.Box(new Rect((Screen.width - 290f) * .5f, Screen.height - 160f, 290f, 34f), text, promptStyle);
    }
}
