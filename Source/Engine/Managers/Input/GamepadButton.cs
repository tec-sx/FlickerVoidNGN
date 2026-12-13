namespace Straylight.Engine.Managers.Input;

/// <summary>A gamepad's button by its place, not its letter, as the letters differ between makers.</summary>
public enum GamepadButton : byte
{
    South,
    East,
    West,
    North,
    LeftShoulder,
    RightShoulder,
    LeftStick,
    RightStick,
    Back,
    Start,
    DPadUp,
    DPadDown,
    DPadLeft,
    DPadRight,
}
