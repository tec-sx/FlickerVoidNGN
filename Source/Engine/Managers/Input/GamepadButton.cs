namespace Straylight.Engine.Managers.Input;

/// <summary>
/// A gamepad's button by its place, not its letter, as the letters differ between makers; numbered as SDL numbers a game
/// controller's buttons, so the window turns one into the other with a cast.
/// </summary>
public enum GamepadButton : byte
{
    South = 0,
    East = 1,
    West = 2,
    North = 3,
    Back = 4,
    Guide = 5,
    Start = 6,
    LeftStick = 7,
    RightStick = 8,
    LeftShoulder = 9,
    RightShoulder = 10,
    DPadUp = 11,
    DPadDown = 12,
    DPadLeft = 13,
    DPadRight = 14,
}
