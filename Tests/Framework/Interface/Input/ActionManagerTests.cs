using System.Numerics;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input.Tests;

public sealed class ActionManagerTests : IDisposable
{
    private readonly ActionManagerTestsBuilder _builder = new ActionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AddsTheValuesOfTheBindingsThatAreDown()
    {
        _builder.Build();
        Tag move = _builder.Tag("Input.Move");

        _builder.Press(Key.W);
        _builder.Press(Key.D);
        _builder.Frame();

        _builder.Input.IsDown(move).Should().BeTrue();
        _builder.Input.GetVector(move).Should().Be(new Vector2(1, 1));
        _builder.Input.GetValue(move).Should().Be(1, "the value is the vector's first number");
    }

    [Fact]
    public void ScalesTheMousesMovementAndTheWheel()
    {
        _builder.Build();

        _builder.Point(0, 0);
        _builder.Point(20, 40);
        _builder.Scroll(2);
        _builder.Frame();

        _builder.Input.GetMovement(_builder.Tag("Input.Look")).Should().Be(new Vector2(10, 10));
        _builder.Input.GetVector(_builder.Tag("Input.Look")).Should().Be(Vector2.Zero, "the mouse is moved, not held");
        _builder.Input.IsDown(_builder.Tag("Input.Look")).Should().BeFalse("moving is no press");
        _builder.Input.GetMovement(_builder.Tag("Input.Zoom")).X.Should().Be(2);
        _builder.Frame();
        _builder.Input.GetMovement(_builder.Tag("Input.Look")).Should().Be(Vector2.Zero);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(240)]
    public void AStickHeldAndAMouseMovedGoAsFarAtEveryFrameRate(int rate)
    {
        _builder.Build();
        Tag look = _builder.Tag("Input.Look");
        _builder.Point(0, 0);
        _builder.Frame();
        _builder.Move(GamepadAxis.RightX, 1);
        float byStick = 0;
        for (int frame = 0; frame < rate; frame++)
        {
            _builder.Frame(1f / rate);
            byStick += _builder.Input.GetMovement(look).X;
        }

        _builder.Move(GamepadAxis.RightX, 0);
        float byMouse = 0;
        for (int frame = 1; frame <= rate; frame++)
        {
            _builder.Point(600f * frame / rate, 0);
            _builder.Frame(1f / rate);
            byMouse += _builder.Input.GetMovement(look).X;
        }

        byStick.Should().BeApproximately(2, 0.01f, "2 a second, as its binding says");
        byMouse.Should().BeApproximately(300, 0.01f, "half of the pixels it went");
    }

    [Fact]
    public void TellsPressedOnceAndReleasedWhenTheLastBindingComesUp()
    {
        _builder.Build();
        Tag use = _builder.Tag("Input.Use");

        _builder.Press(MouseButton.Left);
        _builder.Frame();
        _builder.Input.WasPressed(use).Should().BeTrue();
        _builder.Input.Events.ToArray().Should().Equal(new ActionEvent(use, ActionPhaseType.Pressed));

        _builder.Press(GamepadButton.South);
        _builder.Frame();
        _builder.Release(MouseButton.Left);
        _builder.Frame();
        _builder.Input.IsDown(use).Should().BeTrue("the pad's button still holds it");
        _builder.Input.Events.Length.Should().Be(0);

        _builder.Release(GamepadButton.South);
        _builder.Frame();
        _builder.Input.WasReleased(use).Should().BeTrue();
        _builder.Input.Events.ToArray().Should().Equal(new ActionEvent(use, ActionPhaseType.Released));
        _builder.Frame();
        _builder.Input.WasReleased(use).Should().BeFalse("a release lasts one frame");
    }

    [Fact]
    public void ATapWithinOneFrameIsPressedAndReleased()
    {
        _builder.Build();
        Tag interact = _builder.Tag("Input.Interact");

        _builder.Press(Key.E);
        _builder.Release(Key.E);
        _builder.Frame();

        _builder.Input.WasPressed(interact).Should().BeTrue();
        _builder.Input.WasReleased(interact).Should().BeTrue();
        _builder.Input.IsDown(interact).Should().BeFalse();
        _builder.Input.Events.ToArray().Should().Equal(
            new ActionEvent(interact, ActionPhaseType.Pressed),
            new ActionEvent(interact, ActionPhaseType.Released));
    }

