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
}
