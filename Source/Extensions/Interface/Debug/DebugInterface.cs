using System;
using System.Collections.Generic;
using System.Numerics;
using Hexa.NET.ImGui;
using Straylight.Engine.Input;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Debug;

/// <summary>
/// The debug page: a Dear ImGui context of its own, a bar of menus listing the windows, the windows open, and the frame's rate. F1
/// shows and hides it. While shown it is handed the frame's keys and mouse, and says whether it wants them, so the game reads none
/// it took; hidden, it builds nothing and wants nothing. On a screen higher than 1080 pixels it is larger by as much, by quarters.
/// </summary>
public sealed unsafe class DebugInterface : IDisposable
{
    public const Key ToggleKey = Key.F1;

    /// <summary>How many frames the frame rate is averaged over.</summary>
    private const int AveragedFrames = 60;

    /// <summary>The height of a screen it is drawn at its own size on, in pixels.</summary>
    private const float PlainHeight = 1080;

    private readonly ImGuiContextPtr _context;
    private readonly List<DebugWindow> _windows = new List<DebugWindow>();
    private readonly DebugText _summary = new DebugText();
    private readonly List<string> _menus = new List<string>();
    private readonly float[] _frames = new float[AveragedFrames];
    private readonly ImGuiStyle _plainStyle;
    private ImDrawDataPtr _drawData;
    private float _scale = 1;
    private bool _hasDrawData;
    private int _frameCount;
    private int _nextFrame;
    private bool _disposed;

    public DebugInterface()
    {
        ImGuiContextPtr previous = ImGui.GetCurrentContext();
        _context = ImGui.CreateContext();
        ImGui.SetCurrentContext(_context);
        ImGuiIOPtr io = ImGui.GetIO();
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset | ImGuiBackendFlags.RendererHasTextures;
        io.IniFilename = null;
        ImGui.StyleColorsDark();
        ImGuiStylePtr style = ImGui.GetStyle();
        _plainStyle = *style.Handle;
        ImGui.SetCurrentContext(previous);
    }

    public bool Visible;

    /// <summary>Whether the page wanted the mouse in its last frame: the pointer over one of its windows, or dragging one.</summary>
    public bool WantsMouse;

    /// <summary>Whether the page wanted the keys in its last frame: a text field of it in focus.</summary>
    public bool WantsKeyboard;

    public IReadOnlyList<DebugWindow> Windows
    {
        get
        {
            return _windows;
        }
    }

    /// <summary>Whether <see cref="DrawData"/> holds a frame to draw: the page was shown when it was last built.</summary>
    public bool HasDrawData
    {
        get
        {
            return _hasDrawData;
        }
    }

    /// <summary>What the page drew in its last frame, for the pass to draw.</summary>
    public ImDrawDataPtr DrawData
    {
        get
        {
            return _drawData;
        }
    }

    public float FrameMilliseconds
    {
        get
        {
            if (_frameCount == 0)
            {
                return 0;
            }

            float total = 0;
            for (int i = 0; i < _frameCount; i++)
            {
                total += _frames[i];
            }

            return total * 1000 / _frameCount;
        }
    }

    public float FramesPerSecond
    {
        get
        {
            float milliseconds = FrameMilliseconds;
            if (milliseconds <= 0)
            {
                return 0;
            }

            return 1000 / milliseconds;
        }
    }

    /// <summary>Lists a window under its menu, the menus in the order first named.</summary>
    public void Add(DebugWindow window)
    {
        _windows.Add(window);
        if (!_menus.Contains(window.Menu))
        {
            _menus.Add(window.Menu);
        }
    }

    public bool Remove(DebugWindow window)
    {
        return _windows.Remove(window);
    }

    /// <summary>
    /// Counts the frame, shows or hides the page on F1, and while shown builds its frame for a screen of the size given, from the
    /// devices' state of this frame (none for a page driven by hand).
    /// </summary>
    public void Update(float seconds, int width, int height, InputManager? input)
    {
        _frames[_nextFrame] = seconds;
        _nextFrame = (_nextFrame + 1) % AveragedFrames;
        _frameCount = Math.Min(_frameCount + 1, AveragedFrames);
        if (input is not null && input.WasPressed(ToggleKey))
        {
            Visible = !Visible;
        }

        bool isUrgent = false;
        for (int i = 0; i < _windows.Count; i++)
        {
            _windows[i].Update();
            isUrgent |= _windows[i].IsUrgent && _windows[i].IsOpen;
        }

        if ((!Visible && !isUrgent) || width <= 0 || height <= 0)
        {
            _hasDrawData = false;
            WantsMouse = false;
            WantsKeyboard = false;
            return;
        }

        ImGuiContextPtr previous = ImGui.GetCurrentContext();
        ImGui.SetCurrentContext(_context);
        ImGuiIOPtr io = ImGui.GetIO();
        io.DisplaySize = new Vector2(width, height);
        io.DeltaTime = MathF.Max(seconds, 1e-5f);
        if (input is not null)
        {
            Feed(io, input);
        }

        float scale = MathF.Max(MathF.Round(height * 4 / PlainHeight) / 4, 1);
        ImGuiCond sizing = ImGuiCond.FirstUseEver;
        if (scale != _scale)
        {
            Scale(scale);
            sizing = ImGuiCond.Always;
        }

        ImGui.NewFrame();
        if (Visible)
        {
            DrawBar();
        }

        bool takesMouse = DrawWindows(sizing);
        ImGui.Render();
        _drawData = ImGui.GetDrawData();
        _hasDrawData = true;
        WantsMouse = io.WantCaptureMouse || takesMouse;
        WantsKeyboard = io.WantTextInput;
        ImGui.SetCurrentContext(previous);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _hasDrawData = false;
        ImGui.DestroyContext(_context);
    }