    [Fact]
    public void AnActionHeldLongEnoughIsHeldAndOneLetGoSoonerIsTapped()
    {
        _builder.Build();
        Tag skip = _builder.Tag("Input.Skip");

        _builder.Press(Key.Space);
        _builder.Run(0.3f);
        _builder.Input.IsHeld(skip).Should().BeFalse();
        _builder.Input.GetHeldSeconds(skip).Should().BeApproximately(0.28f, 0.001f, "the seconds count from the frame after the press");

        int held = 0;
        for (int i = 0; i < 20; i++)
        {
            _builder.Frame();
            held += Count(skip, ActionPhaseType.Held);
        }

        held.Should().Be(1, "it is told once, as the hold is reached");
        _builder.Input.IsHeld(skip).Should().BeTrue();
        _builder.Release(Key.Space);
        _builder.Frame();
        Count(skip, ActionPhaseType.Tapped).Should().Be(0);
        Count(skip, ActionPhaseType.Released).Should().Be(1);

        _builder.Press(Key.Space);
        _builder.Run(0.2f);
        _builder.Release(Key.Space);
        _builder.Frame();
        Count(skip, ActionPhaseType.Tapped).Should().Be(1);
        Count(skip, ActionPhaseType.Released).Should().Be(1);
    }

    [Fact]
    public void TheGamepadsSticksAndTriggersDriveActions()
    {
        _builder.Build();
        Tag move = _builder.Tag("Input.Move");
        Tag skip = _builder.Tag("Input.Skip");

        _builder.Move(GamepadAxis.LeftY, -1);
        _builder.Move(GamepadAxis.RightTrigger, 0.8f);
        _builder.Frame();

        _builder.Input.GetVector(move).Should().Be(new Vector2(0, 1), "a stick pushed away reads up, as W does");
        _builder.Input.IsDown(move).Should().BeTrue();
        _builder.Input.IsDown(skip).Should().BeTrue("a trigger past half its travel is down");

        _builder.Move(GamepadAxis.RightTrigger, 0.3f);
        _builder.Move(GamepadAxis.LeftY, 0);
        _builder.Move(GamepadAxis.RightX, 0.5f);
        _builder.Frame();
        _builder.Input.IsDown(skip).Should().BeFalse();
        _builder.Input.GetValue(skip).Should().BeApproximately((0.3f - 0.05f) / 0.95f, 0.001f, "a trigger's value is read though it is not down");
        _builder.Input.IsDown(move).Should().BeFalse();
        _builder.Input.GetVector(_builder.Tag("Input.Look")).X.Should().BeApproximately(2 * (0.5f - 0.15f) / 0.85f, 0.001f);
    }

    [Fact]
    public void AContextLetsOnlyItsOwnActionsThrough()
    {
        _builder.Build();
        _builder.Input.PushContext(_builder.Tag("Input.Context.Hub"));

        _builder.Press(Key.E);
        _builder.Frame();

        _builder.Input.WasPressed(_builder.Tag("Input.NextPage")).Should().BeTrue();
        _builder.Input.WasPressed(_builder.Tag("Input.Interact")).Should().BeFalse();
        _builder.Input.IsRead(_builder.Tag("Input.Interact")).Should().BeFalse();
        _builder.Input.Context.Should().Be(_builder.Tag("Input.Context.Hub"));
    }

    [Fact]
    public void PushingAContextReleasesTheHeldActionsItBlocks()
    {
        _builder.Build();
        Tag move = _builder.Tag("Input.Move");
        _builder.Press(Key.W);
        _builder.Frame();

        _builder.Input.PushContext(_builder.Tag("Input.Context.Cutscene"));
        _builder.Frame();

        _builder.Input.WasReleased(move).Should().BeTrue();
        _builder.Input.GetVector(move).Should().Be(Vector2.Zero);
    }

    [Fact]
    public void PoppingTheInnermostContextGoesBackToTheOneUnderIt()
    {
        _builder.Build();
        Tag hub = _builder.Tag("Input.Context.Hub");
        Tag cutscene = _builder.Tag("Input.Context.Cutscene");
        _builder.Input.PushContext(hub);
        _builder.Input.PushContext(cutscene);
        _builder.Input.IsRead(_builder.Tag("Input.NextPage")).Should().BeFalse();

        _builder.Input.PopContext(cutscene);

        _builder.Input.IsRead(_builder.Tag("Input.NextPage")).Should().BeTrue();
        _builder.Input.Context.Should().Be(hub);
        _builder.Input.IsHeld(cutscene).Should().BeFalse();
    }

