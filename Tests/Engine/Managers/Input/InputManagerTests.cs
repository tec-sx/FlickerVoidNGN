using System.Numerics;
using System.Runtime.CompilerServices;

using Straylight.Engine.Managers.Input;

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
    public void CollectsTheFramesTypedText()
    {
        InputManager input = _builder.Build();

        input.Events.Add(InputEvent.TextTyped('h'));
        input.Events.Add(InputEvent.TextTyped('i'));
        input.BeginFrame();
        string typed = input.TypedText.ToString();
        input.EndFrame();

        typed.Should().Be("hi");
        input.TypedText.Length.Should().Be(0);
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

        input.Events.ConnectGamepad(1, "Pad");
        input.Events.Add(InputEvent.GamepadButtonDown(1, GamepadButton.South));
        input.Events.Add(InputEvent.GamepadAxisMoved(1, GamepadAxis.LeftX, 0.6f));
        input.Events.Add(InputEvent.GamepadAxisMoved(1, GamepadAxis.LeftY, -0.1f));
        input.BeginFrame();

        input.Gamepads.Length.Should().Be(1);
        input.Gamepads[0].Index.Should().Be(1);
        input.Gamepads[0].Name.Should().Be("Pad");
        input.WasPressed(GamepadButton.South, 1).Should().BeTrue();
        input.IsDown(GamepadButton.South, 1).Should().BeTrue();
        input.IsDown(GamepadButton.South, 0).Should().BeFalse();
        input.GetAxis(GamepadAxis.LeftX, 1).Should().BeApproximately(0.5f, 0.0001f);
        input.GetAxis(GamepadAxis.LeftY, 1).Should().Be(0);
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
    public void ApplyingAFramesEventsAllocatesNothing()
    {
        InputManager input = _builder.Build();
        input.Events.Add(InputEvent.KeyDown(Key.A));
        input.BeginFrame();
        input.EndFrame();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int frame = 0; frame < 100; frame++)
        {
            input.Events.Add(InputEvent.KeyUp(Key.A));
            input.Events.Add(InputEvent.KeyDown(Key.A));
            input.Events.Add(InputEvent.MouseMoved(frame, frame));
            input.Events.Add(InputEvent.TextTyped('a'));
            input.BeginFrame();
            input.EndFrame();
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        allocated.Should().Be(0);
    }

    [Fact]
    public void AnEventIsTwelveBytesAndKeysAndButtonsKeepSdlsNumbers()
    {
        int size = Unsafe.SizeOf<InputEvent>();

        size.Should().Be(12);
        ((int)Key.A).Should().Be(4);
        ((int)Key.Escape).Should().Be(41);
        ((int)Key.SuperRight).Should().Be(231);
        ((int)MouseButton.Right).Should().Be(3);
        ((int)GamepadButton.DPadRight).Should().Be(14);
    }
}
