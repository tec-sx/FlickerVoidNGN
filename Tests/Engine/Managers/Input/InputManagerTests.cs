using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Tests;

namespace Straylight.Engine.Managers.Input.Tests;

public class InputManagerTests
{
    private readonly InputManagerTestsBuilder _builder = new InputManagerTestsBuilder();

    [Fact]
    public void APressLastsOneFrameWhileTheKeyStaysDown()
    {
        InputManager input = _builder.Build();

        input.Events.Add(InputEvent.KeyDown(Key.Space));
        input.BeginFrame();
        bool pressedFirst = input.WasPressed(Key.Space);
        input.EndFrame();
        input.BeginFrame();
        bool pressedSecond = input.WasPressed(Key.Space);

        pressedFirst.Should().BeTrue();
        pressedSecond.Should().BeFalse();
        input.IsDown(Key.Space).Should().BeTrue();
    }

    [Fact]
    public void RepeatsWhileHeldAreNotNewPresses()
    {
        InputManager input = _builder.WithKeyHeld(Key.W).Build();

        input.Events.Add(InputEvent.KeyDown(Key.W));
        input.BeginFrame();

        input.WasPressed(Key.W).Should().BeFalse();
        input.IsDown(Key.W).Should().BeTrue();
        input.FrameEvents.ToArray().Should().Equal(InputEvent.KeyDown(Key.W));
    }

    [Fact]
    public void AReleaseLastsOneFrame()
    {
        InputManager input = _builder.WithKeyHeld(Key.E).Build();

        input.Events.Add(InputEvent.KeyUp(Key.E));
        input.BeginFrame();
        bool releasedFirst = input.WasReleased(Key.E);
        input.EndFrame();
        input.BeginFrame();
        bool releasedSecond = input.WasReleased(Key.E);

        releasedFirst.Should().BeTrue();
        releasedSecond.Should().BeFalse();
        input.IsDown(Key.E).Should().BeFalse();
    }

    [Fact]
    public void ATapWithinOneFrameStillCountsAsAPress()
    {
        InputManager input = _builder.Build();

        input.Events.Add(InputEvent.ButtonDown(MouseButton.Left));
        input.Events.Add(InputEvent.ButtonUp(MouseButton.Left));
        input.BeginFrame();

        input.WasPressed(MouseButton.Left).Should().BeTrue();
        input.WasReleased(MouseButton.Left).Should().BeTrue();
        input.IsDown(MouseButton.Left).Should().BeFalse();
    }

    [Fact]
    public void KeysFarApartAreKeptApart()
    {
        InputManager input = _builder.Build();

        input.Events.Add(InputEvent.KeyDown(Key.SuperRight));
        input.Events.Add(InputEvent.KeyDown(Key.A));
        input.BeginFrame();

        input.IsDown(Key.SuperRight).Should().BeTrue();
        input.IsDown(Key.A).Should().BeTrue();
        input.IsDown(Key.B).Should().BeFalse();
        input.IsDown(Key.Menu).Should().BeFalse();
    }

    [Fact]
    public void MouseMovementAndScrollingAddUpOverAFrame()
    {
        InputManager input = _builder.WithMouseAt(10, 10).Build();

        input.Events.Add(InputEvent.MouseMoved(15, 12));
        input.Events.Add(InputEvent.MouseMoved(20, 20));
        input.Events.Add(InputEvent.Scrolled(1));
        input.Events.Add(InputEvent.Scrolled(2));
        input.BeginFrame();

        Vector2 end = new Vector2(20, 20);
        Vector2 delta = new Vector2(10, 10);
        input.MousePosition.Should().Be(end);
        input.MouseDelta.Should().Be(delta);
        input.ScrollDelta.Should().Be(3);
    }