    [Fact]
    public void PushingAHeldContextAgainMakesItInnermostAndPoppingOneUnderLeavesTheInnermost()
    {
        _builder.Build();
        Tag hub = _builder.Tag("Input.Context.Hub");
        Tag cutscene = _builder.Tag("Input.Context.Cutscene");
        _builder.Input.PushContext(hub);
        _builder.Input.PushContext(cutscene);

        _builder.Input.PushContext(hub);
        _builder.Input.Context.Should().Be(hub);
        _builder.Input.Contexts.ToArray().Should().Equal(cutscene, hub);

        _builder.Input.PopContext(cutscene);
        _builder.Input.Context.Should().Be(hub);
        _builder.Input.Contexts.ToArray().Should().Equal(hub);
    }

    [Fact]
    public void OutsideEveryContextReadsOnlyTheWorldsActions()
    {
        _builder.Build();

        _builder.Press(Key.E);
        _builder.Frame();

        _builder.Input.WasPressed(_builder.Tag("Input.Interact")).Should().BeTrue();
        _builder.Input.WasPressed(_builder.Tag("Input.NextPage")).Should().BeFalse("only the hub reads it");
        _builder.Input.Context.IsNone.Should().BeTrue();
    }

    [Fact]
    public void WithoutAWorldEveryActionIsReadOutsideTheContexts()
    {
        _builder.WithMap(ActionManagerTestsBuilder.Map.Replace("\"world\": \"Input.Context.World\"", "\"world\": null", StringComparison.Ordinal));
        _builder.Build();

        _builder.Press(Key.E);
        _builder.Frame();

        _builder.Input.WasPressed(_builder.Tag("Input.Interact")).Should().BeTrue();
        _builder.Input.WasPressed(_builder.Tag("Input.NextPage")).Should().BeTrue();
    }

    [Fact]
    public void AContextTheMapLacksReadsNoAction()
    {
        _builder.Build();
        _builder.Input.PushContext(_builder.Game.Tags.Declare("Input.Context.Unknown"));

        _builder.Press(Key.Escape);
        _builder.Frame();

        _builder.Input.WasPressed(_builder.Tag("Input.Back")).Should().BeFalse();
    }

    [Fact]
    public void AnActionTheMapLacksIsNeverDown()
    {
        _builder.Build();
        Tag other = _builder.Game.Tags.Declare("Input.Other");

        _builder.Press(Key.E);
        _builder.Frame();

        _builder.Input.IsDown(other).Should().BeFalse();
        _builder.Input.WasPressed(Tag.None).Should().BeFalse();
        _builder.Input.GetVector(other).Should().Be(Vector2.Zero);
    }

    [Fact]
    public void HearsTheNextKeyPressedWhileListeningAndDrivesNoActionWithIt()
    {
        _builder.Build();

        _builder.Input.Listen();
        _builder.Press(Key.E);
        _builder.Frame();

        _builder.Input.Heard.Should().Be(InputBinding.OfKey(Key.E));
        _builder.Input.WasPressed(_builder.Tag("Input.Interact")).Should().BeFalse();
        _builder.Press(Key.Q);
        _builder.Frame();
        _builder.Input.Heard.Should().Be(InputBinding.OfKey(Key.E), "the first heard is kept until it listens again");
    }

    [Fact]
    public void ThePointerIsHiddenWhileAGamepadIsUsedAndComesBackWithTheMouse()
    {
        _builder.Build();
        _builder.Input.Pointer.Shape = CursorShape.Hand;
        CursorShape first = _builder.Input.Cursor;

        _builder.Press(GamepadButton.South);
        _builder.Frame();
        CursorShape withPad = _builder.Input.Cursor;
        _builder.Release(GamepadButton.South);
        _builder.Point(0, 0);
        _builder.Point(100, 0);
        _builder.Frame();

        first.Should().Be(CursorShape.Hand);
        withPad.Should().Be(CursorShape.Hidden);
        _builder.Input.Cursor.Should().Be(CursorShape.Hand);
    }

