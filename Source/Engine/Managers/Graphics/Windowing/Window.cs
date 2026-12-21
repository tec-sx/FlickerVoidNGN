using System;
using System.Collections.Generic;
using System.Text;

using Microsoft.Extensions.Logging;
using Silk.NET.Core.Native;
using Silk.NET.SDL;

using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;

using LogCategory = Straylight.Engine.Services.Logging.LogCategory;
using SdlWindow = Silk.NET.SDL.Window;

namespace Straylight.Engine.Managers.Graphics.Windowing;

/// <summary>
/// The window, on SDL. It runs no loop and keeps no input state: <see cref="PumpEvents"/>, once a frame, takes what SDL saw and
/// writes what the keyboard, the mouse and the gamepads did into Input's event buffer.
/// </summary>
public sealed unsafe class Window : IDisposable
{
    private const int TextBytes = 32;

    private readonly Sdl _sdl;
    private readonly SdlWindow* _window;
    private readonly InputEvents? _input;
    private readonly LogCategory _log;
    private readonly WindowHandles _handles;

    // The open game controllers by slot, and the joystick instance id SDL names each by in its events; -1 for an empty slot.
    private readonly nint[] _gamepads;
    private readonly int[] _gamepadIds;
    private WindowSize[] _displaySizes;
    private string _title;
    private WindowSize _size;

    // Pixels in a window unit each way: 1 on Windows, the display's scale on a scaled Linux display, where SDL gives the mouse in units.
    private float _pointerScaleX;
    private float _pointerScaleY;
    private WindowMode _mode;
    private bool _minimized;
    private bool _closing;
    private bool _disposed;

    /// <summary>Opens the window; <paramref name="input"/> null drops what the devices do, as for a window that only shows pictures.</summary>
    public Window(WindowOptions options, InputEvents? input, LogCategory log)
    {
        _input = input;
        _log = log;
        _title = options.Title;
        _gamepads = new nint[InputEvents.MaxGamepads];
        _gamepadIds = new int[InputEvents.MaxGamepads];
        Array.Fill(_gamepadIds, -1);
        NativeLibraryPaths.AddRuntimesFolder();
        _sdl = LoadSdl();

        // Sizes are in pixels on high-density displays too; the mouse is scaled to them where SDL gives it in window units.
        _sdl.SetHint(Sdl.HintWindowsDpiAwareness, "permonitorv2");
        _sdl.SetHint(Sdl.HintVideoHighdpiDisabled, "0");
        if (_sdl.Init(Sdl.InitVideo | Sdl.InitGamecontroller) != 0)
        {
            throw new InvalidOperationException("SDL could not start its video: " + _sdl.GetErrorS());
        }

        uint flags = (uint)(WindowFlags.Resizable | WindowFlags.AllowHighdpi);
        if (!options.Visible)
        {
            flags |= (uint)WindowFlags.Hidden;
        }

        _window = _sdl.CreateWindow(options.Title, Sdl.WindowposCentered, Sdl.WindowposCentered, options.Size.Width, options.Size.Height, flags);
        if (_window == null)
        {
            string error = _sdl.GetErrorS();
            _sdl.QuitSubSystem(Sdl.InitVideo | Sdl.InitGamecontroller);
            throw new InvalidOperationException("SDL could not open a window: " + error);
        }

        _handles = ReadHandles();
        _size = ReadPixelSize();
        ReadPointerScale(_size);
        _displaySizes = ReadDisplaySizes();
        SetMode(options.Mode, options.Size);
        if (_log.IsOn(LogLevel.Information))
        {
            LogOpened();
        }
    }

    /// <summary>Raised by <see cref="PumpEvents"/> when the window's size in pixels changed.</summary>
    public event Action<WindowSize>? Resized;

    public string Title
    {
        get
        {
            return _title;
        }

        set
        {
            _title = value;
            _sdl.SetWindowTitle(_window, value);
        }
    }

    /// <summary>The size in pixels pictures are drawn at.</summary>
    public WindowSize Size => _size;

    public WindowMode Mode => _mode;

    /// <summary>
    /// The longest <see cref="PumpEvents"/> waits for an event while the window is minimized: under a frame at 60 a second, as
    /// music is put in line only some 20 ms ahead of what is heard.
    /// </summary>
    public const int MinimizedWaitMilliseconds = 10;

