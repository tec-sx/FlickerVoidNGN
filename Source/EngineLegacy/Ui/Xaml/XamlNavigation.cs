using System.Numerics;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Platform.Input;

namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>
/// Moves the focus through a view's controls with two of the game's input actions, as a gamepad does: a direction action (a vector,
/// such as W A S D and the arrows, up positive) sends Noesis its gamepad direction keys, again and again while it is held, and an
/// accept action its accept key, which presses a button, checks a tab and flips a switch. It acts only while the game holds one of
/// its <see cref="Contexts"/>, such as a menu's, so the same keys move the player in the world.
/// </summary>
public sealed class XamlNavigation
{
    private const float DeadZone = 0.5f;

    private readonly InputActions _actions;
    private readonly Tag _navigate;
    private readonly Tag _accept;
    private Noesis.Key? _held;
    private float _repeatIn;
    private bool _accepting;

    public XamlNavigation(InputActions actions, Tag navigate, Tag accept)
    {
        _actions = actions;
        _navigate = navigate;
        _accept = accept;
    }

    /// <summary>The input contexts the actions move the focus in; in any other, as in the world, they leave it alone.</summary>
    public List<Tag> Contexts { get; } = [];

    /// <summary>How long a direction is held before the focus moves again, in seconds.</summary>
    public float RepeatDelay { get; set; } = 0.4f;

    /// <summary>The time between moves while a direction stays held, in seconds.</summary>
    public float RepeatInterval { get; set; } = 0.1f;

    internal void Send(Noesis.View view, float deltaSeconds)
    {
        bool active = Contexts.Contains(_actions.Context);
        Noesis.Key? direction = null;
        if (active)
        {
            Vector2 value = _actions.GetValue(_navigate);
            direction = ToKey(value);
        }

        SendDirection(view, direction, deltaSeconds);
        bool accepting = active && _actions.IsDown(_accept);
        if (accepting && !_accepting)
        {
            view.KeyDown(Noesis.Key.GamepadAccept);
        }

        if (!accepting && _accepting)
        {
            view.KeyUp(Noesis.Key.GamepadAccept);
        }

        _accepting = accepting;
    }

    private static Noesis.Key? ToKey(Vector2 value)
    {
        if (MathF.Abs(value.X) < DeadZone && MathF.Abs(value.Y) < DeadZone)
        {
            return null;
        }

        if (MathF.Abs(value.X) > MathF.Abs(value.Y))
        {
            return value.X > 0 ? Noesis.Key.GamepadRight : Noesis.Key.GamepadLeft;
        }

        return value.Y > 0 ? Noesis.Key.GamepadUp : Noesis.Key.GamepadDown;
    }

    private void SendDirection(Noesis.View view, Noesis.Key? direction, float deltaSeconds)
    {
        if (direction != _held)
        {
            if (_held is { } released)
            {
                view.KeyUp(released);
            }

            _held = direction;
            if (direction is { } pressed)
            {
                view.KeyDown(pressed);
                _repeatIn = RepeatDelay;
            }

            return;
        }

        if (direction is not { } repeated)
        {
            return;
        }

        _repeatIn -= deltaSeconds;
        if (_repeatIn <= 0)
        {
            view.KeyDown(repeated);
            _repeatIn += RepeatInterval;
        }
    }
}
