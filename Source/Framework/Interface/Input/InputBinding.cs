using System;
using System.Numerics;
using Straylight.Engine.Managers.Input;

namespace Straylight.Framework.Interface.Input;

/// <summary>
/// What drives an action, in sixteen bytes: a key, a mouse button or a gamepad's button adds <see cref="Value"/> while it is down, so
/// W, A, S and D make a move; an axis and a stick add where they stand, scaled by it, and the mouse and its wheel what they moved.
/// The value of a key or button is also its way, which the player's bindings name to change it.
/// </summary>
public readonly struct InputBinding : IEquatable<InputBinding>
{
    /// <summary>How far an axis or a stick goes before it counts as down, unless its binding says: half its way.</summary>
    public const float HalfTravel = 0.5f;

    public static readonly InputBinding None;

    public readonly BindingKindType Kind;

    /// <summary>The key, the button, the axis or the stick, by the Engine's number.</summary>
    public readonly byte Code;
    public readonly Vector2 Value;

    /// <summary>How far an axis or a stick goes, from 0 to 1, before it counts as down.</summary>
    public readonly float Travel;

    public InputBinding(BindingKindType kind, int code, Vector2 value)
        : this(kind, code, value, HalfTravel)
    {
    }

    public InputBinding(BindingKindType kind, int code, Vector2 value, float travel)
    {
        Kind = kind;
        Code = (byte)code;
        Value = value;
        Travel = travel;
    }

    public bool IsNone
    {
        get
        {
            return Kind == BindingKindType.None;
        }
    }

    /// <summary>The gamepad for its buttons, axes and sticks; the keyboard for keys and the mouse.</summary>
    public InputDeviceType Device
    {
        get
        {
            if (Kind >= BindingKindType.GamepadButton)
            {
                return InputDeviceType.Gamepad;
            }

            return InputDeviceType.Keyboard;
        }
    }

    /// <summary>A key or a button, or an axis past its travel: what can be pressed, bound by the player and clash with another.</summary>
    public bool IsPressable
    {
        get
        {
            return Kind == BindingKindType.Key || Kind == BindingKindType.MouseButton || Kind == BindingKindType.GamepadButton || Kind == BindingKindType.GamepadAxis;
        }
    }

    public static InputBinding OfKey(Key key)
    {
        return new InputBinding(BindingKindType.Key, (int)key, Vector2.UnitX);
    }

    public static InputBinding OfKey(Key key, Vector2 value)
    {
        return new InputBinding(BindingKindType.Key, (int)key, value);
    }

    public static InputBinding OfMouseButton(MouseButton button)
    {
        return new InputBinding(BindingKindType.MouseButton, (int)button, Vector2.UnitX);
    }

    public static InputBinding OfMouseButton(MouseButton button, Vector2 value)
    {
        return new InputBinding(BindingKindType.MouseButton, (int)button, value);
    }

    /// <summary>The mouse's movement in pixels this frame, across and down, times the scale.</summary>
    public static InputBinding OfMouseMovement(Vector2 scale)
    {
        return new InputBinding(BindingKindType.MouseMovement, 0, scale);
    }

    /// <summary>The wheel's notches this frame times the scale.</summary>
    public static InputBinding OfScroll(Vector2 scale)
    {
        return new InputBinding(BindingKindType.Scroll, 0, scale);
    }

    public static InputBinding OfGamepadButton(GamepadButton button)
    {
        return new InputBinding(BindingKindType.GamepadButton, (int)button, Vector2.UnitX);
    }

    public static InputBinding OfGamepadButton(GamepadButton button, Vector2 value)
    {
        return new InputBinding(BindingKindType.GamepadButton, (int)button, value);
    }

    /// <summary>An axis times the value; down past its travel the positive way, as a trigger pulled.</summary>
    public static InputBinding OfGamepadAxis(GamepadAxis axis, Vector2 value)
    {
        return new InputBinding(BindingKindType.GamepadAxis, (int)axis, value);
    }

    /// <summary>A stick as a way across and up (pushed away reads up, as W does), times the scale; down past its travel.</summary>
    public static InputBinding OfGamepadStick(GamepadStickType stick, Vector2 scale)
    {
        return new InputBinding(BindingKindType.GamepadStick, (int)stick, scale);
    }

    /// <summary>What a file leaves out: one across for what is pressed or turned, the movement as it is for the mouse and the sticks.</summary>
    public static Vector2 GetDefaultValue(BindingKindType kind)
    {
        if (kind == BindingKindType.MouseMovement || kind == BindingKindType.GamepadStick)
        {
            return Vector2.One;
        }

        return Vector2.UnitX;
    }

    /// <summary>Whether both are the same key, button or axis; the mouse's movement, its wheel and the sticks never are.</summary>
    public bool SharesInput(in InputBinding other)
    {
        return IsPressable && Kind == other.Kind && Code == other.Code;
    }

    public bool Equals(InputBinding other)
    {
        return Kind == other.Kind && Code == other.Code && Value == other.Value && Travel == other.Travel;
    }

    public override bool Equals(object? obj)
    {
        return obj is InputBinding && Equals((InputBinding)obj);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine((int)Kind, (int)Code, Value);
    }

    public static bool operator ==(InputBinding left, InputBinding right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(InputBinding left, InputBinding right)
    {
        return !left.Equals(right);
    }
}
