namespace Straylight.Engine.Managers.Input;

/// <summary>What a device did.</summary>
public enum InputEventType : byte
{
    KeyDown,
    KeyUp,
    ButtonDown,
    ButtonUp,
    MouseMoved,
    Scrolled,
    TextTyped,
    FocusLost,
    GamepadConnected,
    GamepadDisconnected,
    GamepadButtonDown,
    GamepadButtonUp,
    GamepadAxisMoved,
}
