namespace Straylight.Engine.Managers.Input;

/// <summary>A mouse button, numbered as SDL numbers it, so the window turns one into the other with a cast.</summary>
public enum MouseButton : byte
{
    Left = 1,
    Middle = 2,
    Right = 3,
    Back = 4,
    Forward = 5,
}