    [Fact]
    public void TheFirstMouseEventSetsThePointersPlaceAndMovesNothing()
    {
        InputManager input = _builder.Build();

        input.Events.Add(InputEvent.MouseMoved(640, 360));
        input.BeginFrame();
        Vector2 first = input.MouseDelta;
        input.EndFrame();
        input.Events.Add(InputEvent.MouseMoved(650, 355));
        input.BeginFrame();

        first.Should().Be(Vector2.Zero, "nobody moved the pointer from the corner to where it was found");
        input.MousePosition.Should().Be(new Vector2(650, 355));
        input.MouseDelta.Should().Be(new Vector2(10, -5));
    }

    [Fact]
    public void TheFirstMouseEventAfterFocusWasLostMovesNothing()
    {
        InputManager input = _builder.WithMouseAt(10, 10).Build();

        input.Events.Add(InputEvent.FocusLost());
        input.Events.Add(InputEvent.MouseMoved(500, 400));
        input.Events.Add(InputEvent.MouseMoved(503, 400));
        input.BeginFrame();

        input.MousePosition.Should().Be(new Vector2(503, 400));
        input.MouseDelta.Should().Be(new Vector2(3, 0), "the pointer came back elsewhere, and only what it moved since counts");
    }

    [Fact]
    public void EndFrameClearsMovementButKeepsThePosition()
    {
        InputManager input = _builder.Build();
        input.Events.Add(InputEvent.MouseMoved(5, 5));
        input.Events.Add(InputEvent.Scrolled(1));
        input.BeginFrame();

        input.EndFrame();

        Vector2 position = new Vector2(5, 5);
        input.MousePosition.Should().Be(position);
        input.MouseDelta.Should().Be(Vector2.Zero);
        input.ScrollDelta.Should().Be(0);
    }

    [Fact]
    public void TellsTheFramesEventsInTheirOrderAndForgetsThemAtItsEnd()
    {
        InputManager input = _builder.Build();
        InputEvent[] typed = new InputEvent[]
        {
            InputEvent.TextTyped('h'),
            InputEvent.KeyDown(Key.Backspace),
            InputEvent.TextTyped(0x1F600),
            InputEvent.ButtonDown(MouseButton.Left, 2),
        };
        foreach (InputEvent item in typed)
        {
            input.Events.Add(item);
        }

        input.BeginFrame();
        input.Events.Add(InputEvent.KeyUp(Key.Backspace));
        InputEvent[] first = input.FrameEvents.ToArray();
        input.EndFrame();
        InputEvent[] between = input.FrameEvents.ToArray();
        input.BeginFrame();

        first.Should().Equal(typed);
        first[2].Code.Should().Be(0x1F600, "a character past the first 65,536 is one event, not two halves");
        between.Should().BeEmpty();
        input.FrameEvents.ToArray().Should().Equal(InputEvent.KeyUp(Key.Backspace));
    }

    [Fact]
    public void LosingFocusReleasesEverythingHeld()
    {
        InputManager input = _builder.WithKeyHeld(Key.ShiftLeft).WithButtonHeld(MouseButton.Right).Build();

        input.Events.Add(InputEvent.FocusLost());
        input.BeginFrame();

        input.IsDown(Key.ShiftLeft).Should().BeFalse();
        input.IsDown(MouseButton.Right).Should().BeFalse();
        input.WasReleased(Key.ShiftLeft).Should().BeTrue();
        input.WasReleased(MouseButton.Right).Should().BeTrue();
    }

    [Fact]
    public void ReadsAGamepadsButtonsAndSticks()
    {
        InputManager input = _builder.Build();
        input.GamepadDeadZone = 0.2f;

        input.Events.ConnectGamepad(1, "Pad", GamepadKind.PlayStation);
        input.Events.Add(InputEvent.GamepadButtonDown(1, GamepadButton.South));
        input.Events.Add(InputEvent.GamepadAxisMoved(1, GamepadAxis.LeftX, 0.6f));
        input.Events.Add(InputEvent.GamepadAxisMoved(1, GamepadAxis.LeftY, -0.1f));
        input.BeginFrame();

        input.Gamepads.Length.Should().Be(1);
        input.Gamepads[0].Index.Should().Be(1);
        input.Gamepads[0].Name.Should().Be("Pad");
        input.Gamepads[0].Kind.Should().Be(GamepadKind.PlayStation);
        input.WasPressed(GamepadButton.South, 1).Should().BeTrue();
        input.IsDown(GamepadButton.South, 1).Should().BeTrue();
        input.IsDown(GamepadButton.South, 0).Should().BeFalse();
        input.GetAxis(GamepadAxis.LeftX, 1).Should().BeApproximately(0.5f, 0.0001f);
        input.GetAxis(GamepadAxis.LeftY, 1).Should().Be(0);
    }

