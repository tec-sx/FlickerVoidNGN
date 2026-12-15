namespace Straylight.Framework.Interface.Input;

/// <summary>What a binding reads: a key, a mouse button, the mouse's movement or its wheel, or a gamepad's button, axis or stick.</summary>
public enum BindingKindType : byte
{
    None,
    Key,
    MouseButton,
    MouseMovement,
    Scroll,
    GamepadButton,
    GamepadAxis,
    GamepadStick,
}
