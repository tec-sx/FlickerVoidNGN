using System;
using System.Numerics;

using Microsoft.Extensions.Logging;

using Straylight.Engine;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;

namespace Straylight.Samples.InputBoard;

/// <summary>
/// Draws what the devices do as lit rectangles: a keyboard whose keys light while held, the pointer and its buttons, the wheel,
/// the first gamepad's sticks, triggers and buttons, and this frame's time as a bar. Escape quits, F11 switches the window between
/// windowed and borderless, F10 turns v-sync on and off.
/// </summary>
public sealed class InputBoard
{
    private static readonly Vector4 Background = new Vector4(0.012f, 0.008f, 0.006f, 1);
    private static readonly Vector4 Unlit = new Vector4(0.06f, 0.04f, 0.028f, 1);
    private static readonly Vector4 Lit = new Vector4(1.0f, 0.42f, 0.08f, 1);
    private static readonly Vector4 Pressed = new Vector4(1.0f, 0.85f, 0.55f, 1);
    private static readonly Vector4 Teal = new Vector4(0.05f, 0.45f, 0.42f, 1);
    private static readonly Vector4 White = new Vector4(0.9f, 0.85f, 0.78f, 1);

    private const float FrameBarMilliseconds = 33.3f;

    private readonly EngineCore _engine;
    private readonly InputManager _input;
    private readonly GraphicsManager _graphics;
    private readonly LogCategory _log;
    private readonly ColorTarget[] _targets = new ColorTarget[1];
    private CommandList? _commands;
    private int _width;
    private int _height;
    private float _scroll;
    private bool _borderless;
    private int _framesThisSecond;
    private double _secondStarted;

    public InputBoard(EngineCore engine)
    {
        _engine = engine;
        _input = engine.Input!;
        _graphics = engine.Graphics!;
        _log = engine.Log.Category("InputBoard");
    }

    /// <summary>Reads the frame's input for the board's own keys and the wheel.</summary>
    public void Update()
    {
        if (_input.WasPressed(Key.Escape))
        {
            _engine.RequestExit();
        }

        if (_input.WasPressed(Key.F11))
        {
            _borderless = !_borderless;
            if (_borderless)
            {
                _engine.Configuration.Execute("window.Mode Borderless");
            }
            else
            {
                _engine.Configuration.Execute("window.Mode Windowed");
            }
        }

        if (_input.WasPressed(Key.F10) && _graphics.Swapchain != null)
        {
            _graphics.Swapchain.VSync = !_graphics.Swapchain.VSync;
        }

        _scroll = Math.Clamp(_scroll + _input.ScrollDelta * 0.05f, 0, 1);
        CountFrame();
    }

    /// <summary>Records and shows the frame; draws nothing while the window is minimized or when there is nowhere to show it.</summary>
    public void Draw()
    {
        CommandList? commands = _graphics.BeginFrame(out GpuTexture? target);
        if (commands == null)
        {
            return;
        }

        if (target != null)
        {
            _commands = commands;
            _width = target.Description.Width;
            _height = target.Description.Height;
            commands.Barrier(target, ResourceState.RenderTarget);
            _targets[0] = new ColorTarget(target, LoadAction.Clear, Background);
            commands.BeginRendering(_targets);
            DrawBoard();
            commands.EndRendering();
            _commands = null;
        }

        _graphics.EndFrame();
    }

    private void DrawBoard()
    {
        // The board fills the window's width with a margin, the keyboard above, the pointer and the gamepad below.
        float unit = Math.Min(_width / (KeyboardLayout.Columns + 1), _height / (KeyboardLayout.Rows + 6));
        float left = (_width - unit * KeyboardLayout.Columns) * 0.5f;
        float top = unit * 0.5f;
        DrawKeys(left, top, unit);
        float lower = top + unit * (KeyboardLayout.Rows + 0.5f);
        DrawMouse(left, lower, unit);
        DrawGamepad(left + unit * 7, lower, unit);
        DrawFrameTime(unit);
        DrawPointer(unit);
    }