    [Fact]
    public void HearsWhatCameFirstInTheFrameAndNotAHeldKeysRepeat()
    {
        _builder.Build();
        _builder.Press(Key.W);
        _builder.Frame();
        _builder.Input.Listen();

        _builder.Press(Key.W);
        _builder.Scroll(1);
        _builder.Press(Key.Q);
        _builder.Press(Key.E);
        _builder.Frame();

        _builder.Input.Heard.Should().Be(InputBinding.OfScroll(Vector2.UnitX));
    }

    [Fact]
    public void HearsAButtonPressedAfterListeningBeganButNotAKeyHeldFromBefore()
    {
        _builder.Build();
        _builder.Press(Key.W);
        _builder.Frame();

        _builder.Input.Listen();
        _builder.Frame();
        _builder.Input.Heard.IsNone.Should().BeTrue("W was down before it listened");
        _builder.Press(GamepadButton.North);
        _builder.Frame();

        _builder.Input.Heard.Should().Be(InputBinding.OfGamepadButton(GamepadButton.North));
        _builder.Input.Listen();
        _builder.Press(MouseButton.Right);
        _builder.Frame();
        _builder.Input.Heard.Should().Be(InputBinding.OfMouseButton(MouseButton.Right));
    }

    [Fact]
    public void ReadsTheActionsAgainOnceItStopsListeningButNotAKeyHeldThenUntilItIsLetGo()
    {
        _builder.Build();
        Tag interact = _builder.Tag("Input.Interact");
        _builder.Input.Listen();
        _builder.Press(Key.E);
        _builder.Frame();

        _builder.Input.StopListening();
        _builder.Frame();
        _builder.Input.IsDown(interact).Should().BeFalse("the key heard waits to be let go");
        _builder.Input.IsListening.Should().BeFalse();
        _builder.Input.Heard.IsNone.Should().BeTrue();

        _builder.Release(Key.E);
        _builder.Frame();
        _builder.Press(Key.E);
        _builder.Frame();
        _builder.Input.WasPressed(interact).Should().BeTrue();
    }

    [Fact]
    public void KeysUnderAKeyboardCaptureAreLeftToIt()
    {
        _builder.Build();
        _builder.Input.CaptureKeyboard(true);

        _builder.Press(Key.E);
        _builder.Press(MouseButton.Left);
        _builder.Frame();

        _builder.Input.IsDown(_builder.Tag("Input.Interact")).Should().BeFalse();
        _builder.Input.IsDown(_builder.Tag("Input.Use")).Should().BeTrue();
    }

    [Fact]
    public void MouseButtonsAndTheWheelOverTheInterfaceAreLeftToIt()
    {
        _builder.Build();
        _builder.Input.Pointer.TellOver(true);

        _builder.Press(MouseButton.Left);
        _builder.Scroll(1);
        _builder.Press(Key.E);
        _builder.Frame();

        _builder.Input.IsDown(_builder.Tag("Input.Use")).Should().BeFalse();
        _builder.Input.GetMovement(_builder.Tag("Input.Zoom")).X.Should().Be(0);
        _builder.Input.IsDown(_builder.Tag("Input.Interact")).Should().BeTrue();
    }

    [Fact]
    public void FollowsTheDeviceLastUsedForAnAction()
    {
        _builder.Build();
        _builder.Input.Device.Should().Be(InputDeviceType.Keyboard);

        _builder.Press(GamepadButton.South);
        _builder.Frame();
        _builder.Input.Device.Should().Be(InputDeviceType.Gamepad);

        _builder.Release(GamepadButton.South);
        _builder.Point(0, 0);
        _builder.Point(15, 5);
        _builder.Frame();
        _builder.Input.Device.Should().Be(InputDeviceType.Keyboard, "moving the mouse is using it");
    }

    [Fact]
    public void ReadsTheMapAgainWhenItsFileChanges()
    {
        _builder.Build();
        Tag interact = _builder.Tag("Input.Interact");
        int version = _builder.Input.MapVersion;

        string changed = ActionManagerTestsBuilder.Map.Replace("\"Input.Interact\", \"bindings\": [ { \"key\": \"E\" }", "\"Input.Interact\", \"bindings\": [ { \"key\": \"F\" }", StringComparison.Ordinal);
        _builder.Game.Engine.Resources.WriteText(ActionManagerTestsBuilder.MapPath, changed);
        _builder.Frame();
        _builder.Press(Key.F);
        _builder.Frame();

        _builder.Input.WasPressed(interact).Should().BeTrue();
        _builder.Input.MapVersion.Should().BeGreaterThan(version);
    }

