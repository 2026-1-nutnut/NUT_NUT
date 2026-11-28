using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public sealed class RaidUtilityItems : MonoBehaviour
{
    internal static RaidUtilityItems Current { get; private set; }
    private static bool firstScene;
    private readonly List<RaidUtilityHideBox> boxes = new();
    private readonly List<Transform> practiceBoxes = new(3);
    private bool practiceLayout;
    private PlayerController player;
    private CharacterController body;
    private PlayerInteractor interactor;
    private InventoryToggle inventoryToggle;
    private RaidExtraction extraction;
    private NpcBrain[] residents;
    private GUIStyle promptStyle;
    private GUIStyle practiceLabelStyle;
    private Font practiceLabelFont;
    private string message;
    private float showMessageUntil;
    private int useFrame = -1;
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        firstScene = true;
        SceneManager.sceneLoaded -= InitializeRaid;
        SceneManager.sceneLoaded += InitializeRaid;
    }

    private static void InitializeRaid(Scene scene, LoadSceneMode mode)
    {
        bool directPlay = firstScene;
        firstScene = false;
        if (scene.name != GameManager.DefaultRaidSceneName) return;
        var root = new GameObject("Raid Utilities");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<RaidUtilityItems>().practiceLayout = Application.isEditor && directPlay;
    }

    private void Awake() => Current = this;

    private void Start()
    {
        player = FindFirstObjectByType<PlayerController>();
        if (player == null || !player.TryGetComponent(out body)) return;
        interactor = player.GetComponent<PlayerInteractor>();
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
        extraction = FindFirstObjectByType<RaidExtraction>();
        residents = FindObjectsByType<NpcBrain>(FindObjectsSortMode.None);
        PlaceAvailableSupplies();
        if (practiceLayout && residents.Length > 0) StartCoroutine(PlacePracticeResident(residents[0]));
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    internal bool TryUse(PlayerInventory inventory, InventoryPlacement placement, RaidUtilityItemData item)
    {
        if (player == null || body == null || !player.isActiveAndEnabled || SettingsController.IsOpen ||
            player.Machine?.Current is PlayerCapturedState or PlayerDoorHangState ||
            !ReferenceEquals(inventory, InventoryProvider.Current) || placement.Count != 1)
            return Fail("지금은 아이템을 사용할 수 없어요.");
        if (item.model == null || !inventory.CanDiscardPlacement(placement.Id))
            return Fail("아이템을 사용할 수 없어요.");
        if (FindOccupiedBox() != null)
            return Fail("상자 밖에서 사용해 주세요.");

        Vector3 forward = GetDirection();
        Quaternion rotation = Quaternion.LookRotation(forward);
        Vector3 origin = new(player.transform.position.x, body.bounds.min.y, player.transform.position.z);
        Vector3 position;
        if (item.kind == RaidUtilityItemData.UtilityKind.Firework)
        {
            position = body.bounds.center + forward * (body.radius + .15f);
            if (BlockedBetween(body.bounds.center, position, player.transform))
                return Fail("발사 방향이 막혀 있어요.");
        }
        else if (!TryPlaceNear(origin, forward, rotation, item.placementHalfSize, out position))
        {
            return Fail("주변에 놓을 자리가 없어요.");
        }

        GameObject device = Instantiate(item.model, position, rotation, transform);
        device.name = item.displayName;
        if (!inventory.TryDiscardPlacement(placement.Id, out _))
        {
            Destroy(device);
            return Fail("아이템을 사용할 수 없어요.");
        }

        if (item.kind == RaidUtilityItemData.UtilityKind.HideBox) RegisterBox(device);
        else
        {
            device.AddComponent<RaidUtilityDecoy>().Initialize(item, forward, player.transform, residents);
        }

        useFrame = Time.frameCount;
        if (inventoryToggle != null) inventoryToggle.Close();
        message = null;
        return true;
    }

    private bool Fail(string text)
    {
        message = text;
        showMessageUntil = Time.unscaledTime + 2.5f;
        return false;
    }

    internal bool TryHandleWorldInteraction(PlayerInteractor requester, WorldItem target)
    {
        if (requester != interactor) return false;
        if (useFrame == Time.frameCount) return true;
        if (!CanInteract()) return false;
        var box = FindOccupiedBox() ?? FindNearbyBox(target);
        if (box == null) return target == null && extraction != null && extraction.TryExtract();
        box.TogglePlayer();
        return true;
    }

    internal bool HasOtherInteraction()
    {
        return CanInteract() && (FindOccupiedBox() != null || interactor?.Target != null || FindNearbyBox(null) != null);
    }

    private bool CanInteract() => player != null && body != null && !SettingsController.IsOpen &&
        !TitleScreenFade.IsActive && !DebugPanel_TEMP.BlocksEscape &&
        player.Machine?.Current is not (PlayerCapturedState or PlayerDoorHangState) &&
        (inventoryToggle == null || !inventoryToggle.IsVisible);

    private RaidUtilityHideBox FindOccupiedBox()
    {
        foreach (var box in boxes)
            if (box != null && box.ContainsPlayer) return box;
        return null;
    }

    internal RaidUtilityHideBox GetOccupiedBox(PlayerController occupant) =>
        occupant == player && player != null ? FindOccupiedBox() : null;

    private RaidUtilityHideBox FindNearbyBox(WorldItem target)
    {
        RaidUtilityHideBox nearest = null;
        float nearestSquared = 1.45f * 1.45f;
        foreach (var box in boxes)
        {
            if (box == null) continue;
            float distance = (box.transform.position - player.transform.position).sqrMagnitude;
            if (distance >= nearestSquared || !box.CanEnter) continue;
            nearestSquared = distance;
            nearest = box;
        }
        if (nearest != null && target != null &&
            (target.PickupPoint - body.bounds.center).sqrMagnitude <
            (nearest.InteractionPoint - body.bounds.center).sqrMagnitude)
            return null;
        return nearest;
    }

    private Vector3 GetDirection()
    {
        var camera = Camera.main;
        Vector3 forward = Vector3.ProjectOnPlane(camera != null ? camera.transform.forward : player.transform.forward, Vector3.up);
        return forward.sqrMagnitude > .001f ? forward.normalized : player.transform.forward;
    }

    private void PlaceAvailableSupplies()
    {
        var supplies = Resources.LoadAll<RaidUtilityItemData>("RaidUtilities");
        Array.Sort(supplies, (left, right) => left.kind.CompareTo(right.kind));
        Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Quaternion rotation = Quaternion.LookRotation(forward);
        Vector3 feet = new(player.transform.position.x, body.bounds.min.y, player.transform.position.z);
        for (int i = 0; i < supplies.Length; i++)
        {
            var item = supplies[i];
            if (practiceLayout && item.kind == RaidUtilityItemData.UtilityKind.HideBox && item.model != null)
            {
                PlacePracticeBoxes(item);
                continue;
            }
            if (item.pickup == null) continue;
            Vector3 offset = forward * (.85f + i * .31f) + right * ((i - 1) * .55f);
            Vector3 half = item.placementHalfSize * (item.kind == RaidUtilityItemData.UtilityKind.HideBox ? .56f : 1f);
            if (TryGround(feet + offset, feet.y, rotation, half, out var point) ||
                TryPlaceNear(feet + right * (i - 1) * .45f, forward, rotation, half, out point))
                Instantiate(item.pickup, point, rotation, transform).name = item.displayName + " · 획득";
        }
    }

    private void PlacePracticeBoxes(RaidUtilityItemData item)
    {
        practiceLabelFont = item.worldLabelFont;
        foreach (var anchor in PracticeBoxPositions)
        {
            if (!TryGround(anchor, anchor.y, Quaternion.identity, item.placementHalfSize, out var position)) continue;
            var device = Instantiate(item.model, position, Quaternion.identity, transform);
            device.name = item.displayName;
            RegisterBox(device);
            practiceBoxes.Add(device.transform);
        }
    }

    private void RegisterBox(GameObject device)
    {
        var box = device.AddComponent<RaidUtilityHideBox>();
        box.Initialize(player, body, residents);
        boxes.Add(box);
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

    private bool TryPlaceNear(Vector3 feet, Vector3 forward, Quaternion rotation, Vector3 half, out Vector3 position)
    {
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        foreach (var offset in GroundOffsets)
        {
            Vector3 candidate = feet + right * offset.x + forward * offset.y;
            if (TryGround(candidate, feet.y, rotation, half, out position) &&
                !BlockedBetween(body.bounds.center, position + Vector3.up * half.y, player.transform))
                return true;
        }
        position = default;
        return false;
    }

    private bool TryGround(Vector3 point, float feetY, Quaternion rotation, Vector3 half, out Vector3 position)
    {
        position = default;
        if (!Physics.Raycast(point + Vector3.up * .5f, Vector3.down, out var ground, 1.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            ground.collider.transform.IsChildOf(player.transform) || ground.normal.y < .7f ||
            Mathf.Abs(ground.point.y - feetY) > .48f)
            return false;
        position = ground.point + Vector3.up * .035f;
        foreach (var box in boxes)
            if (box != null && (box.transform.position - position).sqrMagnitude < 1.1f * 1.1f) return false;
        foreach (var overlap in Physics.OverlapBox(position + Vector3.up * (half.y + .022f), half,
                     rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            if (!overlap.isTrigger || overlap.GetComponentInParent<WorldItem>() != null) return false;
        return true;
    }

    internal static bool BlockedBetween(Vector3 from, Vector3 to, Transform ignore, Transform alsoIgnore = null)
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
            return true;
        }
        return false;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (practiceBoxes.Count > 0 && !TitleMenu_TEMP.IsVisible && !SettingsController.IsOpen &&
            (inventoryToggle == null || !inventoryToggle.IsVisible))
        {
            var camera = Camera.main;
            if (camera != null)
                foreach (var box in practiceBoxes)
                    if (box != null)
                        ItemWorldLabel_TEMP.Draw(camera, box.TransformPoint(Vector3.up * 1.65f),
                            box.name, practiceLabelFont, ref practiceLabelStyle);
        }
        string text = Time.unscaledTime < showMessageUntil ? message : null;
        if (string.IsNullOrEmpty(text) && CanInteract())
        {
            var occupied = FindOccupiedBox();
            if (occupied != null) text = occupied.OpenedByResident ? "들켰어요 · [E] 상자에서 나오기" : "[E] 상자에서 나오기";
            else if (FindNearbyBox(interactor != null ? interactor.Target : null) != null) text = "[E] 상자에 숨기";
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
