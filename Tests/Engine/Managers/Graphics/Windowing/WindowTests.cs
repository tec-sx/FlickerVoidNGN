using Silk.NET.SDL;

using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Managers.Input;

using Window = Straylight.Engine.Managers.Graphics.Windowing.Window;

namespace Straylight.Engine.Managers.Graphics.Tests;

public sealed class WindowTests : IDisposable
{
    private readonly WindowTestsBuilder _builder = new WindowTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void OpensAtTheSizeAskedForWithHandlesTheDeviceDrawsInto()
    {
        Window window = _builder.Build(64, 32);

        window.Size.Should().Be(new WindowSize(64, 32));
        window.Mode.Should().Be(WindowMode.Windowed);
        window.IsClosing.Should().BeFalse();
        window.DisplaySizes.Length.Should().BeGreaterThan(0);
        if (OperatingSystem.IsWindows())
        {
            window.Handles.System.Should().Be(WindowSystem.Win32);
        }

        if (window.Handles.System != WindowSystem.None)
        {
            window.Handles.Window.Should().NotBe(0);
        }
    }

    [Fact]
    public void WritesKeysAsTheirPlacesAndDropsTheRepeats()
    {
        Window window = _builder.Build();
        window.PumpEvents();
        _builder.Events.Clear();

        _builder.PushKey(Scancode.ScancodeW, true);
        _builder.PushKey(Scancode.ScancodeW, true, repeat: true);
        _builder.PushKey(Scancode.ScancodeEscape, true);
        _builder.PushKey(Scancode.ScancodeW, false);
        _builder.PushKey(Scancode.ScancodeAudionext, true);
        window.PumpEvents();

        ReadOnlySpan<InputEvent> events = _builder.Events.AsSpan();
        events.Length.Should().Be(4);
        events[0].Should().Be(InputEvent.KeyDown(Key.W));
        events[1].Should().Be(InputEvent.KeyDown(Key.Escape));
        events[2].Should().Be(InputEvent.KeyUp(Key.W));
        events[3].Should().Be(InputEvent.KeyDown(Key.Unknown), "keys past 255, such as the media keys, have no place");
    }

    [Fact]
    public void WritesTypedTextOneCharacterAtATime()
    {
        Window window = _builder.Build();
        window.PumpEvents();
        _builder.Events.Clear();

        _builder.PushText("aé");
        window.PumpEvents();

        ReadOnlySpan<InputEvent> events = _builder.Events.AsSpan();
        events.Length.Should().Be(2);
        events[0].Should().Be(InputEvent.TextTyped('a'));
        events[1].Should().Be(InputEvent.TextTyped('é'));
    }

    [Fact]
    public void WritesTheMouse()
    {
        Window window = _builder.Build();
        window.PumpEvents();
        _builder.Events.Clear();

        _builder.PushMouseMove(10, 20);
        _builder.PushButton(3, true);
        _builder.PushButton(3, false);
        _builder.PushWheel(-1.5f);
        window.PumpEvents();

        ReadOnlySpan<InputEvent> events = _builder.Events.AsSpan();
        events.Length.Should().Be(4);
        events[0].Should().Be(InputEvent.MouseMoved(10, 20));
        events[1].Should().Be(InputEvent.ButtonDown(MouseButton.Right));
        events[2].Should().Be(InputEvent.ButtonUp(MouseButton.Right));
        events[3].Should().Be(InputEvent.Scrolled(-1.5f));
    }

    [Fact]
    public void LosingFocusIsWrittenForInputToLetGo()
    {
        Window window = _builder.Build();
        window.PumpEvents();
        _builder.Events.Clear();

        _builder.PushWindowEvent(WindowEventID.FocusLost);
        window.PumpEvents();

        _builder.Events.AsSpan().ToArray().Should().ContainSingle().Which.Should().Be(InputEvent.FocusLost());
    }

    [Fact]
    public void ClosesWhenThePlayerAsksOrTheProgramDoes()
    {
        Window window = _builder.Build();

        _builder.PushQuit();
        window.PumpEvents();

        window.IsClosing.Should().BeTrue();
    }

    [Fact]
    public void ResizesInAFrameAndSaysSo()
    {
        Window window = _builder.Build(64, 32);
        List<WindowSize> sizes = new List<WindowSize>();
        window.Resized += sizes.Add;

        window.SetMode(WindowMode.Windowed, new WindowSize(80, 48));
        window.PumpEvents();

        window.Size.Should().Be(new WindowSize(80, 48));
        sizes.Should().Contain(new WindowSize(80, 48));
    }

    [Fact]
    public void WaitsForAnEventWhileMinimizedSoTheLoopDoesNotSpin()
    {
        Window window = _builder.Build();
        window.PumpEvents();
        long plain = Measure(window, 5);

        _builder.PushWindowEvent(WindowEventID.Minimized);
        window.PumpEvents();
        long minimized = Measure(window, 5);
        _builder.PushKey(Scancode.ScancodeA, true);
        long withAnEvent = Measure(window, 1);
        _builder.PushWindowEvent(WindowEventID.Restored);
        window.PumpEvents();
        long restored = Measure(window, 5);

        window.IsMinimized.Should().BeFalse();
        plain.Should().BeLessThan(5 * Window.MinimizedWaitMilliseconds / 2, "a window that is shown never waits");
        minimized.Should().BeGreaterThanOrEqualTo(5 * Window.MinimizedWaitMilliseconds / 2, "each call waits for an event, some 10 ms");
        minimized.Should().BeLessThan(5 * Window.MinimizedWaitMilliseconds * 10, "and no longer, so the game goes on");
        withAnEvent.Should().BeLessThan(5 * Window.MinimizedWaitMilliseconds / 2, "an event ends the wait at once");
        restored.Should().BeLessThan(5 * Window.MinimizedWaitMilliseconds / 2);
        _builder.Events.Count.Should().Be(1, "the key pressed while minimized was written");
    }

    [Fact]
    public void DoesNotWaitWhileMinimizedOnceItIsClosing()
    {
        Window window = _builder.Build();
        _builder.PushWindowEvent(WindowEventID.Minimized);
        window.PumpEvents();

        window.Close();
        long closing = Measure(window, 5);

        closing.Should().BeLessThan(5 * Window.MinimizedWaitMilliseconds / 2, "the loop is about to end and should not be held");
    }

    [Fact]
    public void WritesNothingWithoutAnEventBuffer()
    {
        Window window = WindowTestsBuilder.OpenHidden(32, 32, null, new Straylight.Engine.Services.Logging.Log(new Straylight.Engine.Services.Logging.LogOptions()).Category("Graphics"));
        try
        {
            _builder.PushKey(Scancode.ScancodeA, true);
            Action pump = window.PumpEvents;

            pump.Should().NotThrow();
        }
        finally
        {
            window.Dispose();
        }
    }

    /// <summary>The milliseconds that many calls to PumpEvents take.</summary>
    private static long Measure(Window window, int calls)
    {
        System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        for (int call = 0; call < calls; call++)
        {
            window.PumpEvents();
        }

        return watch.ElapsedMilliseconds;
    }
}
