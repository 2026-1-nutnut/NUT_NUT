using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController), typeof(ItemEquipment))]
public sealed class ItemSandboxPlayer_TEMP : MonoBehaviour
{
    [SerializeField] private Font font;
    [SerializeField] private float baseSpeed = 4f;
    private CharacterController character;
    private ItemEquipment equipment;
    private PlayerInteractor interactor;
    private Vector2 scroll;
    private GUIStyle labelStyle;
    private InventoryToggle inventoryToggle;
    private string pickupStatus;
    public float CurrentSpeed => baseSpeed * equipment.SpeedMultiplier;
    public string PickupStatus => pickupStatus;

    private void Awake()
    {
        character = GetComponent<CharacterController>();
        equipment = GetComponent<ItemEquipment>();
        interactor = GetComponent<PlayerInteractor>();
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
    }

    private void OnEnable()
    {
        if (interactor == null) interactor = GetComponent<PlayerInteractor>();
        if (interactor == null) return;
        interactor.OnPickedUp += HandlePickedUp;
        interactor.OnPickupFailed += HandlePickupFailed;
    }

    private void OnDisable()
    {
        if (interactor == null) return;
        interactor.OnPickedUp -= HandlePickedUp;
        interactor.OnPickupFailed -= HandlePickupFailed;
    }

    private void HandlePickedUp(ItemData item) => pickupStatus = $"{item.displayName}을(를) 주웠어요.";

    private void HandlePickupFailed(ItemData item, string reason)
    {
        if (!InventoryProvider.HasInventory)
        {
            pickupStatus = "인벤토리가 연결되지 않았어요.";
            return;
        }
        var bag = InventoryProvider.Current as PlayerInventory;
        pickupStatus = bag != null && item != null &&
            (item.iconSize.x > bag.BagWidth || item.iconSize.y > bag.BagHeight) ?
            "이 아이템은 더 큰 가방이 필요해요." : "가방 공간이 부족해요. I키로 빈 칸을 확인하세요.";
    }

    private void Update()
    {
        if (TitleMenu_TEMP.IsVisible || SettingsController.IsOpen) return;
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        Vector3 direction = new Vector3(
            (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f), 0f,
            (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
        Move(direction, Time.deltaTime);
    }

    public void Move(Vector3 direction, float deltaTime)
    {
        var before = transform.position;
        character.Move((Vector3.ClampMagnitude(direction, 1f) * CurrentSpeed + Vector3.down * 2f) * deltaTime);
        equipment.RecordMovement(Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude);
        if (direction.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(direction);
    }

    private void OnGUI()
    {
        if (TitleMenu_TEMP.IsVisible || SettingsController.IsOpen) return;
        if (inventoryToggle != null && inventoryToggle.IsVisible) return;
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, wordWrap = true };
        }
        GUILayout.BeginArea(new Rect(16, 16, 260, Mathf.Min(Screen.height - 32, 340)), GUI.skin.box);
        GUILayout.Label("아이템 실험실", labelStyle);
        GUILayout.Label("WASD 이동 · E 길게 눌러 줍기 (0.5~5초)\nI 인벤토리 · 휠 확대/축소", labelStyle);
        GUILayout.Label($"속도 {CurrentSpeed:F1} · 소음 배율 {equipment.NoiseMultiplier:F1}", labelStyle);
        GUILayout.Label("착용 · " + (equipment.Equipped != null ? equipment.Equipped.item.displayName : "없음"), labelStyle);
        if (interactor.Target != null && GetComponent<ItemPickupFeedback>() == null)
            GUILayout.Label($"[E] 길게 눌러 {interactor.Target.Item.displayName} 줍기", labelStyle);
        if (!string.IsNullOrEmpty(pickupStatus)) GUILayout.Label(pickupStatus, labelStyle);
        var inventory = InventoryProvider.Current;
        if (inventory != null)
        {
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var item in inventory.GetItems())
            {
                GUILayout.Label($"{item.displayName} · {item.baseValue} 도토리 · 무게 {item.weight}", labelStyle);
            }
            GUILayout.EndScrollView();
        }
        GUILayout.EndArea();
    }
}
