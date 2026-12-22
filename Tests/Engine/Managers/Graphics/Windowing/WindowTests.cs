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
    public void WritesKeysAsTheirPlacesAndAHeldKeyAgainAsItRepeats()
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
        events.Length.Should().Be(5);
        events[0].Should().Be(InputEvent.KeyDown(Key.W));
        events[1].Should().Be(InputEvent.KeyDown(Key.W));
        events[2].Should().Be(InputEvent.KeyDown(Key.Escape));
        events[3].Should().Be(InputEvent.KeyUp(Key.W));
        events[4].Should().Be(InputEvent.KeyDown(Key.Unknown), "keys past 255, such as the media keys, have no place");
    }

    [Fact]
    public void WritesTypedTextOneCharacterAtATime()
    {
        Window window = _builder.Build();
        window.PumpEvents();
        _builder.Events.Clear();

        _builder.PushText("aé\U0001F600");
        window.PumpEvents();

        _builder.Events.AsSpan().ToArray().Should().Equal(InputEvent.TextTyped('a'), InputEvent.TextTyped('é'), InputEvent.TextTyped(0x1F600));
    }

    [Fact]
    public void AsksTheSystemForTextOnlyWhileSomethingTakesIt()
    {
        Window window = _builder.Build();

        bool atFirst = _builder.IsTextAsked;
        window.TakesText = true;
        bool asked = _builder.IsTextAsked;
        window.TakesText = false;

        atFirst.Should().BeFalse("an input method would take the keys the game is played with");
        asked.Should().BeTrue();
        _builder.IsTextAsked.Should().BeFalse();
    }

    [Fact]
    public void WritesTheMouse()
    {
        Window window = _builder.Build();
        window.PumpEvents();
        _builder.Events.Clear();

        _builder.PushMouseMove(10, 20);
        _builder.PushButton(3, true, 2);
        _builder.PushButton(3, false);
        _builder.PushWheel(-1.5f);
        window.PumpEvents();

        ReadOnlySpan<InputEvent> events = _builder.Events.AsSpan();
        events.Length.Should().Be(4);
        events[0].Should().Be(InputEvent.MouseMoved(10, 20));
        events[1].Should().Be(InputEvent.ButtonDown(MouseButton.Right, 2));
        events[2].Should().Be(InputEvent.ButtonUp(MouseButton.Right));
        events[3].Should().Be(InputEvent.Scrolled(-1.5f));
    }

    [Fact]
    public void NamesTheKeysAsTheLayoutPrintsThem()
    {
        Window window = _builder.Build();

        window.PumpEvents();

        _builder.Events.GetKeyName(Key.A).Should().Be("A");
        _builder.Events.GetKeyName(Key.Comma).Should().NotBeEmpty();
        _builder.Events.GetKeyName(Key.Escape).Should().BeEmpty();
        _builder.Events.GetKeyName(Key.Number1).Should().BeEmpty("every layout has its digits there, some on the second level");
    }

    [Fact]
    public void ShowsTheCursorAskedForOrNone()
    {
        Window window = _builder.Build();
        CursorShape first = window.Cursor;
        bool shownFirst = _builder.IsCursorShown;

        window.Cursor = CursorShape.Hidden;
        bool shownHidden = _builder.IsCursorShown;
        window.Cursor = CursorShape.Hand;

        first.Should().Be(CursorShape.Arrow);
        shownFirst.Should().BeTrue();
        shownHidden.Should().BeFalse();
        window.Cursor.Should().Be(CursorShape.Hand);
        _builder.IsCursorShown.Should().BeTrue();
    }

    [Fact]
    public void ACursorIsMadeFromAPictureAndShownLikeAnyOther()
    {
        Window window = _builder.Build();
        byte[] picture = new byte[16 * 8 * 4];
        Array.Fill(picture, (byte)255);

        CursorShape walk = window.AddCursor(picture, 16, 8, 3, 2);
        CursorShape look = window.AddCursor(picture, 16, 8, 0, 0);
        window.Cursor = look;
        window.Cursor = walk;
        Action wrongSize = () => window.AddCursor(picture, 16, 9, 0, 0);
        Action unknown = () => window.Cursor = look + 1;

        look.Should().NotBe(walk);
        window.Cursor.Should().Be(walk);
        wrongSize.Should().Throw<ArgumentException>();
        unknown.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void KeepsTextInTheSystemsClipboard()
    {
        Window window = _builder.Build();

        window.Clipboard = "Żółta ćma";

        window.Clipboard.Should().Be("Żółta ćma");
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
    public void KnowsWhetherItIsInFront()
    {
        Window window = _builder.Build();
        window.PumpEvents();
        bool first = window.IsInFront;

        _builder.PushWindowEvent(WindowEventID.FocusLost);
        window.PumpEvents();
        bool behind = window.IsInFront;
        _builder.PushWindowEvent(WindowEventID.FocusGained);
        window.PumpEvents();
        bool back = window.IsInFront;
        _builder.PushWindowEvent(WindowEventID.Minimized);
        window.PumpEvents();

        first.Should().BeTrue("a system that never says who has the keyboard leaves the window in front");
        behind.Should().BeFalse();
        back.Should().BeTrue();
        window.IsInFront.Should().BeFalse("nothing of it is seen");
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
