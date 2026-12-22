namespace Straylight.Engine.Managers.Input;

/// <summary>A connected gamepad: the number its events carry, the name its maker gave it and whose buttons it has.</summary>
public readonly struct GamepadInfo
{
    public readonly int Index;
    public readonly string Name;
    public readonly GamepadKind Kind;

    public GamepadInfo(int index, string name, GamepadKind kind)
    {
        Index = index;
        Name = name;
        Kind = kind;
    }
}
