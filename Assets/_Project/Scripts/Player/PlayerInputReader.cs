using UnityEngine;

public class PlayerInputReader : MonoBehaviour
{
    public MoveInput Read()
    {
        if (!isActiveAndEnabled || SettingsController.IsOpen)
            return default;

        return new MoveInput
        {
            Move = KeyboardBindings.ReadMovement(),
            SneakHeld = KeyboardBindings.Held(KeyboardAction.Sneak),
            JumpPressed = KeyboardBindings.Pressed(KeyboardAction.Jump),
            JumpHeld = KeyboardBindings.Held(KeyboardAction.Jump)
        };
    }

}
