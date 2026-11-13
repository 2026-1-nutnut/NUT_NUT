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
    public float CurrentSpeed => baseSpeed * equipment.SpeedMultiplier;

    private void Awake()
    {
        character = GetComponent<CharacterController>();
        equipment = GetComponent<ItemEquipment>();
        interactor = GetComponent<PlayerInteractor>();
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
        if (font != null) GUI.skin.font = font;
        GUILayout.BeginArea(new Rect(16, 16, 350, Screen.height - 32), GUI.skin.box);
        GUILayout.Label("아이템 실험실 · WASD 이동 / E 홀드 줍기 / I 인벤토리");
        GUILayout.Label($"이동속도 {CurrentSpeed:F1} · 이동 소음 배율 {equipment.NoiseMultiplier:F1}");
        GUILayout.Label("착용 · " + (equipment.Equipped != null ? equipment.Equipped.item.displayName : "없음"));
        if (GUILayout.Button("신발 벗기")) equipment.Unequip();
        if (interactor.Target != null)
            GUILayout.Label($"{interactor.Target.Item.displayName} · 줍기 {interactor.Progress:P0}");
        var inventory = InventoryProvider.Current;
        if (inventory != null)
        {
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var item in inventory.GetItems())
            {
                GUILayout.Label($"{item.displayName} · {item.baseValue} 도토리 · 무게 {item.weight}");
                if (item.category == ItemCategory.Gear && GUILayout.Button(item.displayName + " 착용"))
                    equipment.TryEquip(item);
            }
            GUILayout.EndScrollView();
        }
        GUILayout.EndArea();
    }
}
