using System;
using System.Numerics;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Managers.Input;

/// <summary>
/// The keyboard, the mouse and the gamepads for the current frame. The window writes what they did into <see cref="Events"/>;
/// <see cref="BeginFrame"/> applies it, and every question after is answered from bits and numbers held here, in line. What needs
/// the order things happened in, as a text field does, reads <see cref="FrameEvents"/>.
/// </summary>
public sealed class InputManager
{
    private const int MaxKeys = 256;
    private const int KeyWords = MaxKeys / 64;

    /// <summary>Where the window, or a test, puts what happened.</summary>
    public readonly InputEvents Events;

    /// <summary>The largest dead zone, so there is always a range left to spread the rest over.</summary>
    public const float MaxDeadZone = 0.9f;

    private readonly LogCategory _log;
    private readonly GamepadInfo[] _connected;
    private KeyBits _keysDown;
    private KeyBits _keysPressed;
    private KeyBits _keysReleased;
    private int _buttonsDown;
    private int _buttonsPressed;
    private int _buttonsReleased;
    private GamepadStates _gamepads;
    private int _connectedCount;
    private int _frameEventCount;
    private Vector2 _mousePosition;
    private Vector2 _mouseDelta;
    private float _scrollDelta;
    private float _stickDeadZone = 0.15f;
    private float _triggerDeadZone = 0.05f;

    // False until the first mouse event, and again after the window lost focus: the pointer is then found somewhere, not moved there.
    private bool _mouseKnown;
    private readonly MainThread _thread = MainThread.Here();

    public InputManager(LogCategory log)
    {
        _log = log;
        Events = new InputEvents();
        _connected = new GamepadInfo[InputEvents.MaxGamepads];
    }

    /// <summary>
    /// How far a stick moves from its middle before it counts, 0.15 unless set; what is past it is spread over the whole range. Held
    /// between 0 and <see cref="MaxDeadZone"/>, and a number that is none leaves it as it was.
    /// </summary>
    public float GamepadDeadZone
    {
        get
        {
            return _stickDeadZone;
        }

        set
        {
            _stickDeadZone = HoldDeadZone(value, _stickDeadZone);
        }
    }

    /// <summary>How far a trigger is pulled before it counts, 0.05 unless set, held as <see cref="GamepadDeadZone"/> is.</summary>
    public float TriggerDeadZone
    {
        get
        {
            return _triggerDeadZone;
        }

        set
        {
            _triggerDeadZone = HoldDeadZone(value, _triggerDeadZone);
        }
    }

    /// <summary>The pointer's place in pixels from the window's top left.</summary>
    public Vector2 MousePosition
    {
        get
        {
            return _mousePosition;
        }
    }

    /// <summary>How far the pointer moved this frame.</summary>
    public Vector2 MouseDelta
    {
        get
        {
            return _mouseDelta;
        }
    }

    /// <summary>How far the wheel turned this frame, in notches.</summary>
    public float ScrollDelta
    {
        get
        {
            return _scrollDelta;
        }
    }

    /// <summary>Everything the devices did this frame, in order, a held key's repeats and typed characters among it.</summary>
    public ReadOnlySpan<InputEvent> FrameEvents
    {
        get
        {
            return Events.GetTaken(_frameEventCount);
        }
    }

    /// <summary>The gamepads plugged in, in the order they came.</summary>
    public ReadOnlySpan<GamepadInfo> Gamepads
    {
        get
        {
            return new ReadOnlySpan<GamepadInfo>(_connected, 0, _connectedCount);
        }
    }

    /// <summary>The character the player's keyboard prints on the key; empty for a key without one, and where no window told the layout.</summary>
    public string GetKeyName(Key key)
    {
        return Events.GetKeyName(key);
    }

