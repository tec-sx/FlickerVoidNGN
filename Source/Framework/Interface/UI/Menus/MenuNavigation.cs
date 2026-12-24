using System;
using System.Numerics;
using Straylight.Framework.Elements;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Input;

namespace Straylight.Framework.UI.Menus;

/// <summary>Moves the focus through the views with the menu actions, again and again while a direction is held, and runs what is in focus.</summary>
internal sealed class MenuNavigation
{
    private const float DeadZone = 0.5f;
    private const float LeastInterval = 0.02f;
    private const FocusDirectionType Nowhere = (FocusDirectionType)byte.MaxValue;

    private FocusDirectionType _held = Nowhere;
    private float _repeatIn;
    private bool _isOpen;

    public void Read(ViewScreen screen, ActionManager actions, MenuActions keys, float seconds)
    {
        FocusDirectionType direction = Nowhere;
        if (!keys.Navigate.IsNone)
        {
            Vector2 value = actions.GetVector(keys.Navigate);
            direction = Find(value);
        }

        // What was held or pressed as the first menu opened was not for it: a direction moves nothing until it changes.
        if (!_isOpen)
        {
            _isOpen = true;
            _held = direction;
            _repeatIn = float.PositiveInfinity;
            return;
        }

        if (direction != _held)
        {
            _held = direction;
            _repeatIn = keys.RepeatDelay;
            if (direction != Nowhere)
            {
                screen.Step(direction);
            }
        }
        else if (direction != Nowhere)
        {
            _repeatIn -= seconds;
            if (_repeatIn <= 0)
            {
                // A long frame leaves no debt of moves.
                _repeatIn = MathF.Max(keys.RepeatInterval, LeastInterval);
                screen.Step(direction);
            }
        }

        if (!keys.Accept.IsNone && actions.WasPressed(keys.Accept))
        {
            screen.Accept();
        }
    }

    /// <summary>The last menu closed.</summary>
    public void End()
    {
        _isOpen = false;
    }

    private static FocusDirectionType Find(Vector2 value)
    {
        float across = MathF.Abs(value.X);
        float upward = MathF.Abs(value.Y);
        if (across < DeadZone && upward < DeadZone)
        {
            return Nowhere;
        }

        if (across > upward)
        {
            if (value.X > 0)
            {
                return FocusDirectionType.Right;
            }

            return FocusDirectionType.Left;
        }

        if (value.Y > 0)
        {
            return FocusDirectionType.Up;
        }

        return FocusDirectionType.Down;
    }
}
