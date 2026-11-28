using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class NestInteriorPlacement : MonoBehaviour
{
    private const float GridStep = .5f;
    private const float FloorClearance = .02f;
    private const string CannotPlace = "여기에는 놓을 수 없어요.";
    private static readonly List<Decoration> SessionDecorations = new();
    private static NestInteriorPlacement current;
    internal static bool CanStartHere => current != null && current.room != null && current.room.IsInsideNest;
    private readonly Dictionary<Decoration, WorldItem> placedItems = new();
    private readonly Collider[] overlaps = new Collider[48];

    private sealed class Decoration
    {
        public WorldItem Prefab;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation;
        public Bounds Bounds;
    }

    private NestRoomController room;
    private PlayerInteractor interactor;
    private InventoryToggle inventoryToggle;
    private Transform nest;
    private Collider floor;
    private Camera viewCamera;
    private PlayerInventory inventory;
    private InventoryPlacement source;
    private WorldItem prefab;
    private Bounds modelBounds;
    private Transform ghost;
    private BoxCollider clearanceProbe;
    private LineRenderer footprint;
    private Renderer[] ghostRenderers;
    private Material allowedMaterial;
    private Material blockedMaterial;
    private GUIStyle instructions;
    private GUIStyle caption;
    private bool ownsInputLock;
    private bool canPlace;
    private int beginFrame;
    private int quarterTurns;
    private string failure;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        SessionDecorations.Clear();
        current = null;
        SceneManager.sceneLoaded -= CreateForTown;
        SceneManager.sceneLoaded += CreateForTown;
    }

    private static void CreateForTown(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != GameManager.DefaultSettlementSceneName) return;
        var root = new GameObject("Nest Interior Placement");
        SceneManager.MoveGameObjectToScene(root, scene);
        current = root.AddComponent<NestInteriorPlacement>();
    }

    private void Start()
    {
        room = FindFirstObjectByType<NestRoomController>();
        var townPlayer = FindFirstObjectByType<TownPlayerTemp>();
        interactor = townPlayer != null ? townPlayer.GetComponent<PlayerInteractor>() : null;
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
        viewCamera = Camera.main;
        nest = GameObject.Find("NestInterior_TEMP")?.transform;
        if (nest == null) return;

        foreach (var candidate in nest.GetComponentsInChildren<Collider>(true))
            if (candidate.name is "Visual_Floor_TEMP" or "LivingRoom")
            {
                floor = candidate;
                break;
            }

        foreach (var decoration in SessionDecorations)
            placedItems.Add(decoration, Spawn(decoration, true));

        if (interactor != null) interactor.OnPickedUp += HandleDecorationPickup;
    }

    internal static string StartPlacement(PlayerInventory inventory, InventoryPlacement placement, WorldItem prefab)
    {
        if (!CanStartHere)
            return "둥지 안에서 인테리어를 배치할 수 있어요.";
        return current.Begin(inventory, placement, prefab);
    }

    private string Begin(PlayerInventory bag, InventoryPlacement placement, WorldItem itemPrefab)
    {
        if (ghost != null || TownInputLock.IsLocked || SettingsController.IsOpen)
            return "다른 상호작용을 끝낸 뒤 다시 시도해 주세요.";
        if (floor == null || viewCamera == null || inventoryToggle == null || itemPrefab == null ||
            itemPrefab.Item != placement.Item || placement.Count != 1 || bag == null ||
            !ReferenceEquals(InventoryProvider.Current, bag) || !bag.CanDiscardPlacement(placement.Id))
            return "지금은 배치할 수 없어요.";
        var visual = itemPrefab.transform.Find("Model_TEMP");
        if (visual == null || !WorldItem.TryGetModelBounds(itemPrefab.gameObject, itemPrefab.transform.localScale, out modelBounds) ||
            !PrepareMaterials())
            return "배치 모델을 불러올 수 없어요.";

        inventory = bag;
        source = placement;
        prefab = itemPrefab;
        beginFrame = Time.frameCount;
        quarterTurns = 0;
        failure = null;
        CreatePreview(visual, itemPrefab.transform.localScale);
        ownsInputLock = true;
        TownInputLock.Lock();
        inventoryToggle.Close();
        return null;
    }

    private bool PrepareMaterials()
    {
        if (allowedMaterial != null && blockedMaterial != null) return true;
        var shader = Resources.Load<Shader>("NutNutInteriorPreview");
        if (shader == null || !shader.isSupported) return false;
        allowedMaterial = new Material(shader) { color = new Color(.27f, .93f, .57f, .62f) };
        blockedMaterial = new Material(shader) { color = new Color(1f, .28f, .21f, .63f) };
        return true;
    }

    private void CreatePreview(Transform model, Vector3 scale)
    {
        ghost = new GameObject("Interior Preview").transform;
        ghost.SetParent(transform, false);
        ghost.gameObject.SetActive(false);
        clearanceProbe = ghost.gameObject.AddComponent<BoxCollider>();
        clearanceProbe.enabled = false;
        clearanceProbe.center = modelBounds.center;
        clearanceProbe.size = modelBounds.size + Vector3.one * .02f;
        var visual = Instantiate(model, ghost, false);
        visual.localScale = Vector3.Scale(visual.localScale, scale);
        ghostRenderers = visual.GetComponentsInChildren<Renderer>(true);
        foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var renderer in ghostRenderers)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        var outline = new GameObject("Interior Footprint");
        outline.transform.SetParent(ghost, false);
        footprint = outline.AddComponent<LineRenderer>();
        footprint.useWorldSpace = false;
        footprint.loop = true;
        footprint.widthMultiplier = .035f;
        footprint.positionCount = 4;
        footprint.shadowCastingMode = ShadowCastingMode.Off;
        footprint.receiveShadows = false;
    }

    private void Update()
    {
        if (ghost == null || Time.frameCount == beginFrame) return;
        var keyboard = Keyboard.current;
        if (keyboard?.escapeKey.wasPressedThisFrame == true || keyboard?.iKey.wasPressedThisFrame == true ||
            SettingsController.IsOpen || DebugPanel_TEMP.BlocksEscape || !room.IsInsideNest || inventoryToggle.IsVisible)
        {
            Cancel();
            return;
        }

        var mouse = Mouse.current;
        if (mouse == null) return;
        if (keyboard?.rKey.wasPressedThisFrame == true)
        {
            quarterTurns = (quarterTurns + 1) % 4;
            failure = null;
        }

        UpdatePreview(viewCamera.ScreenPointToRay(mouse.position.ReadValue()));
        if (canPlace && (mouse.leftButton.wasPressedThisFrame || keyboard?.eKey.wasPressedThisFrame == true))
            Confirm();
    }

    private void UpdatePreview(Ray ray)
    {
        canPlace = false;
        if (!floor.Raycast(ray, out var hit, 80f) || hit.normal.y < .75f)
        {
            ghost.gameObject.SetActive(false);
            return;
        }

        var local = nest.InverseTransformPoint(hit.point);
        local.x = Mathf.Round(local.x / GridStep) * GridStep;
        local.z = Mathf.Round(local.z / GridStep) * GridStep;
        var snapped = nest.TransformPoint(local);
        var rotation = nest.rotation * Quaternion.Euler(0f, quarterTurns * 90f, 0f);
        if (TryGetFloor(snapped, out var ground))
        {
            snapped.y = ground.point.y;
            var pose = snapped + Vector3.up * (FloorClearance - modelBounds.min.y);
            canPlace = HasClearSpace(pose, rotation);
        }

        ghost.SetPositionAndRotation(snapped + Vector3.up * (FloorClearance - modelBounds.min.y), rotation);
        ghost.gameObject.SetActive(true);
        ApplyPreviewAppearance(canPlace ? allowedMaterial : blockedMaterial);
    }

    private bool TryGetFloor(Vector3 point, out RaycastHit hit)
    {
        var ray = new Ray(point + Vector3.up * .45f, Vector3.down);
        return floor.Raycast(ray, out hit, .9f) && hit.normal.y >= .75f;
    }

    private bool HasClearSpace(Vector3 position, Quaternion rotation)
    {
        for (int i = 0; i < 4; i++)
        {
            var corner = position + rotation * FloorCorner(i);
            if (!TryGetFloor(corner, out _)) return false;
        }

        var center = position + rotation * modelBounds.center;
        int count = Physics.OverlapBoxNonAlloc(center, modelBounds.extents + Vector3.one * .01f,
            overlaps, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        if (count == overlaps.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var hit = overlaps[i];
            if (hit == floor && !Physics.ComputePenetration(clearanceProbe, position, rotation,
                    hit, hit.transform.position, hit.transform.rotation, out _, out _)) continue;
            if (!hit.isTrigger || hit.GetComponentInParent<WorldItem>() != null) return false;
            var station = hit.GetComponentInParent<TownInteractable>();
            if (station != null && BlocksAccess(position, rotation, station.transform.position)) return false;
        }
        return true;
    }

    private bool BlocksAccess(Vector3 position, Quaternion rotation, Vector3 interactionPoint)
    {
        Vector3 local = Quaternion.Inverse(rotation) * (interactionPoint - position);
        Vector3 offset = local - modelBounds.center;
        float x = Mathf.Max(0f, Mathf.Abs(offset.x) - modelBounds.extents.x);
        float z = Mathf.Max(0f, Mathf.Abs(offset.z) - modelBounds.extents.z);
        return x * x + z * z < .25f;
    }

    private Vector3 FloorCorner(int corner) => new(
        corner is 0 or 3 ? modelBounds.min.x : modelBounds.max.x,
        modelBounds.min.y,
        corner < 2 ? modelBounds.min.z : modelBounds.max.z);

    private void ApplyPreviewAppearance(Material material)
    {
        if (footprint.sharedMaterial == material) return;
        foreach (var renderer in ghostRenderers)
        {
            var slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; i++) slots[i] = material;
            renderer.sharedMaterials = slots;
        }
        footprint.sharedMaterial = material;
        for (int i = 0; i < 4; i++) footprint.SetPosition(i, FloorCorner(i) + Vector3.up * .007f);
    }

    private void Confirm()
    {
        if (!ReferenceEquals(InventoryProvider.Current, inventory) ||
            !inventory.TryGetPlacement(source.Id, out var existing) || !existing.Equals(source) ||
            !inventory.CanDiscardPlacement(source.Id))
        {
            failure = "아이템 상태가 바뀌었어요. 배치를 다시 시작해 주세요.";
            return;
        }

        var decoration = new Decoration
        {
            Prefab = prefab,
            LocalPosition = nest.InverseTransformPoint(ghost.position),
            LocalRotation = Quaternion.Inverse(nest.rotation) * ghost.rotation,
            Bounds = modelBounds
        };
        var result = Spawn(decoration, false);
        try
        {
            if (!inventory.TryDiscardPlacement(source.Id, out _))
            {
                Destroy(result.gameObject);
                failure = "지금은 아이템을 꺼낼 수 없어요.";
                return;
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
            // An inventory listener can fail after removal has already committed.
            if (inventory.TryGetPlacement(source.Id, out _))
            {
                Destroy(result.gameObject);
                failure = "배치하지 못했어요. 다시 시도해 주세요.";
                return;
            }
        }

        SessionDecorations.Add(decoration);
        placedItems.Add(decoration, result);
        result.gameObject.SetActive(true);
        Physics.SyncTransforms();
        Cancel();
    }

    private WorldItem Spawn(Decoration decoration, bool visible)
    {
        var instance = Instantiate(decoration.Prefab, nest, false);
        instance.gameObject.SetActive(false);
        instance.name = decoration.Prefab.Item.displayName;
        instance.transform.SetLocalPositionAndRotation(decoration.LocalPosition, decoration.LocalRotation);
        var volume = instance.gameObject.AddComponent<BoxCollider>();
        var scale = instance.transform.localScale;
        var inverseScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        volume.center = Vector3.Scale(decoration.Bounds.center, inverseScale);
        volume.size = Vector3.Scale(decoration.Bounds.size, inverseScale);
        instance.gameObject.SetActive(visible);
        return instance;
    }

    private void HandleDecorationPickup(ItemData item)
    {
        Decoration recovered = null;
        foreach (var placed in placedItems)
            if (placed.Key.Prefab.Item == item && placed.Value != null && !placed.Value.gameObject.activeSelf)
            {
                recovered = placed.Key;
                break;
            }
        if (recovered == null) return;
        placedItems.Remove(recovered);
        SessionDecorations.Remove(recovered);
    }

    private void Cancel()
    {
        if (ghost != null)
        {
            ghost.gameObject.SetActive(false);
            Destroy(ghost.gameObject);
        }
        ghost = null;
        canPlace = false;
        inventory = null;
        if (!ownsInputLock) return;
        ownsInputLock = false;
        TownInputLock.Unlock();
    }

    private void OnDisable() => Cancel();

    private void OnDestroy()
    {
        if (current == this) current = null;
        if (interactor != null) interactor.OnPickedUp -= HandleDecorationPickup;
        if (allowedMaterial != null) Destroy(allowedMaterial);
        if (blockedMaterial != null) Destroy(blockedMaterial);
    }

    private void OnGUI()
    {
        if (ghost == null || Event.current.type != EventType.Repaint) return;
        if (instructions == null)
        {
            var font = Resources.Load<PickupFeedbackStyle>("NutNutPickupFeedbackStyle")?.Font;
            instructions = new GUIStyle(GUI.skin.label)
            {
                font = font,
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16,
                normal = { textColor = Color.white }
            };
            caption = new GUIStyle(instructions) { fontSize = 14 };
        }

        float width = Mathf.Min(510f, Screen.width - 24f);
        float left = (Screen.width - width) * .5f;
        var panel = new Rect(left, Screen.height - 102f, width, 78f);
        var old = GUI.color;
        GUI.color = new Color(.15f, .21f, .16f, .97f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(left, panel.y + 6f, width, 24f), source.Item.displayName + " · 인테리어", instructions);
        GUI.Label(new Rect(left, panel.y + 30f, width, 20f),
            failure ?? (canPlace ? "좌클릭 / E 배치     R 회전     Esc 취소" : CannotPlace), caption);
        if (!canPlace || failure != null)
            GUI.Label(new Rect(left, panel.y + 50f, width, 20f), "R 회전     Esc 취소", caption);
    }
}
