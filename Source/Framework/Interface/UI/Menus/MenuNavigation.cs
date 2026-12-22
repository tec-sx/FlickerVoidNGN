using System;
using System.Numerics;
using Straylight.Framework.Interface.Input;

namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>
/// Moves the focus through the views' controls with the menu actions, as a gamepad does: Navigate sends the gamepad's direction
/// keys, again and again while it is held, and Accept its accept key, which presses a button, checks a tab and flips a switch.
/// </summary>
internal sealed class MenuNavigation
{
    private const float DeadZone = 0.5f;
    private const float LeastInterval = 0.02f;

    private Noesis.Key _held = Noesis.Key.None;
    private float _repeatIn;
    private bool _accepting;
    private Noesis.Key _ignored = Noesis.Key.None;
    private bool _open;

    public void Send(Noesis.View view, ActionManager actions, MenuActions keys, float seconds)
    {
        Noesis.Key direction = Noesis.Key.None;
        if (!keys.Navigate.IsNone)
        {
            Vector2 value = actions.GetVector(keys.Navigate);
            direction = ToKey(value);
        }

        // A direction held as the first menu opened moves nothing until it changes.
        if (!_open)
        {
            _open = true;
            _ignored = direction;
        }

        if (direction != _ignored)
        {
            _ignored = Noesis.Key.None;
            SendDirection(view, direction, keys, seconds);
        }

        if (keys.Accept.IsNone)
        {
            return;
        }

        if (actions.WasPressed(keys.Accept))
        {
            view.KeyDown(Noesis.Key.GamepadAccept);
            _accepting = true;
        }

        if (_accepting && !actions.IsDown(keys.Accept))
        {
            view.KeyUp(Noesis.Key.GamepadAccept);
            _accepting = false;
        }
    }

    /// <summary>Lets go of what is held, as the last menu closes.</summary>
    public void Release(Noesis.View view)
    {
        _open = false;
        if (_held != Noesis.Key.None)
        {
            view.KeyUp(_held);
            _held = Noesis.Key.None;
        }

        if (_accepting)
        {
            view.KeyUp(Noesis.Key.GamepadAccept);
            _accepting = false;
        }
    }

    private static Noesis.Key ToKey(Vector2 value)
    {
        float across = MathF.Abs(value.X);
        float upward = MathF.Abs(value.Y);
        if (across < DeadZone && upward < DeadZone)
        {
            return Noesis.Key.None;
        }

        if (across > upward)
        {
            if (value.X > 0)
            {
                return Noesis.Key.GamepadRight;
            }

            return Noesis.Key.GamepadLeft;
        }

        if (value.Y > 0)
        {
            return Noesis.Key.GamepadUp;
        }

        return Noesis.Key.GamepadDown;
    }

    private void SendDirection(Noesis.View view, Noesis.Key direction, MenuActions keys, float seconds)
    {
        if (direction != _held)
        {
            if (_held != Noesis.Key.None)
            {
                view.KeyUp(_held);
            }

            _held = direction;
            if (direction != Noesis.Key.None)
            {
                view.KeyDown(direction);
                _repeatIn = keys.RepeatDelay;
            }

            return;
        }

        if (direction == Noesis.Key.None)
        {
            return;
        }

        _repeatIn -= seconds;
        if (_repeatIn <= 0)
        {
            view.KeyDown(direction);
            float interval = MathF.Max(keys.RepeatInterval, LeastInterval);
            _repeatIn += interval;
            if (_repeatIn <= 0)
            {
                // A long frame leaves no debt of moves.
                _repeatIn = interval;
            }
        }
    }
}