    private void DrawKeys(float left, float top, float unit)
    {
        float gap = unit * 0.08f;
        BoardKey[] keys = KeyboardLayout.Keys;
        for (int index = 0; index < keys.Length; index++)
        {
            ref readonly BoardKey key = ref keys[index];
            Vector4 color = Unlit;
            if (_input.WasPressed(key.Key))
            {
                color = Pressed;
            }
            else if (_input.IsDown(key.Key))
            {
                color = Lit;
            }

            Fill(left + key.X * unit + gap, top + key.Y * unit + gap, key.Width * unit - gap * 2, unit - gap * 2, color);
        }
    }

    private void DrawMouse(float left, float top, float unit)
    {
        float width = unit * 3;
        float height = unit * 4.5f;
        Fill(left, top, width, height, Unlit);
        float button = width / 3;
        DrawButton(MouseButton.Left, left, top, button, unit * 1.5f, Lit);
        DrawButton(MouseButton.Middle, left + button, top, button, unit * 1.5f, White);
        DrawButton(MouseButton.Right, left + button * 2, top, button, unit * 1.5f, Teal);

        // The wheel's travel, filled as it turns.
        float wheelHeight = unit * 2.5f;
        float wheelTop = top + unit * 1.8f;
        Fill(left + button + unit * 0.3f, wheelTop, button - unit * 0.6f, wheelHeight, Background);
        float filled = wheelHeight * _scroll;
        Fill(left + button + unit * 0.3f, wheelTop + wheelHeight - filled, button - unit * 0.6f, filled, White);
        DrawButton(MouseButton.Back, left - unit * 0.6f, top + unit * 2, unit * 0.5f, unit * 0.8f, Lit);
        DrawButton(MouseButton.Forward, left - unit * 0.6f, top + unit * 3, unit * 0.5f, unit * 0.8f, Lit);
    }

    private void DrawButton(MouseButton button, float x, float y, float width, float height, Vector4 lit)
    {
        float gap = height * 0.06f;
        Vector4 color = Background;
        if (_input.IsDown(button))
        {
            color = lit;
        }

        Fill(x + gap, y + gap, width - gap * 2, height - gap * 2, color);
    }

    private void DrawGamepad(float left, float top, float unit)
    {
        if (_input.Gamepads.Length == 0)
        {
            Fill(left, top + unit * 2, unit * 11, unit * 0.1f, Unlit);
            return;
        }

        DrawStick(GamepadAxis.LeftX, GamepadAxis.LeftY, GamepadButton.LeftStick, left, top, unit * 3);
        DrawStick(GamepadAxis.RightX, GamepadAxis.RightY, GamepadButton.RightStick, left + unit * 8, top, unit * 3);
        DrawTrigger(GamepadAxis.LeftTrigger, GamepadButton.LeftShoulder, left + unit * 3.5f, top, unit);
        DrawTrigger(GamepadAxis.RightTrigger, GamepadButton.RightShoulder, left + unit * 6.5f, top, unit);

        // The face buttons as a diamond, the pad's as another, and back, guide and start between them.
        float faceX = left + unit * 9;
        float faceY = top + unit * 3.4f;
        DrawPadButton(GamepadButton.North, faceX, faceY, unit, Lit);
        DrawPadButton(GamepadButton.West, faceX - unit, faceY + unit * 0.5f, unit, Teal);
        DrawPadButton(GamepadButton.East, faceX + unit, faceY + unit * 0.5f, unit, White);
        DrawPadButton(GamepadButton.South, faceX, faceY + unit, unit, Pressed);
        float padX = left + unit;
        DrawPadButton(GamepadButton.DPadUp, padX, faceY, unit, Lit);
        DrawPadButton(GamepadButton.DPadLeft, padX - unit, faceY + unit * 0.5f, unit, Lit);
        DrawPadButton(GamepadButton.DPadRight, padX + unit, faceY + unit * 0.5f, unit, Lit);
        DrawPadButton(GamepadButton.DPadDown, padX, faceY + unit, unit, Lit);
        DrawPadButton(GamepadButton.Back, left + unit * 4, faceY + unit * 0.5f, unit, White);
        DrawPadButton(GamepadButton.Guide, left + unit * 5, faceY + unit * 0.5f, unit, Pressed);
        DrawPadButton(GamepadButton.Start, left + unit * 6, faceY + unit * 0.5f, unit, White);
    }