    [Theory]
    [InlineData(5f)]
    [InlineData(8f)]
    [InlineData(15f)]
    [InlineData(30f)]
    [InlineData(45f)]
    [InlineData(200f)]
    public void AStickPushedFullyKeepsItsDirectionAndReadsOne(float degrees)
    {
        InputManager input = _builder.Build();
        float radians = degrees * MathF.PI / 180;
        float x = MathF.Cos(radians);
        float y = MathF.Sin(radians);

        input.Events.ConnectGamepad(0, "Pad");
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.LeftX, x));
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.LeftY, y));
        input.BeginFrame();
        Vector2 stick = input.GetStick(GamepadStick.Left, 0);

        stick.Length().Should().BeApproximately(1, 0.0001f, "a full push is full speed whichever way");
        stick.X.Should().BeApproximately(x, 0.0001f);
        stick.Y.Should().BeApproximately(y, 0.0001f);
    }

    [Fact]
    public void AStickReadsNothingInsideItsRoundDeadZoneAndSpreadsTheRestOverTheWholeRange()
    {
        InputManager input = _builder.Build();
        input.GamepadDeadZone = 0.2f;

        input.Events.ConnectGamepad(0, "Pad");
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.RightX, 0.12f));
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.RightY, 0.12f));
        input.BeginFrame();
        Vector2 resting = input.GetStick(GamepadStick.Right, 0);
        input.EndFrame();
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.RightX, 0.36f));
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.RightY, 0.48f));
        input.BeginFrame();
        Vector2 half = input.GetStick(GamepadStick.Right, 0);
        input.EndFrame();
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.RightX, 1));
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.RightY, 1));
        input.BeginFrame();
        Vector2 corner = input.GetStick(GamepadStick.Right, 0);

        resting.Should().Be(Vector2.Zero, "0.17 from the middle is inside a dead zone of 0.2");
        half.Length().Should().BeApproximately(0.5f, 0.0001f, "0.6 from the middle is half way from 0.2 to 1");
        half.X.Should().BeApproximately(0.3f, 0.0001f);
        half.Y.Should().BeApproximately(0.4f, 0.0001f);
        corner.Length().Should().BeApproximately(1, 0.0001f, "a square gate's corner is held at 1");
        input.GetStick(GamepadStick.Left, 0).Should().Be(Vector2.Zero);
        input.GetStick(GamepadStick.Right, 9).Should().Be(Vector2.Zero);
    }

    [Fact]
    public void ATriggerHasASmallerDeadZoneOfItsOwn()
    {
        InputManager input = _builder.Build();

        input.Events.ConnectGamepad(0, "Pad");
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.LeftTrigger, 0.1f));
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.RightTrigger, 0.04f));
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.LeftX, 0.1f));
        input.BeginFrame();

        input.TriggerDeadZone.Should().Be(0.05f);
        input.GetAxis(GamepadAxis.LeftTrigger, 0).Should().BeApproximately(0.05f / 0.95f, 0.0001f, "a light pull past 0.05 already counts");
        input.GetAxis(GamepadAxis.RightTrigger, 0).Should().Be(0);
        input.GetAxis(GamepadAxis.LeftX, 0).Should().Be(0, "a stick's single axis keeps the stick's 0.15");
    }

    [Theory]
    [InlineData(-1f, 0f)]
    [InlineData(0.3f, 0.3f)]
    [InlineData(5f, 0.9f)]
    [InlineData(float.NaN, 0.15f)]
    [InlineData(float.PositiveInfinity, 0.15f)]
    public void HoldsTheDeadZonesInsideWhatAStickCanGive(float asked, float held)
    {
        InputManager input = _builder.Build();

        input.GamepadDeadZone = asked;
        input.TriggerDeadZone = asked;

        input.GamepadDeadZone.Should().Be(held);
        float trigger = held;
        if (!float.IsFinite(asked))
        {
            trigger = 0.05f;
        }

        input.TriggerDeadZone.Should().Be(trigger, "a number that is none leaves the dead zone as it was");
    }

    [Fact]
    public void AGamepadThatGoesAwayLetsGoOfItsButtons()
    {
        InputManager input = _builder.Build();
        input.Events.ConnectGamepad(0, "Pad");
        input.Events.Add(InputEvent.GamepadButtonDown(0, GamepadButton.Start));
        input.Events.Add(InputEvent.GamepadAxisMoved(0, GamepadAxis.RightTrigger, 1));
        input.BeginFrame();
        input.EndFrame();

        input.Events.Add(InputEvent.GamepadDisconnected(0));
        input.BeginFrame();

        input.Gamepads.Length.Should().Be(0);
        input.IsDown(GamepadButton.Start, 0).Should().BeFalse();
        input.WasReleased(GamepadButton.Start, 0).Should().BeTrue();
        input.GetAxis(GamepadAxis.RightTrigger, 0).Should().Be(0);
    }

    [Fact]
    public void NamesAKeyAsTheKeyboardsLayoutPrintsIt()
    {
        InputManager input = _builder.Build();
        int before = input.KeyNamesVersion;

        input.Events.NameKey(Key.Q, "A");
        int named = input.KeyNamesVersion;
        input.Events.NameKey(Key.Q, "A");

        input.GetKeyName(Key.Q).Should().Be("A", "a French keyboard prints A where the American one prints Q");
        input.GetKeyName(Key.Escape).Should().BeEmpty("the layout prints no character on it");
        named.Should().NotBe(before);
        input.KeyNamesVersion.Should().Be(named, "the layout said the same again");
    }

    [Fact]
    public void ApplyingAFramesEventsAllocatesNothing()
    {
        InputManager input = _builder.Build();
        input.Events.Add(InputEvent.KeyDown(Key.A));
        input.BeginFrame();
        input.EndFrame();

        long allocated = Allocations.Least(() =>
        {
            for (int frame = 0; frame < 100; frame++)
            {
                input.Events.Add(InputEvent.KeyUp(Key.A));
                input.Events.Add(InputEvent.KeyDown(Key.A));
                input.Events.Add(InputEvent.MouseMoved(frame, frame));
                input.Events.Add(InputEvent.TextTyped('a'));
                input.BeginFrame();
                input.EndFrame();
            }
        });

        allocated.Should().Be(0);
    }

    [Fact]
    public void AnEventIsSixteenBytesAndKeysAndButtonsKeepSdlsNumbers()
    {
        int size = Unsafe.SizeOf<InputEvent>();

        size.Should().Be(16);
        ((int)Key.A).Should().Be(4);
        ((int)Key.Escape).Should().Be(41);
        ((int)Key.SuperRight).Should().Be(231);
        ((int)MouseButton.Right).Should().Be(3);
        ((int)GamepadButton.DPadRight).Should().Be(14);
    }

#if DEBUG
    [Fact]
    public void BeginsAFrameOnTheMainThreadOnlyInDevelopmentBuilds()
    {
        InputManager input = _builder.Build();
        Exception? thrown = null;

        Thread other = new Thread(() => thrown = Record.Exception(() => input.BeginFrame()));
        other.Start();
        other.Join();

        thrown.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("This is called on the main thread only.");
    }
#endif

    [Fact]
    public void KeepsAllOfALongTextTypedInOneFrame()
    {
        InputManager input = _builder.Build();
        for (int index = 0; index < 300; index++)
        {
            input.Events.Add(InputEvent.TextTyped((char)('a' + (index % 26))));
        }

        input.BeginFrame();

        input.FrameEvents.Length.Should().Be(300, "an input method may commit a long text at once");
        input.FrameEvents[299].Code.Should().Be('n');
    }
}
