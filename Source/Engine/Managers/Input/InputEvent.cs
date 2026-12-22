using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Input;

/// <summary>One thing a device did, in sixteen bytes of plain data: what kind, which gamepad, which key, button, axis or character, and two numbers.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct InputEvent
{
    public InputEventType Type;

    /// <summary>Which gamepad, from 0.</summary>
    public byte Device;

    /// <summary>The key, the button, the axis or the typed character.</summary>
    public int Code;

    /// <summary>The pointer's place across, a press's clicks, the scroll amount or the axis value.</summary>
    public float X;

    /// <summary>The pointer's place down.</summary>
    public float Y;

    public InputEvent(InputEventType type, int device, int code, float x, float y)
    {
        Type = type;
        Device = (byte)device;
        Code = code;
        X = x;
        Y = y;
    }

    /// <summary>The key went down, or is still down and repeats: the system sends a held key again and again.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent KeyDown(Key key)
    {
        return new InputEvent(InputEventType.KeyDown, 0, (int)key, 0, 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent KeyUp(Key key)
    {
        return new InputEvent(InputEventType.KeyUp, 0, (int)key, 0, 0);
    }

    /// <summary>The button went down, the second press of a double click with 2 clicks.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent ButtonDown(MouseButton button, int clicks = 1)
    {
        return new InputEvent(InputEventType.ButtonDown, 0, (int)button, clicks, 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent ButtonUp(MouseButton button)
    {
        return new InputEvent(InputEventType.ButtonUp, 0, (int)button, 0, 0);
    }

    /// <summary>The pointer is now here, in pixels from the window's top left.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent MouseMoved(float x, float y)
    {
        return new InputEvent(InputEventType.MouseMoved, 0, 0, x, y);
    }

    /// <summary>The wheel turned, in notches; away from the player is positive.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent Scrolled(float amount)
    {
        return new InputEvent(InputEventType.Scrolled, 0, 0, amount, 0);
    }

    /// <summary>A whole character by its Unicode number, so one past the first 65,536, such as an emoji, is one event.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent TextTyped(int character)
    {
        return new InputEvent(InputEventType.TextTyped, 0, character, 0, 0);
    }

    /// <summary>The window lost the keyboard, so it will miss the releases of what is held.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent FocusLost()
    {
        return new InputEvent(InputEventType.FocusLost, 0, 0, 0, 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent GamepadDisconnected(int gamepad)
    {
        return new InputEvent(InputEventType.GamepadDisconnected, gamepad, 0, 0, 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent GamepadButtonDown(int gamepad, GamepadButton button)
    {
        return new InputEvent(InputEventType.GamepadButtonDown, gamepad, (int)button, 0, 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent GamepadButtonUp(int gamepad, GamepadButton button)
    {
        return new InputEvent(InputEventType.GamepadButtonUp, gamepad, (int)button, 0, 0);
    }

    /// <summary>A stick or trigger is now at this value: sticks from -1 to 1, triggers from 0 to 1.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static InputEvent GamepadAxisMoved(int gamepad, GamepadAxis axis, float value)
    {
        return new InputEvent(InputEventType.GamepadAxisMoved, gamepad, (int)axis, value, 0);
    }
}