    /// <summary>Whether the window is shrunk to the task bar, where nothing it draws is seen.</summary>
    public bool IsMinimized => _minimized;

    /// <summary>Whether the player asked to close the window, or <see cref="Close"/> was called.</summary>
    public bool IsClosing => _closing;

    /// <summary>What the device needs to draw into the window.</summary>
    public WindowHandles Handles => _handles;

    /// <summary>The sizes the window's display can show, the largest first.</summary>
    public ReadOnlySpan<WindowSize> DisplaySizes => _displaySizes;

    /// <summary>Shows the window in a frame at the size, without one over its display, or alone on its display at the size.</summary>
    public void SetMode(WindowMode mode, WindowSize size)
    {
        switch (mode)
        {
            case WindowMode.Borderless:
                _sdl.SetWindowFullscreen(_window, (uint)WindowFlags.FullscreenDesktop);
                break;
            case WindowMode.Fullscreen:
                // SDL switches the display to its mode nearest the window's size.
                _sdl.SetWindowFullscreen(_window, 0);
                _sdl.SetWindowSize(_window, size.Width, size.Height);
                _sdl.SetWindowFullscreen(_window, (uint)WindowFlags.Fullscreen);
                break;
            default:
                _sdl.SetWindowFullscreen(_window, 0);
                _sdl.SetWindowSize(_window, size.Width, size.Height);
                _sdl.SetWindowPosition(_window, Sdl.WindowposCentered, Sdl.WindowposCentered);
                break;
        }

        _mode = mode;
        UpdateSize();
    }

    /// <summary>
    /// Takes what SDL saw since the last call: the window's own events here, the devices' into Input's event buffer. While the
    /// window is minimized nothing is drawn, so nothing paces the loop that calls this: it then waits here for the next event, for
    /// <see cref="MinimizedWaitMilliseconds"/> at most, so the game and its sound go on at a steady step without a core spinning.
    /// </summary>
    public void PumpEvents()
    {
        Event item;
        int taken;
        if (_minimized && !_closing)
        {
            taken = _sdl.WaitEventTimeout(&item, MinimizedWaitMilliseconds);
        }
        else
        {
            taken = _sdl.PollEvent(&item);
        }

        while (taken != 0)
        {
            switch ((EventType)item.Type)
            {
                case EventType.Quit:
                    _closing = true;
                    break;
                case EventType.Windowevent:
                    HandleWindowEvent((WindowEventID)item.Window.Event);
                    break;
                case EventType.Keydown:
                    if (_input != null && item.Key.Repeat == 0)
                    {
                        _input.Add(InputEvent.KeyDown(ToKey(item.Key.Keysym.Scancode)));
                    }

                    break;
                case EventType.Keyup:
                    if (_input != null)
                    {
                        _input.Add(InputEvent.KeyUp(ToKey(item.Key.Keysym.Scancode)));
                    }

                    break;
                case EventType.Textinput:
                    if (_input != null)
                    {
                        AddText(item.Text.Text);
                    }

                    break;
                case EventType.Mousemotion:
                    if (_input != null)
                    {
                        _input.Add(InputEvent.MouseMoved(item.Motion.X * _pointerScaleX, item.Motion.Y * _pointerScaleY));
                    }

                    break;
                case EventType.Mousebuttondown:
                    if (_input != null)
                    {
                        _input.Add(InputEvent.ButtonDown((MouseButton)item.Button.Button));
                    }

                    break;
                case EventType.Mousebuttonup:
                    if (_input != null)
                    {
                        _input.Add(InputEvent.ButtonUp((MouseButton)item.Button.Button));
                    }

                    break;
                case EventType.Mousewheel:
                    if (_input != null)
                    {
                        _input.Add(InputEvent.Scrolled(item.Wheel.PreciseY));
                    }

                    break;
                case EventType.Controllerdeviceadded:
                    OpenGamepad(item.Cdevice.Which);
                    break;
                case EventType.Controllerdeviceremoved:
                    CloseGamepad(item.Cdevice.Which);
                    break;
                case EventType.Controllerbuttondown:
                    AddGamepadButton(item.Cbutton.Which, item.Cbutton.Button, true);
                    break;
                case EventType.Controllerbuttonup:
                    AddGamepadButton(item.Cbutton.Which, item.Cbutton.Button, false);
                    break;
                case EventType.Controlleraxismotion:
                    AddGamepadAxis(item.Caxis.Which, item.Caxis.Axis, item.Caxis.Value);
                    break;
            }

            taken = _sdl.PollEvent(&item);
        }
    }

