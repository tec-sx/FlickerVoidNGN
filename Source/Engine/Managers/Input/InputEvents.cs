using System;
using System.Runtime.CompilerServices;

namespace Straylight.Engine.Managers.Input;

/// <summary>
/// What the devices did since the last frame, in order: the window writes here as it reads the system's messages, a test or a
/// recording writes its own, and the Input Manager reads and empties it as the frame begins.
/// </summary>
public sealed class InputEvents
{
    /// <summary>Gamepads the engine follows at once.</summary>
    public const int MaxGamepads = 4;

    private readonly string[] _gamepadNames;
    private InputEvent[] _items;
    private int _count;

    public InputEvents()
    {
        _items = new InputEvent[256];
        _gamepadNames = new string[MaxGamepads];
        for (int index = 0; index < MaxGamepads; index++)
        {
            _gamepadNames[index] = "";
        }
    }

    public int Count => _count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Add(in InputEvent item)
    {
        if (_count == _items.Length)
        {
            Grow();
        }

        _items[_count] = item;
        _count++;
    }

    /// <summary>A gamepad plugged in; its name travels beside the events, which hold numbers only. Gamepads past the fourth are ignored.</summary>
    public void ConnectGamepad(int gamepad, string name)
    {
        if ((uint)gamepad >= MaxGamepads)
        {
            return;
        }

        _gamepadNames[gamepad] = name;
        InputEvent connected = new InputEvent(InputEventType.GamepadConnected, gamepad, 0, 0, 0);
        Add(connected);
    }

    public ReadOnlySpan<InputEvent> AsSpan()
    {
        return new ReadOnlySpan<InputEvent>(_items, 0, _count);
    }

    public void Clear()
    {
        _count = 0;
    }

    internal string GetGamepadName(int gamepad)
    {
        return _gamepadNames[gamepad];
    }

    // Rare: a frame with more events than ever before. The array then stays at its new size.
    private void Grow()
    {
        InputEvent[] items = new InputEvent[_items.Length * 2];
        Array.Copy(_items, items, _count);
        _items = items;
    }
}
