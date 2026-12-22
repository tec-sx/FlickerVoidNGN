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

    private readonly GamepadInfo[] _gamepads;
    private readonly string[] _keyNames;
    private int _keyNamesVersion;
    private InputEvent[] _items;
    private InputEvent[] _taken;
    private int _count;

    public InputEvents()
    {
        _items = new InputEvent[256];
        _taken = new InputEvent[256];
        _gamepads = new GamepadInfo[MaxGamepads];
        _keyNames = new string[256];
        Array.Fill(_keyNames, "");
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

    /// <summary>A gamepad plugged in; what it is travels beside the events, which hold numbers only. Gamepads past the fourth are ignored.</summary>
    public void ConnectGamepad(int gamepad, string name, GamepadKind kind = GamepadKind.Unknown)
    {
        if ((uint)gamepad >= MaxGamepads)
        {
            return;
        }

        _gamepads[gamepad] = new GamepadInfo(gamepad, name, kind);
        InputEvent connected = new InputEvent(InputEventType.GamepadConnected, gamepad, 0, 0, 0);
        Add(connected);
    }

    /// <summary>What the player's keyboard prints on the key; the window says it as it opens and again as the layout changes.</summary>
    public void NameKey(Key key, string name)
    {
        if (_keyNames[(int)key] != name)
        {
            _keyNames[(int)key] = name;
            _keyNamesVersion++;
        }
    }

    /// <summary>The character the player's keyboard prints on the key; empty for a key without one, and where no window told the layout.</summary>
    public string GetKeyName(Key key)
    {
        return _keyNames[(int)key];
    }

    /// <summary>Goes up whenever a key's name changes.</summary>
    public int KeyNamesVersion => _keyNamesVersion;

    public ReadOnlySpan<InputEvent> AsSpan()
    {
        return new ReadOnlySpan<InputEvent>(_items, 0, _count);
    }

    public void Clear()
    {
        _count = 0;
    }

    /// <summary>Puts what was collected aside for <see cref="GetTaken"/>, until the next call, and collects anew; says how many.</summary>
    internal int Take()
    {
        InputEvent[] taken = _items;
        _items = _taken;
        _taken = taken;
        int count = _count;
        _count = 0;
        return count;
    }

    internal ReadOnlySpan<InputEvent> GetTaken(int count)
    {
        return new ReadOnlySpan<InputEvent>(_taken, 0, count);
    }

    internal GamepadInfo GetGamepad(int gamepad)
    {
        return _gamepads[gamepad];
    }

    // Rare: a frame with more events than ever before. The array then stays at its new size.
    private void Grow()
    {
        InputEvent[] items = new InputEvent[_items.Length * 2];
        Array.Copy(_items, items, _count);
        _items = items;
    }
}