    /// <summary>Asks the window to close; the program's loop sees <see cref="IsClosing"/> and ends.</summary>
    public void Close()
    {
        _closing = true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        for (int slot = 0; slot < _gamepads.Length; slot++)
        {
            if (_gamepads[slot] != 0)
            {
                _sdl.GameControllerClose((GameController*)_gamepads[slot]);
                _gamepads[slot] = 0;
            }
        }

        _sdl.DestroyWindow(_window);
        _sdl.QuitSubSystem(Sdl.InitVideo | Sdl.InitGamecontroller);
        _sdl.Dispose();
    }

    /// <summary>SDL's scancodes are <see cref="Key"/>'s numbers; the few past 255, media keys, are dropped as <see cref="Key.Unknown"/>.</summary>
    private static Key ToKey(Scancode scancode)
    {
        int code = (int)scancode;
        if (code > 255)
        {
            code = 0;
        }

        return (Key)code;
    }

    private static Sdl LoadSdl()
    {
        try
        {
            return Sdl.GetApi();
        }
        catch (Exception exception) when (exception is DllNotFoundException || exception is EntryPointNotFoundException)
        {
            throw new InvalidOperationException("SDL2 is not beside the program: " + exception.Message, exception);
        }
    }

    private void HandleWindowEvent(WindowEventID id)
    {
        switch (id)
        {
            case WindowEventID.SizeChanged:
                UpdateSize();
                break;
            case WindowEventID.Minimized:
                _minimized = true;
                break;
            case WindowEventID.Restored:
            case WindowEventID.Maximized:
                _minimized = false;
                UpdateSize();
                break;
            case WindowEventID.FocusLost:
                if (_input != null)
                {
                    _input.Add(InputEvent.FocusLost());
                }

                break;
            case WindowEventID.DisplayChanged:
                _displaySizes = ReadDisplaySizes();
                break;
            case WindowEventID.Close:
                _closing = true;
                break;
        }
    }

    private void UpdateSize()
    {
        WindowSize size = ReadPixelSize();
        ReadPointerScale(size);
        if (size == _size)
        {
            return;
        }

        _size = size;
        if (Resized != null)
        {
            Resized(size);
        }
    }

    private void ReadPointerScale(WindowSize pixels)
    {
        int width;
        int height;
        _sdl.GetWindowSize(_window, &width, &height);
        _pointerScaleX = width > 0 ? (float)pixels.Width / width : 1;
        _pointerScaleY = height > 0 ? (float)pixels.Height / height : 1;
    }

    private WindowSize ReadPixelSize()
    {
        int width;
        int height;
        _sdl.GetWindowSizeInPixels(_window, &width, &height);
        return new WindowSize(width, height);
    }

    /// <summary>Turns the typed UTF-8 text, at most 32 bytes ending with a zero, into characters.</summary>
    private void AddText(byte* text)
    {
        ReadOnlySpan<byte> bytes = new ReadOnlySpan<byte>(text, TextBytes);
        int end = bytes.IndexOf((byte)0);
        if (end < 0)
        {
            end = TextBytes;
        }

        Span<char> characters = stackalloc char[TextBytes];
        int count = Encoding.UTF8.GetChars(bytes.Slice(0, end), characters);
        for (int index = 0; index < count; index++)
        {
            _input!.Add(InputEvent.TextTyped(characters[index]));
        }
    }

