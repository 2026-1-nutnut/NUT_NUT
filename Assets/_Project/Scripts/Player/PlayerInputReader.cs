using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputReader : MonoBehaviour
{
    private InputAction moveAction;
    private InputAction sneakAction;
    private InputAction jumpAction;
    private InputAction dashAction;

    private void Awake()
    {
        CreateActions();
    }

    private void OnEnable()
    {
        CreateActions();
        moveAction.Enable();
        sneakAction.Enable();
        jumpAction.Enable();
        dashAction.Enable();
    }

    private void OnDisable()
    {
        moveAction?.Disable();
        sneakAction?.Disable();
        jumpAction?.Disable();
        dashAction?.Disable();
    }

    private void OnDestroy()
    {
        moveAction?.Dispose();
        sneakAction?.Dispose();
        jumpAction?.Dispose();
        dashAction?.Dispose();
    }

    public MoveInput Read()
    {
        if (!isActiveAndEnabled)
            return default;

        return new MoveInput
        {
            Move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f),
            SneakHeld = sneakAction.IsPressed(),
            JumpPressed = jumpAction.WasPressedThisFrame(),
            JumpHeld = jumpAction.IsPressed(),
            DashPressed = dashAction.WasPressedThisFrame()
        };
    }

    private void CreateActions()
    {
        if (moveAction != null)
            return;

        moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        sneakAction = new InputAction("Sneak", InputActionType.Button, "<Keyboard>/leftCtrl");
        jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
        dashAction = new InputAction("Dash", InputActionType.Button, "<Keyboard>/leftShift");
    }
}
