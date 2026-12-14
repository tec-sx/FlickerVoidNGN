using System.Diagnostics;
using System.Numerics;

using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Platform.Native;
using FlickerVoid.EngineLegacy.Runtime.Debugging;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Silk.NET.Core.Contexts;
using Silk.NET.Input;
using Silk.NET.Input.Sdl;
using Silk.NET.Maths;
using Silk.NET.Windowing;
using Silk.NET.Windowing.Sdl;

namespace FlickerVoid.EngineLegacy.Platform.Windowing;

/// <summary>
/// The game's desktop window on SDL, feeding keyboard and mouse events to its input state, and showing in a frame, borderless or
/// fullscreen as its <see cref="WindowSettings"/> say.
/// </summary>
public sealed class GameWindow : IGameWindow, IDisposable
{
    private readonly InputState _input = new();
    private readonly Game _game;
    private readonly IWindow _window;
    private readonly IInputContext _inputContext;
    private WindowMode _mode = WindowMode.Windowed;

    /// <summary>Registers the SDL backends directly, so NativeAOT builds don't look for them by reflection, and lets Silk.NET find SDL on any Linux distribution.</summary>
    static GameWindow()
    {
        NativeLibraryPaths.AddRuntimesFolder();
        SdlWindowing.RegisterPlatform();
        SdlInput.RegisterPlatform();
    }

    /// <summary>
    /// Opens the window in a frame, registers it, its input and its settings as the game's services, and adds its settings' variables
    /// and the "quit" command to the console.
    /// </summary>
    public GameWindow(Game game, string title, int width, int height)
    {
        _game = game;
        Vector2D<int> size = new(width, height);
        WindowOptions options = WindowOptions.Default with { Title = title, Size = size, API = GraphicsAPI.None };
        _window = Window.Create(options);
        _window.Initialize();
        _window.FocusChanged += HandleFocusChanged;

        _inputContext = _window.CreateInput();
        _inputContext.ConnectionChanged += HandleConnectionChanged;
        foreach (IKeyboard keyboard in _inputContext.Keyboards)
        {
            Attach(keyboard);
        }

        foreach (IMouse mouse in _inputContext.Mice)
        {
            Attach(mouse);
        }

        _input.EndFrame();
        game.Services.AddService<IGameWindow>(this);
        game.Services.AddService(Input);
        ConsoleCommand quit = new("quit", "Closes the window and ends the game.", Quit);
        game.DebugConsole.Add(quit);
        Settings = new WindowSettings(new WindowSize(width, height));
        Settings.Register(game.DebugConsole);
        game.Services.AddService(Settings);
        Settings.Changed += () => Settings.Apply(this);
    }

    /// <summary>The window's mode and size as console variables, which it follows as they change.</summary>
    public WindowSettings Settings { get; }

    public IInputState Input => _input;

    public string Title
    {
        get => _window.Title;
        set => _window.Title = value;
    }

    public Vector2D<int> Size => _window.FramebufferSize;

    public INativeWindow Native => _window.Native!;

    public WindowMode Mode => _mode;

    public IReadOnlyList<Vector2D<int>> DisplaySizes
    {
        get
        {
            IMonitor? monitor = _window.Monitor;
            if (monitor is null)
            {
                return [_window.Size];
            }

            IEnumerable<VideoMode> modes = monitor.GetAllVideoModes();
            IEnumerable<Vector2D<int>> resolutions = modes.Select(mode => mode.Resolution ?? default).Where(size => size.X > 0 && size.Y > 0);
            List<Vector2D<int>> sizes = [.. resolutions.Distinct().OrderByDescending(size => (long)size.X * size.Y).ThenByDescending(size => size.X)];
            if (sizes.Count == 0)
            {
                sizes.Add(monitor.Bounds.Size);
            }

            return sizes;
        }
    }

    public void SetMode(WindowMode mode, Vector2D<int> size)
    {
        bool sized = mode == WindowMode.Borderless || size == _window.Size;
        if (mode == _mode && sized)
        {
            return;
        }

        IMonitor? monitor = _window.Monitor;
        switch (mode)
        {
            case WindowMode.Borderless:
                // TODO(Linux): Wayland doesn't let a window place itself, so there it may need SDL's desktop fullscreen instead.
                _window.WindowState = WindowState.Normal;
                _window.WindowBorder = WindowBorder.Hidden;
                if (monitor is not null)
                {
                    _window.Position = monitor.Bounds.Origin;
                    _window.Size = monitor.Bounds.Size;
                }

                break;
            case WindowMode.Fullscreen:
                // SDL switches the display to its mode nearest the window's size.
                _window.Size = size;
                _window.WindowState = WindowState.Fullscreen;
                break;
            default:
                _window.WindowState = WindowState.Normal;
                _window.WindowBorder = WindowBorder.Resizable;
                _window.Size = size;
                if (monitor is not null)
                {
                    Vector2D<int> centre = monitor.Bounds.Center;
                    _window.Position = centre - (size / 2);
                }

                break;
        }

        _mode = mode;
    }

    public void Run()
    {
        Stopwatch clock = Stopwatch.StartNew();
        TimeSpan last = TimeSpan.Zero;
        while (true)
        {
            _window.DoEvents();
            if (_window.IsClosing)
            {
                break;
            }

            TimeSpan now = clock.Elapsed;
            _game.Tick(now - last);
            last = now;
            _input.EndFrame();
        }
    }

    public void Close()
    {
        _window.Close();
    }

    public void Dispose()
    {
        _inputContext.Dispose();
        _window.Reset();
        _window.Dispose();
    }

    private string Quit(string[] words)
    {
        Close();
        return "";
    }

    private void Attach(IKeyboard keyboard)
    {
        keyboard.KeyDown += HandleKeyDown;
        keyboard.KeyUp += HandleKeyUp;
        keyboard.KeyChar += HandleKeyChar;
    }

    private void Attach(IMouse mouse)
    {
        mouse.MouseDown += HandleMouseDown;
        mouse.MouseUp += HandleMouseUp;
        mouse.MouseMove += HandleMouseMove;
        mouse.Scroll += HandleScroll;
        _input.MoveMouse(mouse.Position);
    }

    private void HandleConnectionChanged(IInputDevice device, bool connected)
    {
        if (!connected)
        {
            return;
        }

        if (device is IKeyboard keyboard)
        {
            Attach(keyboard);
        }

        if (device is IMouse mouse)
        {
            Attach(mouse);
        }
    }

    private void HandleFocusChanged(bool focused)
    {
        if (!focused)
        {
            _input.ReleaseAll();
        }
    }

    private void HandleKeyDown(IKeyboard keyboard, Key key, int scancode)
    {
        _input.PressKey(key);
    }

    private void HandleKeyChar(IKeyboard keyboard, char character)
    {
        _input.TypeText(character);
    }

    private void HandleKeyUp(IKeyboard keyboard, Key key, int scancode)
    {
        _input.ReleaseKey(key);
    }

    private void HandleMouseDown(IMouse mouse, MouseButton button)
    {
        _input.PressButton(button);
    }

    private void HandleMouseUp(IMouse mouse, MouseButton button)
    {
        _input.ReleaseButton(button);
    }

    private void HandleMouseMove(IMouse mouse, Vector2 position)
    {
        _input.MoveMouse(position);
    }

    private void HandleScroll(IMouse mouse, ScrollWheel wheel)
    {
        _input.Scroll(wheel.Y);
    }
}