    [Fact]
    public void AGameWithoutAMapHasNoActions()
    {
        _builder.WithMap(null);
        _builder.Build();

        _builder.Press(Key.E);
        _builder.Frame();

        ReadOnlySpan<ActionBindings> actions = _builder.Input.Map.Actions.ToArray();
        actions.Length.Should().Be(0);
        _builder.Input.Events.Length.Should().Be(0);
    }

    [Fact]
    public void TheGameReadsTheActionsFirstInTheFrame()
    {
        _builder.Build();

        _builder.Frame();

        _builder.Game.Frame.Profile.GetName(0).Should().Be("Input");
    }

    [Fact]
    public void AGameWithoutAnInterfaceHasNoActions()
    {
        _builder.WithoutInterface();
        _builder.Build();

        _builder.Frame();

        _builder.Game.Input.Should().BeNull();
        _builder.Game.Frame.Profile.GetName(0).Should().NotBe("Input");
    }

    [Fact]
    public void CountsWhatItReads()
    {
        _builder.Build();
        _builder.Input.PushContext(_builder.Tag("Input.Context.Hub"));
        _builder.Press(Key.E);
        _builder.Frame();

        InputStatistics statistics = new InputStatistics();
        _builder.Input.GetStatistics(ref statistics);

        statistics.Actions.Should().Be(9);
        statistics.Bindings.Should().Be(17);
        statistics.Contexts.Should().Be(3);
        statistics.ContextsHeld.Should().Be(1);
        statistics.Events.Should().Be(1);
    }

    private int Count(Tag action, ActionPhaseType phase)
    {
        int count = 0;
        ReadOnlySpan<ActionEvent> events = _builder.Input.Events;
        for (int i = 0; i < events.Length; i++)
        {
            if (events[i].Action == action && events[i].Phase == phase)
            {
                count++;
            }
        }

        return count;
    }

    [Theory]
    [InlineData("push")]
    [InlineData("pop")]
    [InlineData("capture")]
    [InlineData("start")]
    public void AKeyHeldBeforeItsActionIsReadIsDownButNotPressedUntilItWasLetGo(string change)
    {
        _builder.Build();
        Tag hub = _builder.Tag("Input.Context.Hub");
        Tag action = _builder.Tag("Input.Interact");
        if (change == "push")
        {
            action = _builder.Tag("Input.NextPage");
        }
        else if (change == "pop")
        {
            _builder.Input.PushContext(hub);
        }
        else if (change == "capture")
        {
            _builder.Input.CaptureKeyboard(true);
        }
        else
        {
            _builder.Input.PushContext(_builder.Tag("Input.Context.Cutscene"));
        }

        _builder.Press(Key.E);
        _builder.Frame();
        switch (change)
        {
            case "push":
                _builder.Input.PushContext(hub);
                break;
            case "pop":
                _builder.Input.PopContext(hub);
                break;
            case "capture":
                _builder.Input.CaptureKeyboard(false);
                break;
            default:
                _builder.Input.PopContext(_builder.Tag("Input.Context.Cutscene"));
                break;
        }

        int presses = 0;
        bool down = false;
        for (int i = 0; i < 5; i++)
        {
            _builder.Frame();
            down = _builder.Input.IsDown(action);
            presses += CountEvents(action);
        }

        _builder.Release(Key.E);
        _builder.Frame();
        presses += CountEvents(action);
        bool released = _builder.Input.IsDown(action);
        _builder.Press(Key.E);
        _builder.Frame();

        down.Should().BeTrue("the key is down");
        released.Should().BeFalse();
        presses.Should().Be(0, "nothing befell the action while it was quiet");
        _builder.Input.WasPressed(action).Should().BeTrue();
    }

    [Fact]
    public void AHoldAndATapNeedAPressOfTheirOwn()
    {
        _builder.Build();
        Tag skip = _builder.Tag("Input.Skip");
        Tag hub = _builder.Tag("Input.Context.Hub");
        _builder.Input.PushContext(hub);
        _builder.Press(Key.Space);
        _builder.Frame();

        _builder.Input.PopContext(hub);
        _builder.Run(1);
        bool held = _builder.Input.IsHeld(skip);
        _builder.Release(Key.Space);
        _builder.Frame();

        held.Should().BeFalse();
        CountEvents(skip).Should().Be(0);
    }