    // In the order things happened, which ImGui spreads over the next frames where a field needs it.
    private static void Feed(ImGuiIOPtr io, InputManager input)
    {
        bool control = input.IsDown(Key.ControlLeft) || input.IsDown(Key.ControlRight);
        bool shift = input.IsDown(Key.ShiftLeft) || input.IsDown(Key.ShiftRight);
        bool alt = input.IsDown(Key.AltLeft) || input.IsDown(Key.AltRight);
        io.AddKeyEvent(ImGuiKey.ModCtrl, control);
        io.AddKeyEvent(ImGuiKey.ModShift, shift);
        io.AddKeyEvent(ImGuiKey.ModAlt, alt);
        ReadOnlySpan<InputEvent> events = input.FrameEvents;
        for (int i = 0; i < events.Length; i++)
        {
            ref readonly InputEvent item = ref events[i];
            switch (item.Type)
            {
                case InputEventType.KeyDown:
                case InputEventType.KeyUp:
                    int row = Array.IndexOf(DebugKeys.Keys, (Key)item.Code);
                    if (row >= 0)
                    {
                        io.AddKeyEvent(DebugKeys.ImGuiKeys[row], item.Type == InputEventType.KeyDown);
                    }

                    break;
                case InputEventType.ButtonDown:
                case InputEventType.ButtonUp:
                    int button = ToImGui((MouseButton)item.Code);
                    io.AddMouseButtonEvent(button, item.Type == InputEventType.ButtonDown);
                    break;
                case InputEventType.MouseMoved:
                    io.AddMousePosEvent(item.X, item.Y);
                    break;
                case InputEventType.Scrolled:
                    io.AddMouseWheelEvent(0, item.X);
                    break;
                case InputEventType.TextTyped:
                    io.AddInputCharacter((uint)item.Code);
                    break;
                case InputEventType.FocusLost:
                    io.ClearInputKeys();
                    io.ClearInputMouse();
                    break;
            }
        }

        // Where it is, for a page shown before the mouse moved.
        Vector2 mouse = input.MousePosition;
        io.AddMousePosEvent(mouse.X, mouse.Y);
    }

    private static int ToImGui(MouseButton button)
    {
        switch (button)
        {
            case MouseButton.Right:
                return 1;
            case MouseButton.Middle:
                return 2;
            case MouseButton.Back:
                return 3;
            case MouseButton.Forward:
                return 4;
            default:
                return 0;
        }
    }

    // From the plain style each time, as ImGui rounds what it scales.
    private void Scale(float scale)
    {
        ImGuiStylePtr style = ImGui.GetStyle();
        *style.Handle = _plainStyle;
        style.ScaleAllSizes(scale);
        style.FontScaleDpi = scale;
        _scale = scale;
    }

    private void DrawBar()
    {
        if (!ImGui.BeginMainMenuBar())
        {
            return;
        }

        for (int m = 0; m < _menus.Count; m++)
        {
            string menu = _menus[m];
            if (!ImGui.BeginMenu(menu))
            {
                continue;
            }

            for (int w = 0; w < _windows.Count; w++)
            {
                DebugWindow window = _windows[w];
                if (window.Menu != menu)
                {
                    continue;
                }

                bool open = window.IsOpen;
                if (ImGui.MenuItem(window.Title, "", ref open, true))
                {
                    window.IsOpen = open;
                }
            }

            ImGui.EndMenu();
        }

        _summary.CutTo();
        _summary.Add(FramesPerSecond, "0").Add(" fps  ").Add(FrameMilliseconds, "0.0").Add(" ms");
        Vector2 size = ImGui.CalcTextSize(_summary.Bytes);
        float width = ImGui.GetWindowWidth();
        ImGui.SameLine(width - size.X - (16 * _scale));
        ImGui.TextUnformatted(_summary.Bytes);
        ImGui.EndMainMenuBar();
    }

    // Whether one of them takes the mouse.
    private bool DrawWindows(ImGuiCond sizing)
    {
        bool takesMouse = false;
        for (int i = 0; i < _windows.Count; i++)
        {
            DebugWindow window = _windows[i];
            if (!window.IsOpen || (!Visible && !window.IsUrgent))
            {
                continue;
            }

            bool open = true;
            Vector2 place = window.FirstPlace * _scale;
            if (place != Vector2.Zero)
            {
                Vector2 end = ImGui.GetIO().DisplaySize;
                if (place.X < 0)
                {
                    place.X += end.X;
                }

                if (place.Y < 0)
                {
                    place.Y += end.Y;
                }

                ImGui.SetNextWindowPos(place, sizing);
            }

            ImGui.SetNextWindowSize(window.FirstSize * _scale, sizing);
            if (ImGui.Begin(window.Title, ref open, ImGuiWindowFlags.None))
            {
                window.Draw();
            }

            ImGui.End();
            window.IsOpen = open;
            takesMouse |= open && window.TakesMouse;
        }

        return takesMouse;
    }
}