    /// <summary>Goes up whenever a key's name changes, as the player switches the keyboard's layout.</summary>
    public int KeyNamesVersion
    {
        get
        {
            return Events.KeyNamesVersion;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsDown(Key key)
    {
        int code = (int)key;
        return (_keysDown[code >> 6] & (1UL << code)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool WasPressed(Key key)
    {
        int code = (int)key;
        return (_keysPressed[code >> 6] & (1UL << code)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool WasReleased(Key key)
    {
        int code = (int)key;
        return (_keysReleased[code >> 6] & (1UL << code)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsDown(MouseButton button)
    {
        return (_buttonsDown & (1 << (int)button)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool WasPressed(MouseButton button)
    {
        return (_buttonsPressed & (1 << (int)button)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool WasReleased(MouseButton button)
    {
        return (_buttonsReleased & (1 << (int)button)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsDown(GamepadButton button, int gamepad = 0)
    {
        if ((uint)gamepad >= InputEvents.MaxGamepads)
        {
            return false;
        }

        return (_gamepads[gamepad].Down & (1 << (int)button)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool WasPressed(GamepadButton button, int gamepad = 0)
    {
        if ((uint)gamepad >= InputEvents.MaxGamepads)
        {
            return false;
        }

        return (_gamepads[gamepad].Pressed & (1 << (int)button)) != 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool WasReleased(GamepadButton button, int gamepad = 0)
    {
        if ((uint)gamepad >= InputEvents.MaxGamepads)
        {
            return false;
        }

        return (_gamepads[gamepad].Released & (1 << (int)button)) != 0;
    }

    private static float HoldDeadZone(float value, float was)
    {
        if (!float.IsFinite(value))
        {
            return was;
        }

        return Math.Clamp(value, 0, MaxDeadZone);
    }

    /// <summary>
    /// Both axes of a stick, each from -1 to 1 with down and right positive, through one round dead zone: nothing while the stick is
    /// nearer its middle than <see cref="GamepadDeadZone"/>, and past it the distance spread over the whole range and held at 1, the
    /// direction as the stick gives it. So a full push reads 1 whichever way, and no direction bends toward an axis.
    /// </summary>
    public Vector2 GetStick(GamepadStick stick, int gamepad = 0)
    {
        if ((uint)gamepad >= InputEvents.MaxGamepads)
        {
            return Vector2.Zero;
        }

        int first = (int)stick * 2;
        ref GamepadState state = ref _gamepads[gamepad];
        Vector2 raw = new Vector2(state.Axes[first], state.Axes[first + 1]);
        float length = raw.Length();
        float deadZone = _stickDeadZone;
        if (length <= deadZone)
        {
            return Vector2.Zero;
        }

        float spread = (length - deadZone) / (1 - deadZone);
        float held = MathF.Min(spread, 1);
        return raw * (held / length);
    }

    /// <summary>
    /// One axis alone: a trigger from 0 to 1 past <see cref="TriggerDeadZone"/>, or one axis of a stick from -1 to 1 past
    /// <see cref="GamepadDeadZone"/>; 0 inside the dead zone, and the rest spread over the whole range. Both axes of a stick are read
    /// with <see cref="GetStick"/>, as a dead zone cut on each axis bends directions toward the axes.
    /// </summary>
    public float GetAxis(GamepadAxis axis, int gamepad = 0)
    {
        if ((uint)gamepad >= InputEvents.MaxGamepads)
        {
            return 0;
        }

        float value = _gamepads[gamepad].Axes[(int)axis];
        float magnitude = MathF.Abs(value);
        float deadZone = _stickDeadZone;
        if (axis >= GamepadAxis.LeftTrigger)
        {
            deadZone = _triggerDeadZone;
        }

        if (magnitude <= deadZone)
        {
            return 0;
        }

        float spread = (magnitude - deadZone) / (1 - deadZone);
        float scaled = MathF.Min(spread, 1);
        if (value < 0)
        {
            return -scaled;
        }

        return scaled;
    }

    /// <summary>At the start of a frame: takes the events collected since the last and applies them in order.</summary>
    public void BeginFrame()
    {
        _thread.Assert();
        _frameEventCount = Events.Take();
        ReadOnlySpan<InputEvent> events = FrameEvents;
        for (int index = 0; index < events.Length; index++)
        {
            Apply(in events[index]);
        }
    }

    /// <summary>At the end of a frame: forgets this frame's events, presses, releases, movement and scrolling.</summary>
    public void EndFrame()
    {
        for (int index = 0; index < KeyWords; index++)
        {
            _keysPressed[index] = 0;
            _keysReleased[index] = 0;
        }

        _buttonsPressed = 0;
        _buttonsReleased = 0;
        for (int index = 0; index < InputEvents.MaxGamepads; index++)
        {
            ref GamepadState state = ref _gamepads[index];
            state.Pressed = 0;
            state.Released = 0;
        }

        _mouseDelta = Vector2.Zero;
        _scrollDelta = 0;
        _frameEventCount = 0;
    }

    /// <summary>Releases every key and button, for when the window loses focus and would miss their releases.</summary>
    public void ReleaseAll()
    {
        for (int index = 0; index < KeyWords; index++)
        {
            _keysReleased[index] |= _keysDown[index];
            _keysDown[index] = 0;
        }

        _buttonsReleased |= _buttonsDown;
        _buttonsDown = 0;
        for (int index = 0; index < InputEvents.MaxGamepads; index++)
        {
            LetGo(ref _gamepads[index]);
        }
    }

    private static void LetGo(ref GamepadState state)
    {
        state.Released |= state.Down;
        state.Down = 0;
        for (int axis = 0; axis < 6; axis++)
        {
            state.Axes[axis] = 0;
        }
    }

    private void Apply(in InputEvent item)
    {
        switch (item.Type)
        {
            case InputEventType.KeyDown:
                PressKey(item.Code);
                break;
            case InputEventType.KeyUp:
                ReleaseKey(item.Code);
                break;
            case InputEventType.ButtonDown:
                PressButton(item.Code);
                break;
            case InputEventType.ButtonUp:
                ReleaseButton(item.Code);
                break;
            case InputEventType.MouseMoved:
                MoveMouse(item.X, item.Y);
                break;
            case InputEventType.Scrolled:
                _scrollDelta += item.X;
                break;
            case InputEventType.FocusLost:
                ReleaseAll();
                _mouseKnown = false;
                break;
            case InputEventType.GamepadConnected:
                Connect(item.Device);
                break;
            case InputEventType.GamepadDisconnected:
                Disconnect(item.Device);
                break;
            case InputEventType.GamepadButtonDown:
                PressGamepadButton(item.Device, item.Code);
                break;
            case InputEventType.GamepadButtonUp:
                ReleaseGamepadButton(item.Device, item.Code);
                break;
            case InputEventType.GamepadAxisMoved:
                MoveAxis(item.Device, item.Code, item.X);
                break;
        }
    }

    // A key held down repeats; only its first down is a press.
    private void PressKey(int code)
    {
        if (code >= MaxKeys)
        {
            return;
        }

        ulong bit = 1UL << code;
        ref ulong down = ref _keysDown[code >> 6];
        if ((down & bit) == 0)
        {
            down |= bit;
            _keysPressed[code >> 6] |= bit;
        }
    }

    private void ReleaseKey(int code)
    {
        if (code >= MaxKeys)
        {
            return;
        }

        ulong bit = 1UL << code;
        ref ulong down = ref _keysDown[code >> 6];
        if ((down & bit) != 0)
        {
            down &= ~bit;
            _keysReleased[code >> 6] |= bit;
        }
    }

    private void PressButton(int code)
    {
        int bit = 1 << (code & 31);
        if ((_buttonsDown & bit) == 0)
        {
            _buttonsDown |= bit;
            _buttonsPressed |= bit;
        }
    }

    private void ReleaseButton(int code)
    {
        int bit = 1 << (code & 31);
        if ((_buttonsDown & bit) != 0)
        {
            _buttonsDown &= ~bit;
            _buttonsReleased |= bit;
        }
    }

    private void MoveMouse(float x, float y)
    {
        Vector2 position = new Vector2(x, y);
        if (_mouseKnown)
        {
            _mouseDelta += position - _mousePosition;
        }

        _mouseKnown = true;
        _mousePosition = position;
    }

    private void PressGamepadButton(int gamepad, int code)
    {
        if (gamepad >= InputEvents.MaxGamepads)
        {
            return;
        }

        ref GamepadState state = ref _gamepads[gamepad];
        int bit = 1 << (code & 31);
        if ((state.Down & bit) == 0)
        {
            state.Down |= bit;
            state.Pressed |= bit;
        }
    }

    private void ReleaseGamepadButton(int gamepad, int code)
    {
        if (gamepad >= InputEvents.MaxGamepads)
        {
            return;
        }

        ref GamepadState state = ref _gamepads[gamepad];
        int bit = 1 << (code & 31);
        if ((state.Down & bit) != 0)
        {
            state.Down &= ~bit;
            state.Released |= bit;
        }
    }

    private void MoveAxis(int gamepad, int axis, float value)
    {
        if (gamepad >= InputEvents.MaxGamepads || axis >= 6)
        {
            return;
        }

        _gamepads[gamepad].Axes[axis] = value;
    }

    private void Connect(int gamepad)
    {
        if (gamepad >= InputEvents.MaxGamepads)
        {
            return;
        }

        GamepadInfo info = Events.GetGamepad(gamepad);
        int found = Find(gamepad);
        if (found >= 0)
        {
            _connected[found] = info;
        }
        else
        {
            _connected[_connectedCount] = info;
            _connectedCount++;
        }

        if (_log.IsOn(LogLevel.Information))
        {
            Span<char> buffer = stackalloc char[128];
            LogText text = new LogText(buffer);
            text.Append("Gamepad ");
            text.Append(gamepad);
            text.Append(" connected: ");
            text.Append(info.Name);
            text.Append('.');
            _log.Write(LogLevel.Information, text.AsSpan());
        }
    }

    private void Disconnect(int gamepad)
    {
        if (gamepad >= InputEvents.MaxGamepads)
        {
            return;
        }

        LetGo(ref _gamepads[gamepad]);
        int found = Find(gamepad);
        if (found < 0)
        {
            return;
        }

        for (int index = found + 1; index < _connectedCount; index++)
        {
            _connected[index - 1] = _connected[index];
        }

        _connectedCount--;
        _connected[_connectedCount] = default;
        if (_log.IsOn(LogLevel.Information))
        {
            Span<char> buffer = stackalloc char[64];
            LogText text = new LogText(buffer);
            text.Append("Gamepad ");
            text.Append(gamepad);
            text.Append(" disconnected.");
            _log.Write(LogLevel.Information, text.AsSpan());
        }
    }

    private int Find(int gamepad)
    {
        for (int index = 0; index < _connectedCount; index++)
        {
            if (_connected[index].Index == gamepad)
            {
                return index;
            }
        }

        return -1;
    }
}