    [Fact]
    public void AHeldMoveGoesOnThroughAPushAndAPop()
    {
        _builder.Build();
        Tag move = _builder.Tag("Input.Move");
        Tag hub = _builder.Tag("Input.Context.Hub");
        _builder.Press(Key.W);
        _builder.Frame();
        _builder.Input.PushContext(hub);
        _builder.Frame();

        _builder.Input.PopContext(hub);
        _builder.Frame();

        _builder.Input.GetVector(move).Should().Be(new Vector2(0, 1));
        _builder.Input.IsDown(move).Should().BeTrue();
        _builder.Input.WasPressed(move).Should().BeFalse();
    }

    [Fact]
    public void ThePressThatPushedAContextIsSpentForTheRestOfTheFrame()
    {
        _builder.Build();
        Tag back = _builder.Tag("Input.Back");
        _builder.Press(Key.Escape);
        _builder.Frame();

        bool before = _builder.Input.WasPressed(back);
        _builder.Input.PushContext(_builder.Tag("Input.Context.Hub"));

        before.Should().BeTrue();
        _builder.Input.WasPressed(back).Should().BeFalse("the hub reads Back too, and would close at once");
        _builder.Input.IsDown(back).Should().BeTrue();
    }

    [Fact]
    public void AMousePressBelongsToWhereItBeganUntilItIsLetGo()
    {
        _builder.Build();
        Tag use = _builder.Tag("Input.Use");
        _builder.Input.Pointer.TellOver(true);
        _builder.Press(MouseButton.Left);
        _builder.Frame();
        _builder.Input.Pointer.TellOver(false);
        _builder.Frame();
        bool slidOff = _builder.Input.IsDown(use);
        _builder.Release(MouseButton.Left);
        _builder.Frame();

        _builder.Press(MouseButton.Left);
        _builder.Frame();
        int presses = CountEvents(use);
        _builder.Input.Pointer.TellOver(true);
        _builder.Frame();
        bool across = _builder.Input.IsDown(use);
        _builder.Input.Pointer.TellOver(false);
        _builder.Frame();
        presses += CountEvents(use);

        slidOff.Should().BeFalse("the press was the interface's");
        across.Should().BeTrue("the press is the world's");
        presses.Should().Be(1);
    }

    [Fact]
    public void TwoThatTakeTheMouseOrTheKeyboardLetGoEachForItself()
    {
        _builder.Build();
        _builder.Input.CaptureKeyboard(true);
        _builder.Input.CaptureKeyboard(true);
        _builder.Input.Pointer.TellOver(true);
        _builder.Input.Pointer.TellOver(true);

        _builder.Input.CaptureKeyboard(false);
        _builder.Input.Pointer.TellOver(false);
        bool stillKeys = _builder.Input.KeyboardCaptured;
        bool stillOver = _builder.Input.Pointer.IsOverInterface;
        _builder.Input.CaptureKeyboard(false);
        _builder.Input.Pointer.TellOver(false);

        stillKeys.Should().BeTrue();
        stillOver.Should().BeTrue();
        _builder.Input.KeyboardCaptured.Should().BeFalse();
        _builder.Input.Pointer.IsOverInterface.Should().BeFalse();
    }

    private int CountEvents(Tag action)
    {
        int count = 0;
        ReadOnlySpan<ActionEvent> events = _builder.Input.Events;
        for (int i = 0; i < events.Length; i++)
        {
            if (events[i].Action == action)
            {
                count++;
            }
        }

        return count;
    }

    [Fact]
    public void ANudgedMouseOrOneMovedWhileTheGamepadIsHeldIsNotUsed()
    {
        _builder.Build();
        _builder.Point(100, 100);
        _builder.Press(GamepadButton.South);
        _builder.Frame();
        InputDeviceType pressed = _builder.Input.Device;

        _builder.Point(200, 100);
        _builder.Frame();
        InputDeviceType held = _builder.Input.Device;
        _builder.Release(GamepadButton.South);
        _builder.Frame();
        _builder.Point(201, 100);
        _builder.Frame();
        InputDeviceType nudged = _builder.Input.Device;
        _builder.Point(206, 100);
        _builder.Frame();
        _builder.Point(212, 100);
        _builder.Frame();

        pressed.Should().Be(InputDeviceType.Gamepad);
        held.Should().Be(InputDeviceType.Gamepad);
        nudged.Should().Be(InputDeviceType.Gamepad);
        _builder.Input.Device.Should().Be(InputDeviceType.Keyboard, "the mouse was moved on");
    }

