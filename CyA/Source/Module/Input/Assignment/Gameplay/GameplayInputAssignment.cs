using CyA.Source.Module.Input.Context;
using TKingEngine.API.Module.Input;
using TKingEngine.API.Module.Input.Action.Type;
using TKingEngine.API.Module.Input.Mapping.Axis;
using TKingEngine.API.Module.Input.Mapping.Gamepad;
using TKingEngine.API.Module.Input.Mapping.Keyboard;
using TKingEngine.API.Module.Input.Mapping.Mouse;

namespace CyA.Source.Module.Input.Assignment.Gameplay;

/// <summary>
/// Owns the gameplay input assignment: creation of the "Gameplay" action map, all gameplay
/// action registrations with their keyboard, mouse, and gamepad bindings, and activation of
/// the gameplay input context.
/// </summary>
/// <remarks>
/// Action identities live in <see cref="Handle.GameplayHandles"/>; this class is the single
/// place where those actions are bound to physical input sources.
/// </remarks>
internal static class GameplayInputAssignment
{
    /// <summary>Registers the gameplay action map, all its actions, and activates the gameplay context.</summary>
    public static void Assign(IInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        input.Register.CreateMap(Handle.GameplayHandles.Map, 50);

        input.Register.Action(Handle.GameplayHandles.Map, "MoveForward", InputActionType.Held)
            .AddKey(KeyCode.W)
            .AddGamepad(GamepadButton.DPadUp)
            .AddAxis(GamepadAxis.LeftStickY);

        input.Register.Action(Handle.GameplayHandles.Map, "MoveBackward", InputActionType.Held)
            .AddKey(KeyCode.S)
            .AddGamepad(GamepadButton.DPadDown)
            .AddAxis(GamepadAxis.LeftStickY);

        input.Register.Action(Handle.GameplayHandles.Map, "MoveLeft", InputActionType.Held)
            .AddKey(KeyCode.A)
            .AddGamepad(GamepadButton.DPadLeft)
            .AddAxis(GamepadAxis.LeftStickX);

        input.Register.Action(Handle.GameplayHandles.Map, "MoveRight", InputActionType.Held)
            .AddKey(KeyCode.D)
            .AddGamepad(GamepadButton.DPadRight)
            .AddAxis(GamepadAxis.LeftStickX);

        input.Register.Action(Handle.GameplayHandles.Map, "Sprint", InputActionType.Held)
            .AddKey(KeyCode.LeftShift)
            .AddGamepad(GamepadButton.Y);

        input.Register.Action(Handle.GameplayHandles.Map, "MoveUp", InputActionType.Held)
            .AddKey(KeyCode.Space)
            .AddGamepad(GamepadButton.RightBumper);

        input.Register.Action(Handle.GameplayHandles.Map, "MoveDown", InputActionType.Held)
            .AddKey(KeyCode.LeftControl)
            .AddGamepad(GamepadButton.LeftBumper);

        input.Register.Action(Handle.GameplayHandles.Map, "Jump", InputActionType.Pressed)
            .AddKey(KeyCode.Space)
            .AddGamepad(GamepadButton.LeftStick);

        input.Register.Action(Handle.GameplayHandles.Map, "Attack", InputActionType.Pressed)
            .AddMouse(MouseButton.Left)
            .AddGamepad(GamepadButton.RightStick);

        input.Register.Action(Handle.GameplayHandles.Map, "MoveUpDouble", InputActionType.DoublePress)
            .AddKey(KeyCode.V);

        input.Register.Action(Handle.GameplayHandles.Map, "Inventar", InputActionType.DoublePress)
            .AddKey(KeyCode.I);

        input.Register.Action(Handle.GameplayHandles.Map, "MoveUpLong", InputActionType.LongPress)
            .AddKey(KeyCode.C);

        input.Register.Action(Handle.GameplayHandles.Map, "ToggleCursorLock", InputActionType.Held)
            .AddKey(KeyCode.Escape);

        input.Register.Action(Handle.GameplayHandles.Map, "Debug", InputActionType.Held)
            .AddKey(KeyCode.F3, KeyCode.G);

        input.Register.Action(Handle.GameplayHandles.Map, "ToggleWindowMode", InputActionType.Pressed)
            .AddKey(KeyCode.F11);

        input.Register.Action(Handle.GameplayHandles.Map, "DebugVertices", InputActionType.Pressed)
            .AddKey(KeyCode.F9);

        input.Register.Action(Handle.GameplayHandles.Map, "DebugIndices", InputActionType.Pressed)
            .AddKey(KeyCode.F10);

        input.Register.Action(Handle.GameplayHandles.Map, "DebugTextures", InputActionType.Pressed)
            .AddKey(KeyCode.F8);

        input.RegisterMapSet(InputContexts.Gameplay, Handle.GameplayHandles.Map);
        input.SetActionMapSet(InputContexts.Gameplay);
    }
}