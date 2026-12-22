using System.Runtime.CompilerServices;

namespace Straylight.Engine.Managers.Input;

/// <summary>A gamepad's six axes.</summary>
[InlineArray(6)]
internal struct AxisValues
{
    private float _element;
}

/// <summary>What one gamepad holds now: its buttons as bits, its axes as they came.</summary>
internal struct GamepadState
{
    public int Down;
    public int Pressed;
    public int Released;
    public AxisValues Axes;
}

/// <summary>The four gamepads followed.</summary>
[InlineArray(InputEvents.MaxGamepads)]
internal struct GamepadStates
{
    private GamepadState _element;
}