    private void DrawStick(GamepadAxis horizontal, GamepadAxis vertical, GamepadButton click, float left, float top, float size)
    {
        Vector4 field = Unlit;
        if (_input.IsDown(click))
        {
            field = Teal;
        }

        Fill(left, top, size, size, field);
        float x = _input.GetAxis(horizontal);
        float y = _input.GetAxis(vertical);
        float dot = size * 0.16f;
        float centerX = left + size * 0.5f + x * (size - dot) * 0.5f;
        float centerY = top + size * 0.5f + y * (size - dot) * 0.5f;
        Fill(centerX - dot * 0.5f, centerY - dot * 0.5f, dot, dot, Lit);
    }

    private void DrawTrigger(GamepadAxis trigger, GamepadButton shoulder, float left, float top, float unit)
    {
        Vector4 shoulderColor = Unlit;
        if (_input.IsDown(shoulder))
        {
            shoulderColor = Lit;
        }

        Fill(left, top, unit, unit * 0.5f, shoulderColor);
        float height = unit * 2.4f;
        Fill(left + unit * 0.25f, top + unit * 0.6f, unit * 0.5f, height, Unlit);
        float filled = height * _input.GetAxis(trigger);
        Fill(left + unit * 0.25f, top + unit * 0.6f + height - filled, unit * 0.5f, filled, Lit);
    }

    private void DrawPadButton(GamepadButton button, float x, float y, float unit, Vector4 lit)
    {
        Vector4 color = Unlit;
        if (_input.IsDown(button))
        {
            color = lit;
        }

        float size = unit * 0.8f;
        Fill(x + (unit - size) * 0.5f, y + (unit - size) * 0.5f, size, size, color);
    }

    private void DrawFrameTime(float unit)
    {
        float milliseconds = _engine.Time.ElapsedSeconds * 1000;
        float height = unit * 0.2f;
        float top = _height - height * 2;
        float full = _width - unit;
        Fill(unit * 0.5f, top, full, height, Unlit);
        Fill(unit * 0.5f, top, full * Math.Min(milliseconds / FrameBarMilliseconds, 1), height, Teal);
        float sixty = unit * 0.5f + full * (16.67f / FrameBarMilliseconds);
        Fill(sixty, top - height * 0.5f, 2, height * 2, White);
    }

    private void DrawPointer(float unit)
    {
        Vector2 pointer = _input.MousePosition;
        float size = unit * 0.3f;
        Vector4 color = White;
        if (_input.IsDown(MouseButton.Left))
        {
            color = Lit;
        }
        else if (_input.IsDown(MouseButton.Right))
        {
            color = Teal;
        }

        Fill(pointer.X - size * 0.5f, pointer.Y - size * 0.5f, size, size, color);
    }

    /// <summary>Clears a rectangle of the back buffer, cut to the back buffer's edges.</summary>
    private void Fill(float x, float y, float width, float height, Vector4 color)
    {
        int left = Math.Max((int)x, 0);
        int top = Math.Max((int)y, 0);
        int right = Math.Min((int)(x + width), _width);
        int bottom = Math.Min((int)(y + height), _height);
        if (right <= left || bottom <= top)
        {
            return;
        }

        _commands!.ClearColor(left, top, right - left, bottom - top, color);
    }

    /// <summary>Logs the frames of each second and their mean time.</summary>
    private void CountFrame()
    {
        _framesThisSecond++;
        double now = _engine.Time.Total.TotalSeconds;
        double length = now - _secondStarted;
        if (length < 1)
        {
            return;
        }

        if (_log.IsOn(LogLevel.Information))
        {
            Span<char> buffer = stackalloc char[96];
            LogText text = new LogText(buffer);
            text.Append(_framesThisSecond);
            text.Append(" frames a second, ");
            text.Append(length * 1000 / _framesThisSecond);
            text.Append(" ms a frame");
            _log.Write(LogLevel.Information, text.AsSpan());
        }

        _framesThisSecond = 0;
        _secondStarted = now;
    }
}
