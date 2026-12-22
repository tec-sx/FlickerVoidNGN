using Silk.NET.SDL;

using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;

using SdlEvent = Silk.NET.SDL.Event;
using LogCategory = Straylight.Engine.Services.Logging.LogCategory;
using Window = Straylight.Engine.Managers.Graphics.Windowing.Window;

namespace Straylight.Engine.Managers.Graphics.Tests;

/// <summary>
/// Opens the window under test hidden, with an event buffer it writes into, and hands it events as SDL would, by pushing them on
/// SDL's queue. Skips the test when the machine has no display.
/// </summary>
internal sealed unsafe class WindowTestsBuilder : IDisposable
{
    private readonly MemoryLogOutput _output = new MemoryLogOutput(64, 8192);
    private readonly Log _log;
    private readonly Sdl _sdl;
    private Window? _window;

    public WindowTestsBuilder()
    {
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { _output };
        _log = new Log(options);
        NativeLibraryPaths.AddRuntimesFolder();
        _sdl = Sdl.GetApi();
    }

    public InputEvents Events { get; } = new InputEvents();

    public Window Build(int width = 64, int height = 32)
    {
        _window = OpenHidden(width, height, Events, _log.Category("Graphics"));
        return _window;
    }

    /// <summary>Opens a hidden window, or skips the test when SDL can't open one here.</summary>
    public static Window OpenHidden(int width, int height, InputEvents? events, LogCategory log)
    {
        WindowOptions options = new WindowOptions();
        options.Title = "Test window";
        options.Size = new WindowSize(width, height);
        options.Visible = false;
        try
        {
            return new Window(options, events, log);
        }
        catch (InvalidOperationException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }
    }

    public void PushKey(Scancode scancode, bool down, bool repeat = false)
    {
        SdlEvent item = default;
        item.Type = (uint)(down ? EventType.Keydown : EventType.Keyup);
        item.Key.Keysym.Scancode = scancode;
        item.Key.Repeat = (byte)(repeat ? 1 : 0);
        Push(item);
    }

    /// <summary>Whether SDL is asked to turn keys into text, by an input method where the player's language has one.</summary>
    public bool IsTextAsked
    {
        get
        {
            return _sdl.IsTextInputActive() == SdlBool.True;
        }
    }

    public bool IsCursorShown
    {
        get
        {
            return _sdl.ShowCursor(-1) == 1;
        }
    }

    public void PushText(string text)
    {
        SdlEvent item = default;
        item.Type = (uint)EventType.Textinput;
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        for (int index = 0; index < bytes.Length; index++)
        {
            item.Text.Text[index] = bytes[index];
        }

        Push(item);
    }

    public void PushMouseMove(int x, int y)
    {
        SdlEvent item = default;
        item.Type = (uint)EventType.Mousemotion;
        item.Motion.X = x;
        item.Motion.Y = y;
        Push(item);
    }

    public void PushButton(byte button, bool down, byte clicks = 1)
    {
        SdlEvent item = default;
        item.Type = (uint)(down ? EventType.Mousebuttondown : EventType.Mousebuttonup);
        item.Button.Button = button;
        item.Button.Clicks = clicks;
        Push(item);
    }

    public void PushWheel(float y)
    {
        SdlEvent item = default;
        item.Type = (uint)EventType.Mousewheel;
        item.Wheel.Y = (int)y;
        item.Wheel.PreciseY = y;
        Push(item);
    }

    public void PushWindowEvent(WindowEventID id)
    {
        SdlEvent item = default;
        item.Type = (uint)EventType.Windowevent;
        item.Window.Event = (byte)id;
        Push(item);
    }

    public void PushQuit()
    {
        SdlEvent item = default;
        item.Type = (uint)EventType.Quit;
        Push(item);
    }

    public void Dispose()
    {
        if (_window != null)
        {
            _window.Dispose();
        }

        _log.Dispose();
        _sdl.Dispose();
    }

    private void Push(SdlEvent item)
    {
        int result = _sdl.PushEvent(&item);
        result.Should().Be(1, "SDL took the event");
    }
}
