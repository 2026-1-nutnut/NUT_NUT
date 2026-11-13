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
    private GUIStyle buttonStyle;
    private InventoryToggle inventoryToggle;
    public float CurrentSpeed => baseSpeed * equipment.SpeedMultiplier;

    private void Awake()
    {
        character = GetComponent<CharacterController>();
        equipment = GetComponent<ItemEquipment>();
        interactor = GetComponent<PlayerInteractor>();
        inventoryToggle = FindFirstObjectByType<InventoryToggle>();
    }

    private void Update()
    {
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
        if (inventoryToggle != null && inventoryToggle.IsVisible) return;
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, wordWrap = true };
            buttonStyle = new GUIStyle(GUI.skin.button) { font = font, fontSize = 16 };
        }
        GUILayout.BeginArea(new Rect(16, 16, 260, Mathf.Min(Screen.height - 32, 340)), GUI.skin.box);
        GUILayout.Label("아이템 실험실", labelStyle);
        GUILayout.Label("WASD 이동 · E 즉시 줍기\nI 인벤토리 · 휠 확대/축소", labelStyle);
        GUILayout.Label($"속도 {CurrentSpeed:F1} · 소음 배율 {equipment.NoiseMultiplier:F1}", labelStyle);
        GUILayout.Label("착용 · " + (equipment.Equipped != null ? equipment.Equipped.item.displayName : "없음"), labelStyle);
        if (GUILayout.Button("신발 벗기", buttonStyle)) equipment.Unequip();
        if (interactor.Target != null)
            GUILayout.Label($"[E] {interactor.Target.Item.displayName} 줍기", labelStyle);
        var inventory = InventoryProvider.Current;
        if (inventory != null)
        {
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var item in inventory.GetItems())
            {
                GUILayout.Label($"{item.displayName} · {item.baseValue} 도토리 · 무게 {item.weight}", labelStyle);
                if (item.category == ItemCategory.Gear && GUILayout.Button(item.displayName + " 착용", buttonStyle))
                    equipment.TryEquip(item);
            }
            GUILayout.EndScrollView();
        }
        GUILayout.EndArea();
    }
}
