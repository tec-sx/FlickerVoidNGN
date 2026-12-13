namespace Straylight.Engine.Managers.Input;

/// <summary>A gamepad's sticks and triggers, numbered as SDL numbers them.</summary>
public enum GamepadAxis : byte
{
    LeftX = 0,
    LeftY = 1,
    RightX = 2,
    RightY = 3,
    LeftTrigger = 4,
    RightTrigger = 5,
}
