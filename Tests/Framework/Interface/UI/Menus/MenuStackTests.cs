using System;
using AwesomeAssertions;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Menus;

/// <summary>Menus open one over another: the top one is read, each holds its input context, and the game pauses while one holds a reason.</summary>
public sealed class MenuStackTests
{
    [Fact]
    public void AnOpenMenuLiesOverTheHudHoldsItsContextAndIsTold()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();

        menus.Open(hub);
        bool heldAtOnce = builder.Game.Game.Input!.IsHeldContext(builder.MenuContext);
        builder.Game.Frame();

        heldAtOnce.Should().BeTrue();
        menus.Top.Should().BeSameAs(hub);
        menus.IsAnyOpen.Should().BeTrue();
        hub.IsOpen.Should().BeTrue();
        builder.Game.UI.Layers.GetOrder(hub.View).Should().Be(LayerStack.MenuOrder);
        menus.Events.Length.Should().Be(1);
        menus.Events[0].Menu.Should().BeSameAs(hub);
        menus.Events[0].Type.Should().Be(MenuEventType.Opened);
        builder.Game.Frame();
        menus.Events.Length.Should().Be(0, "each frame tells what happened since the last");
    }

    [Fact]
    public void ClosingAMenuTakesItOffLetsItsContextGoAndIsTold()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);
        builder.Game.Frame();

        menus.Close(hub);
        builder.Game.Frame();

        hub.IsOpen.Should().BeFalse();
        menus.IsAnyOpen.Should().BeFalse();
        menus.Top.Should().BeNull();
        builder.Game.UI.Layers.Contains(hub.View).Should().BeFalse();
        builder.Game.Game.Input!.IsHeldContext(builder.MenuContext).Should().BeFalse();
        menus.Events[0].Type.Should().Be(MenuEventType.Closed);
    }

    [Fact]
    public void OnlyTheTopMenuIsReadAndAMenuUnderItKeepsItsContext()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        Menu pause = builder.Single("Pause", new ButtonsModel());
        menus.Open(hub);
        menus.Open(pause);
        builder.Game.Frame();
        int order = builder.Game.UI.Layers.GetOrder(pause.View);

        builder.Tap(Key.Escape);

        order.Should().Be(LayerStack.MenuOrder + 1);
        pause.IsOpen.Should().BeFalse("Back closed the top menu");
        hub.IsOpen.Should().BeTrue();
        menus.Top.Should().BeSameAs(hub);
        builder.Game.Game.Input!.IsHeldContext(builder.MenuContext).Should().BeTrue("the hub under it holds the same context");
    }

    [Fact]
    public void TheGameIsPausedWhileAnOpenMenuHoldsItsReason()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        Menu pause = builder.Single("Pause", new ButtonsModel());
        hub.PauseReason = builder.PauseReason;
        pause.PauseReason = builder.PauseReason;

        menus.Open(hub);
        menus.Open(pause);
        builder.Game.Frame();
        bool both = builder.Game.Game.Pauses.IsPaused;
        menus.Close(pause);
        builder.Game.Frame();
        bool one = builder.Game.Game.Pauses.IsPaused;
        menus.Close(hub);
        builder.Game.Frame();

        both.Should().BeTrue();
        one.Should().BeTrue("the hub still holds the reason");
        builder.Game.Game.Pauses.IsPaused.Should().BeFalse();
    }

    [Fact]
    public void OpeningAnOpenMenuAgainChangesNothing()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);

        menus.Open(hub);
        builder.Game.Frame();

        menus.Count.Should().Be(1);
        builder.Content("Items").Shows.Should().Be(1);
    }

    [Fact]
    public void TheArrowsMoveTheFocusAndAcceptPressesTheControlInFocus()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        ButtonsModel model = new ButtonsModel();
        menus.Open(builder.Single("Pause", model));
        builder.Game.Frame();

        builder.Tap(Key.Down);
        builder.Tap(Key.Enter);

        model.First.Runs.Should().Be(0, "the first button had the focus as the menu opened, and the arrow moved it on");
        model.Second.Runs.Should().Be(1);
        model.Third.Runs.Should().Be(0);
    }

    [Fact]
    public void NoMenuIsReadWithoutItsActions()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        menus.Actions.Back = default;
        Menu hub = builder.Hub();
        menus.Open(hub);

        builder.Tap(Key.Escape);

        hub.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void AMenuOfMoreThanThreeLevelsIsRefused()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        builder.Build();
        MenuNode deepest = builder.Node("Deepest");
        MenuNode third = builder.Node("Third", deepest);
        MenuNode second = builder.Node("Second", third);
        MenuNode first = builder.Node("First", second);
        MenuNode root = builder.Node("Root", first);
        View view = builder.Game.UI.Views.Parse(MenuStackTestsBuilder.Buttons, new ButtonsModel());

        Action make = () => new Menu(view, root);
        Action wide = () => builder.Node("Wide", builder.Node("A"), builder.Node("B"), builder.Node("C"), builder.Node("D"));

        make.Should().Throw<ArgumentException>();
        wide.Should().Throw<ArgumentException>("the player sees three of anything at most");
    }

    [Fact]
    public void KeysHeldAsAMenuOpensNeitherAcceptNorMoveUntilPressedAgain()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        ButtonsModel model = new ButtonsModel();
        Menu menu = builder.Single("Talk", model);
        builder.Game.Press(Key.Enter);
        builder.Game.Press(Key.Down);
        builder.Game.Frame();

        menus.Open(menu);
        for (int i = 0; i < 60; i++)
        {
            builder.Game.Frame();
        }

        builder.Game.Release(Key.Enter);
        builder.Game.Release(Key.Down);
        builder.Game.Frame();
        int held = model.First.Runs + model.Second.Runs + model.Third.Runs;
        builder.Tap(Key.Down);
        builder.Tap(Key.Enter);

        held.Should().Be(0);
        (model.First.Runs + model.Second.Runs + model.Third.Runs).Should().Be(1);
    }
}