    private void OpenGamepad(int deviceIndex)
    {
        int slot = Array.IndexOf(_gamepadIds, -1);
        if (slot < 0)
        {
            return;
        }

        GameController* gamepad = _sdl.GameControllerOpen(deviceIndex);
        if (gamepad == null)
        {
            return;
        }

        Joystick* joystick = _sdl.GameControllerGetJoystick(gamepad);
        _gamepads[slot] = (nint)gamepad;
        _gamepadIds[slot] = _sdl.JoystickInstanceID(joystick);
        string name = _sdl.GameControllerNameS(gamepad) ?? "Gamepad";
        if (_input != null)
        {
            _input.ConnectGamepad(slot, name);
        }
    }

    private void CloseGamepad(int instanceId)
    {
        int slot = Array.IndexOf(_gamepadIds, instanceId);
        if (slot < 0)
        {
            return;
        }

        _sdl.GameControllerClose((GameController*)_gamepads[slot]);
        _gamepads[slot] = 0;
        _gamepadIds[slot] = -1;
        if (_input != null)
        {
            _input.Add(InputEvent.GamepadDisconnected(slot));
        }
    }

    private void AddGamepadButton(int instanceId, byte button, bool down)
    {
        int slot = Array.IndexOf(_gamepadIds, instanceId);
        if (_input == null || slot < 0 || button > (byte)GamepadButton.DPadRight)
        {
            return;
        }

        if (down)
        {
            _input.Add(InputEvent.GamepadButtonDown(slot, (GamepadButton)button));
        }
        else
        {
            _input.Add(InputEvent.GamepadButtonUp(slot, (GamepadButton)button));
        }
    }

    /// <summary>Sticks go from -32768 to 32767 and triggers from 0 to 32767; both are read from -1 or 0 to 1.</summary>
    private void AddGamepadAxis(int instanceId, byte axis, short value)
    {
        int slot = Array.IndexOf(_gamepadIds, instanceId);
        if (_input == null || slot < 0 || axis > (byte)GamepadAxis.RightTrigger)
        {
            return;
        }

        float amount = Math.Max(value * (1f / 32767f), -1f);
        _input.Add(InputEvent.GamepadAxisMoved(slot, (GamepadAxis)axis, amount));
    }

    private WindowHandles ReadHandles()
    {
        SysWMInfo info;
        _sdl.GetVersion(&info.Version);
        if (!_sdl.GetWindowWMInfo(_window, &info))
        {
            throw new InvalidOperationException("SDL gave no system handles for the window: " + _sdl.GetErrorS());
        }

        switch (info.Subsystem)
        {
            case SysWMType.Windows:
                return new WindowHandles(WindowSystem.Win32, info.Info.Win.HInstance, info.Info.Win.Hwnd);
            case SysWMType.X11:
                return new WindowHandles(WindowSystem.X11, (nint)info.Info.X11.Display, (nint)info.Info.X11.Window);
            case SysWMType.Wayland:
                return new WindowHandles(WindowSystem.Wayland, (nint)info.Info.Wayland.Display, (nint)info.Info.Wayland.Surface);
            default:
                // SDL's dummy and offscreen drivers, as on build machines: the window exists, but nothing can draw into it.
                return new WindowHandles(WindowSystem.None, 0, 0);
        }
    }

    private WindowSize[] ReadDisplaySizes()
    {
        int display = _sdl.GetWindowDisplayIndex(_window);
        int count = _sdl.GetNumDisplayModes(display);
        List<WindowSize> sizes = new List<WindowSize>(Math.Max(count, 1));
        for (int index = 0; index < count; index++)
        {
            DisplayMode mode;
            if (_sdl.GetDisplayMode(display, index, &mode) != 0)
            {
                continue;
            }

            // Modes come largest first, each size once per refresh rate.
            WindowSize size = new WindowSize(mode.W, mode.H);
            if (sizes.Count == 0 || sizes[sizes.Count - 1] != size)
            {
                sizes.Add(size);
            }
        }

        if (sizes.Count == 0)
        {
            sizes.Add(_size);
        }

        return sizes.ToArray();
    }

    private void LogOpened()
    {
        Span<char> buffer = stackalloc char[128];
        LogText text = new LogText(buffer);
        text.Append("Window of ");
        text.Append(_size.Width);
        text.Append('x');
        text.Append(_size.Height);
        text.Append(" on ");
        text.Append(_sdl.GetCurrentVideoDriverS() ?? "an unknown driver");
        _log.Write(LogLevel.Information, text.AsSpan());
    }
}