    [Fact]
    public void TheGamepadUsedLastDrivesTheActions()
    {
        _builder.Build();
        _builder.Connect(0);
        _builder.Connect(1);
        Tag use = _builder.Tag("Input.Use");

        _builder.Press(GamepadButton.South, 1);
        _builder.Frame();
        bool second = _builder.Input.WasPressed(use);
        _builder.Release(GamepadButton.South, 1);
        _builder.Frame();
        _builder.Press(GamepadButton.South, 0);
        _builder.Frame();

        second.Should().BeTrue();
        _builder.Input.WasPressed(use).Should().BeTrue();
    }

    [Fact]
    public void AnAxisIsDownPastTheTravelOfItsBinding()
    {
        _builder.WithMap("""
            { "actions": [ { "id": "Input.Light", "bindings": [ { "axis": "LeftTrigger", "travel": 0.2 } ] }, { "id": "Input.Heavy", "bindings": [ { "axis": "LeftTrigger" } ] } ] }
            """);
        _builder.Build();

        _builder.Move(GamepadAxis.LeftTrigger, 0.4f);
        _builder.Frame();

        _builder.Input.IsDown(_builder.Tag("Input.Light")).Should().BeTrue();
        _builder.Input.IsDown(_builder.Tag("Input.Heavy")).Should().BeFalse();
    }

    [Theory]
    [InlineData(GamepadAxis.LeftTrigger, BindingKindType.GamepadAxis)]
    [InlineData(GamepadAxis.RightY, BindingKindType.GamepadStick)]
    public void HearsATriggerOrAStickOnceItIsPushedAnewAndLeavesItQuietUntilItIsBack(GamepadAxis axis, BindingKindType kind)
    {
        _builder.Build();
        _builder.Move(axis, 1);
        _builder.Frame();
        _builder.Input.Listen();
        _builder.Frame();
        bool heldBefore = _builder.Input.Heard.IsNone;

        _builder.Move(axis, 0);
        _builder.Frame();
        _builder.Move(axis, 0.9f);
        _builder.Frame();
        InputBinding heard = _builder.Input.Heard;
        _builder.Input.StopListening();
        _builder.Frame();
        Vector2 looked = _builder.Input.GetVector(_builder.Tag("Input.Look"));

        heldBefore.Should().BeTrue();
        heard.Kind.Should().Be(kind);
        looked.Should().Be(Vector2.Zero);
    }

    [Fact]
    public void HearsTheWheel()
    {
        _builder.Build();
        _builder.Input.Listen();
        _builder.Frame();

        _builder.Scroll(1);
        _builder.Frame();

        _builder.Input.Heard.Kind.Should().Be(BindingKindType.Scroll);
    }

    [Fact]
    public void AGameWhoseMapCannotBeReadDoesNotStart()
    {
        _builder.WithMap("{ not json");

        Action start = Start;

        start.Should().Throw<ResourceException>().WithMessage("*" + ActionManagerTestsBuilder.MapPath + "*");
    }

    [Theory]
    [InlineData("{ \"actions\": [ { \"id\": \"Inp")]
    [InlineData("{}")]
    public void AMapSavedHalfWhilePlayingLeavesTheActionsAsTheyWere(string half)
    {
        _builder.Build();

        _builder.Game.Engine.Resources.WriteText(ActionManagerTestsBuilder.MapPath, half);
        _builder.Frame();
        _builder.Press(Key.E);
        _builder.Frame();

        _builder.Input.WasPressed(_builder.Tag("Input.Interact")).Should().BeTrue();
        _builder.Warnings().Should().Contain("stay as they were");
    }

    [Fact]
    public void AContextTheMapLacksIsToldOnce()
    {
        _builder.Build();
        Tag lacking = _builder.Game.Tags.Declare("Input.Context.Missing");

        _builder.Input.PushContext(lacking);
        _builder.Input.PopContext(lacking);
        _builder.Input.PushContext(lacking);

        _builder.Warnings().Split("Input.Context.Missing").Length.Should().Be(2);
    }

    private void Start()
    {
        _builder.Build();
    }
}
