using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class RaidExtraction : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private InventoryToggle inventoryToggle;
    [SerializeField] private Font promptFont;
    [SerializeField, Min(0.1f)] private float radius = 1.5f;

    private bool transitionRequested;
    private GUIStyle promptStyle;
    private PlayerController playerController;

    public bool IsPromptVisible => isActiveAndEnabled && !transitionRequested && player != null &&
        (player.position - transform.position).sqrMagnitude <= radius * radius &&
        GameManager.Instance != null && GameManager.Instance.CurrentPhase == DayPhase.NightRaid &&
        !(playerController?.Machine?.Current is PlayerCapturedState) &&
        !TownInputLock.IsLocked && !SettingsController.IsOpen && !DebugPanel_TEMP.BlocksEscape &&
        (inventoryToggle == null || !inventoryToggle.IsVisible);

    private void Awake() => playerController = player != null ? player.GetComponent<PlayerController>() : null;

    private void LateUpdate()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.fKey.wasPressedThisFrame || !IsPromptVisible) return;
        // Do not extract on the same frame that a menu is opened or closed.
        if (keyboard.iKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) return;

        transitionRequested = true;
        if (!GameManager.Instance.EndRaid(RaidEndReason.Extracted)) transitionRequested = false;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !IsPromptVisible) return;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                font = promptFont,
                fontSize = 20,
                normal = { textColor = new Color32(255, 247, 224, 255) }
            };
        }

        // Leave room for the pickup card below the extraction prompt.
        Rect safeArea = Screen.safeArea;
        float width = Mathf.Clamp(safeArea.width - 32f, 1f, 260f);
        float top = Mathf.Max(Screen.height - safeArea.yMax, Screen.height - safeArea.yMin - 200f);
        var rect = new Rect(safeArea.center.x - width * 0.5f, top, width, 42f);
        Color previousColor = GUI.color;
        GUI.color = new Color32(32, 41, 32, 238);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(rect, promptFont != null ? "[F] 마을로 돌아가기" : "[F] Return to town", promptStyle);
        GUI.color = previousColor;
    }
}
