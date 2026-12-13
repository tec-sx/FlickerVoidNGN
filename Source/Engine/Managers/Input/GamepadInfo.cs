namespace Straylight.Engine.Managers.Input;

/// <summary>A connected gamepad: the number its events carry and the name its maker gave it.</summary>
public readonly struct GamepadInfo
{
    public readonly int Index;
    public readonly string Name;

    public GamepadInfo(int index, string name)
    {
        Index = index;
        Name = name;
    }
}
