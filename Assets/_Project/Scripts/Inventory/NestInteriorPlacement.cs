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
    private static readonly Color AllowedTint = new(.24f, .88f, .43f, .43f);
    private static readonly Color BlockedTint = new(1f, .25f, .20f, .49f);
    private static readonly List<Decoration> SessionDecorations = new();
    private static NestInteriorPlacement current;
    internal static bool CanStartHere => current != null && current.IsInsidePlacementArea(null);
    [SerializeField] private BoxCollider workshopFloor;
    private readonly List<Decoration> workshopDecorations = new();
    private readonly Dictionary<Decoration, WorldItem> placedItems = new();
    private readonly Collider[] overlaps = new Collider[48];
    private readonly Dictionary<Material, Material> previewMaterials = new();

    private sealed class Decoration
    {
        public string SceneName;
        public WorldItem Prefab;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation;
        public Bounds Bounds;
        public Vector3 Scale;
        public int RemainingUses = -1;
        public double ReadyAt;
    }

    private NestRoomController room;
    private PlayerController workshopPlayer;
    private bool raidPlacement;
    private PlayerInteractor interactor;
    private InventoryToggle inventoryToggle;
    private Transform nest;
    private Collider floor;
    private Camera viewCamera;
    private PlayerInventory inventory;
    private InventoryPlacement source;
    private WorldItem prefab;
    private Bounds modelBounds;
    private Vector3 modelScale;
    private Transform ghost;
    private BoxCollider clearanceProbe;
    private LineRenderer footprint;
    private Shader previewShader;
    private Material allowedMaterial;
    private Material blockedMaterial;
    private GUIStyle instructions;
    private GUIStyle caption;
    private bool canPlace;
    private int beginFrame;
    private int quarterTurns;
    private string failure;

    private const string StarryPaintingId = "picture_frame_4";
    internal static TownCheckpoint.Furniture[] SaveDecorations(SaveCatalog assets) =>
        SessionDecorations.ConvertAll(d => new TownCheckpoint.Furniture {
            scene = d.SceneName, prefab = assets.Key(d.Prefab), position = d.LocalPosition,
            rotation = d.LocalRotation, bounds = d.Bounds, scale = d.Scale, uses = d.RemainingUses,
            cooldown = Mathf.Max(0f, (float)(d.ReadyAt - Time.timeAsDouble))
        }).ToArray();

    internal static Action PrepareDecorations(TownCheckpoint.Furniture[] records, SaveCatalog assets)
    {
        var decoded = Array.ConvertAll(records, d => new Decoration {
            SceneName = d.scene, Prefab = assets.Resolve<WorldItem>(d.prefab), LocalPosition = d.position,
            LocalRotation = d.rotation, Bounds = d.bounds, Scale = d.scale, RemainingUses = d.uses,
            ReadyAt = Time.timeAsDouble + d.cooldown
        });
        return () => {
            SessionDecorations.Clear();
            SessionDecorations.AddRange(decoded);
        };
    }
    internal static bool HasStarryPainting => SessionDecorations.Exists(d => d.Prefab.Item.id == StarryPaintingId);

    private List<Decoration> StorageFor(Decoration decoration)
    {
        if (!raidPlacement && workshopFloor == null) return SessionDecorations;
        if ((decoration.SceneName is "01_Nest" or "Sandbox_Items") && decoration.Prefab.Item.id == StarryPaintingId)
            return SessionDecorations;
        return workshopDecorations;
    }
    private bool UsesSceneFloor(ItemData item) => raidPlacement || (workshopFloor != null &&
        item is RaidUtilityItemData { kind: RaidUtilityItemData.UtilityKind.HideBox });

    private bool IsInsidePlacementArea(ItemData item)
    {
        if (UsesSceneFloor(item))
            return workshopPlayer != null && RaidUtilityItems.Current?.GetOccupiedBox(workshopPlayer) == null &&
                   workshopPlayer.Machine?.Current is not (PlayerCapturedState or PlayerDoorHangState);
        if (workshopFloor == null) return room != null && room.IsInsideNest;
        if (workshopPlayer == null) return false;
        Vector3 feet = workshopPlayer.FeetPosition;
        Bounds bounds = workshopFloor.bounds;
        return feet.y >= bounds.max.y - .1f && feet.y <= bounds.max.y + 2f &&
               bounds.Contains(new Vector3(feet.x, bounds.center.y, feet.z));
    }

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
        bool raid = scene.name == GameManager.DefaultRaidSceneName ||
            (Application.isEditor && scene.path == RaidUtilityItems.PracticeScenePath);
        if (!raid && scene.name != GameManager.DefaultSettlementSceneName) return;
        var root = new GameObject("Nest Interior Placement");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<NestInteriorPlacement>().raidPlacement = raid;
    }

    private void OnEnable() => current = this;

    private void Start()
    {
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
        viewCamera = Camera.main;
        if (workshopFloor != null || raidPlacement)
        {
            workshopPlayer = FindFirstObjectByType<PlayerController>();
            interactor = workshopPlayer != null ? workshopPlayer.GetComponent<PlayerInteractor>() : null;
            nest = transform;
            floor = workshopFloor;
        }
        else
        {
            room = FindFirstObjectByType<NestRoomController>();
            var townPlayer = FindFirstObjectByType<TownPlayerTemp>();
            interactor = townPlayer != null ? townPlayer.GetComponent<PlayerInteractor>() : null;
            nest = GameObject.Find("NestInterior_TEMP")?.transform;
            if (nest == null) return;
            foreach (var candidate in nest.GetComponentsInChildren<Collider>(true))
                if (candidate.name is "Visual_Floor_TEMP" or "LivingRoom")
                {
                    floor = candidate;
                    break;
                }
        }

        foreach (var decoration in SessionDecorations)
            if (decoration.SceneName == gameObject.scene.name)
                placedItems.Add(decoration, Spawn(decoration, true));

        if (interactor != null) interactor.OnPickedUp += HandleDecorationPickup;
    }

    internal static string StartPlacement(PlayerInventory inventory, InventoryPlacement placement, WorldItem prefab)
    {
        if (current == null || !current.IsInsidePlacementArea(placement.Item))
            return "지금은 인테리어를 배치할 수 없어요.";
        return current.Begin(inventory, placement, prefab);
    }

    private string Begin(PlayerInventory bag, InventoryPlacement placement, WorldItem itemPrefab)
    {
        if (ghost != null || TownInputLock.IsLocked || SettingsController.IsOpen)
            return "다른 상호작용을 끝낸 뒤 다시 시도해 주세요.";
        if ((!UsesSceneFloor(placement.Item) && floor == null) || viewCamera == null || inventoryToggle == null || itemPrefab == null ||
            itemPrefab.Item != placement.Item || placement.Count != 1 || bag == null ||
            !ReferenceEquals(InventoryProvider.Current, bag) || !bag.CanDiscardPlacement(placement.Id))
            return "지금은 배치할 수 없어요.";
        var visual = itemPrefab.transform.Find("Model_TEMP");
        modelScale = itemPrefab.ScaleForWorldSize(placement.WorldSizeAt(0));
        if (visual == null || !WorldItem.TryGetModelBounds(itemPrefab.gameObject, modelScale, out modelBounds) ||
            !PrepareMaterials())
            return "배치 모델을 불러올 수 없어요.";

        inventory = bag;
        source = placement;
        prefab = itemPrefab;
        beginFrame = Time.frameCount;
        quarterTurns = 0;
        failure = null;
        CreatePreview(visual, modelScale);
        inventoryToggle.SetWorkshopPlacementOpen(true);
        inventoryToggle.Close();
        return null;
    }

    private bool PrepareMaterials()
    {
        if (allowedMaterial != null && blockedMaterial != null) return true;
        previewShader = Resources.Load<Shader>("NutNutInteriorPreview");
        if (previewShader == null || !previewShader.isSupported) return false;
        allowedMaterial = MakeFootprintMaterial(AllowedTint);
        blockedMaterial = MakeFootprintMaterial(BlockedTint);
        return true;
    }

    private Material MakeFootprintMaterial(Color tint)
    {
        var material = new Material(previewShader);
        material.SetColor("_PreviewTint", new Color(tint.r, tint.g, tint.b, 1f));
        material.SetFloat("_Opacity", .87f);
        return material;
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
        visual.localPosition = Vector3.Scale(visual.localPosition, scale);
        visual.localScale = Vector3.Scale(visual.localScale, scale);
        foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null) slots[i] = GetPreviewMaterial(slots[i]);
            renderer.sharedMaterials = slots;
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
        for (int i = 0; i < 4; i++) footprint.SetPosition(i, FloorCorner(i) + Vector3.up * .007f);
        ghost.gameObject.SetActive(false);
    }

    private Material GetPreviewMaterial(Material original)
    {
        if (previewMaterials.TryGetValue(original, out var existing)) return existing;

        var material = new Material(previewShader);
        var textureProperty = original.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
        if (original.HasProperty(textureProperty))
        {
            var texture = original.GetTexture(textureProperty);
            if (texture != null) material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", original.GetTextureScale(textureProperty));
            material.SetTextureOffset("_BaseMap", original.GetTextureOffset(textureProperty));
        }
        var colorProperty = original.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
        if (original.HasProperty(colorProperty)) material.SetColor("_BaseColor", original.GetColor(colorProperty));
        previewMaterials.Add(original, material);
        return material;
    }

    private void Update()
    {
        if (ghost == null || Time.frameCount == beginFrame) return;
        var keyboard = Keyboard.current;
        if (keyboard?.escapeKey.wasPressedThisFrame == true || KeyboardBindings.Pressed(KeyboardAction.Inventory) ||
            TownInputLock.IsLocked || SettingsController.IsOpen || DebugPanel_TEMP.BlocksEscape ||
            !IsInsidePlacementArea(source.Item) || inventoryToggle.IsInventoryPanelVisible)
        {
            Cancel();
            return;
        }

        var mouse = Mouse.current;
        if (mouse == null) return;
        if (KeyboardBindings.Pressed(KeyboardAction.RotateItem))
        {
            quarterTurns = (quarterTurns + 1) % 4;
            failure = null;
        }

        UpdatePreview(viewCamera.ScreenPointToRay(mouse.position.ReadValue()));
        if (canPlace && (mouse.leftButton.wasPressedThisFrame || KeyboardBindings.Pressed(KeyboardAction.Interact)))
            Confirm();
    }

    private void UpdatePreview(Ray ray)
    {
        canPlace = false;
        bool hasSurface;
        RaycastHit hit;
        bool sceneFloor = UsesSceneFloor(source.Item);
        if (sceneFloor)
        {
            hasSurface = Physics.Raycast(ray, out hit, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            floor = hasSurface ? hit.collider : null;
        }
        else
        {
            hasSurface = floor.Raycast(ray, out hit, 80f);
        }
        bool floorHit = hasSurface && hit.normal.y >= .75f && (!sceneFloor || hit.collider.GetComponentInParent<WorldItem>() == null);
        Vector3 aim = hit.point;
        if (!floorHit)
        {
            var groundPlane = new Plane(Vector3.up, sceneFloor ? workshopPlayer.FeetPosition : nest.position);
            if (!groundPlane.Raycast(ray, out var distance) || distance > 80f)
            {
                ApplyPreviewAppearance(false);
                return;
            }
            aim = ray.GetPoint(distance);
        }

        var local = nest.InverseTransformPoint(aim);
        local.x = Mathf.Round(local.x / GridStep) * GridStep;
        local.z = Mathf.Round(local.z / GridStep) * GridStep;
        var snapped = nest.TransformPoint(local);
        var rotation = nest.rotation * Quaternion.Euler(0f, quarterTurns * 90f, 0f);
        if (TryGetFloor(snapped, out var ground))
        {
            snapped.y = ground.point.y;
            var pose = snapped + Vector3.up * (FloorClearance - modelBounds.min.y);
            canPlace = floorHit && HasClearSpace(pose, rotation);
        }

        ghost.SetPositionAndRotation(snapped + Vector3.up * (FloorClearance - modelBounds.min.y), rotation);
        ghost.gameObject.SetActive(true);
        ApplyPreviewAppearance(canPlace);
    }

    private bool TryGetFloor(Vector3 point, out RaycastHit hit)
    {
        if (UsesSceneFloor(source.Item))
        {
            var supportRay = new Ray(point + Vector3.up * .14f, Vector3.down);
            return Physics.Raycast(supportRay, out hit, .26f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                   hit.normal.y >= .75f && hit.collider.GetComponentInParent<WorldItem>() == null;
        }
        hit = default;
        if (floor == null) return false;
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
            if ((UsesSceneFloor(source.Item) && !hit.isTrigger || hit == floor) && !Physics.ComputePenetration(clearanceProbe, position, rotation,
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

    private void ApplyPreviewAppearance(bool valid)
    {
        var outline = valid ? allowedMaterial : blockedMaterial;
        if (footprint.sharedMaterial == outline) return;
        foreach (var material in previewMaterials.Values)
            material.SetColor("_PreviewTint", valid ? AllowedTint : BlockedTint);
        footprint.sharedMaterial = outline;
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
            SceneName = gameObject.scene.name,
            Prefab = prefab,
            LocalPosition = nest.InverseTransformPoint(ghost.position),
            LocalRotation = Quaternion.Inverse(nest.rotation) * ghost.rotation,
            Bounds = modelBounds,
            Scale = modelScale,
            RemainingUses = source.RemainingUses,
            ReadyAt = source.ReadyAt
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

        StorageFor(decoration).Add(decoration);
        placedItems.Add(decoration, result);
        result.gameObject.SetActive(true);
        RefreshTownSky(decoration);
        Physics.SyncTransforms();
        Cancel();
    }

    private WorldItem Spawn(Decoration decoration, bool visible)
    {
        var instance = Instantiate(decoration.Prefab, nest, false);
        instance.gameObject.SetActive(false);
        instance.RemainingUses = decoration.RemainingUses;
        instance.ReadyAt = decoration.ReadyAt;
        instance.IsPlacedHideBox = instance.Item is RaidUtilityItemData { kind: RaidUtilityItemData.UtilityKind.HideBox };
        if (gameObject.scene.path == RaidUtilityItems.PracticeScenePath && instance.Item.id == "jack_in_the_box")
            instance.CanBePickedUp = false;
        instance.name = decoration.Prefab.Item.displayName;
        instance.transform.SetLocalPositionAndRotation(decoration.LocalPosition, decoration.LocalRotation);
        instance.transform.localScale = Vector3.one;
        var parentScale = instance.transform.lossyScale;
        var scale = decoration.Scale;
        instance.transform.localScale = new Vector3(scale.x / parentScale.x, scale.y / parentScale.y, scale.z / parentScale.z);
        if (!instance.IsPlacedHideBox)
        {
            var volume = instance.gameObject.AddComponent<BoxCollider>();
            var inverseScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            volume.center = Vector3.Scale(decoration.Bounds.center, inverseScale);
            volume.size = Vector3.Scale(decoration.Bounds.size, inverseScale);
        }
        PlacedInteriorItem.Configure(instance, raidPlacement);
        if (workshopFloor != null && (gameObject.scene.name is "01_Nest" or "Sandbox_Items") &&
            instance.Item.id == StarryPaintingId)
            instance.gameObject.AddComponent<NestStarryNightPainting>();
        instance.gameObject.SetActive(visible);
        return instance;
    }

    internal static bool TryRecover(WorldItem item)
    {
        if (current == null || item == null || !item.TryCollect(InventoryProvider.Current)) return false;
        item.RemoveFromWorld();
        current.HandleDecorationPickup(item.Item);
        return true;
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
        StorageFor(recovered).Remove(recovered);
        RefreshTownSky(recovered);
    }

    private void RefreshTownSky(Decoration decoration)
    {
        if (decoration.SceneName == GameManager.DefaultSettlementSceneName && decoration.Prefab.Item.id == StarryPaintingId)
            FindFirstObjectByType<TownLighting>()?.RefreshSky();
    }

    private void Cancel()
    {
        if (ghost != null)
        {
            ghost.gameObject.SetActive(false);
            Destroy(ghost.gameObject);
        }
        foreach (var material in previewMaterials.Values) Destroy(material);
        previewMaterials.Clear();
        ghost = null;
        source = default;
        if (workshopFloor != null) floor = workshopFloor;
        canPlace = false;
        if (inventory != null && inventoryToggle != null) inventoryToggle.SetWorkshopPlacementOpen(false);
        inventory = null;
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
        var keys = KeyboardBindings.Current;
        string rotate = $"{keys.ShortLabel(KeyboardAction.RotateItem)} 회전     Esc 취소";
        GUI.Label(new Rect(left, panel.y + 30f, width, 20f),
            failure ?? (canPlace ? $"좌클릭 / {keys.ShortLabel(KeyboardAction.Interact)} 배치     {rotate}" : CannotPlace), caption);
        if (!canPlace || failure != null)
            GUI.Label(new Rect(left, panel.y + 50f, width, 20f), rotate, caption);
    }
}
