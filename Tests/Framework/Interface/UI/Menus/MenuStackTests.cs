using Straylight.Engine.Input;
using Straylight.Framework.UI.Menus;

namespace Straylight.Framework.UI.Tests.Menus;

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
        builder.Game.UI.Screen.Views.Should().ContainSingle().Which.Order.Should().Be(ViewOrders.Menus);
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
        builder.Game.UI.Screen.Views.Should().BeEmpty();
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
        int order = builder.Game.UI.Screen.Views[^1].Order;

        builder.Tap(Key.Escape);

        order.Should().Be(ViewOrders.Menus + 1);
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

        model.Presses.Should().Equal([0, 1, 0], "the first button had the focus as the menu opened, and the arrow moved it on");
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

        Action make = () => new Menu(new ButtonsModel(), root);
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
        int held = model.Presses.Sum();
        builder.Tap(Key.Down);
        builder.Tap(Key.Enter);

        held.Should().Be(0);
        model.Presses.Should().Equal(0, 1, 0);
    }

    [Theory]
    [InlineData("Show")]
    [InlineData("Refresh")]
    [InlineData("HandleBack")]
    [InlineData("Hide")]
    public void APageThatThrowsIsToldAndClosedAndTheMenuGoesOn(string call)
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        builder.Game.ExpectingProblems();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        CountingContent items = builder.Content("Items");
        items.Throws = call;

        menus.Open(hub);
        builder.Game.Run(0.1f);
        builder.Tap(Key.Escape);
        builder.Tap(Key.Escape);

        items.Hides.Should().Be(1);
        items.Refreshes.Should().BeLessThan(20);
        hub.IsOpen.Should().BeFalse("Back closes it once the page is closed");
        builder.Game.Game.Input!.IsHeldContext(builder.MenuContext).Should().BeFalse();
        builder.Game.Warnings().Should().Contain("The page's " + call + " went wrong.");
    }

    [Fact]
    public void APageThatClosesItsMenuAsItHidesLeavesNothingBehind()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        CountingContent items = builder.Content("Items");
        items.ClosesAsItHides = hub;
        menus.Open(hub);
        builder.Game.Frame();

        menus.Close(hub);
        int closed = items.Hides;
        menus.Open(hub);
        hub.NextPage();
        builder.Game.Frame();

        closed.Should().Be(1);
        items.Hides.Should().Be(2);
        menus.Count.Should().Be(0, "the page closed the menu as the next one was turned to");
        builder.Game.UI.Screen.Views.Should().BeEmpty();
        builder.Game.Game.Input!.IsHeldContext(builder.MenuContext).Should().BeFalse();
        builder.Content("Identity").IsShown.Should().BeFalse();
    }

    [Fact]
    public void AnAnswerThatThrowsIsToldAndTheQuestionGoes()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        builder.Game.ExpectingProblems();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);
        Question question = new Question(MenuStackTestsBuilder.Text("Leave"), default, ThrowYes, null, 0);
        hub.Ask(question);

        question.Accept();
        builder.Tap(Key.Escape);

        hub.Question.Should().BeNull();
        hub.IsOpen.Should().BeFalse();
        builder.Game.Warnings().Should().Contain("The yes went wrong.");
        builder.Game.UI.Statistics.Problems.Should().BeGreaterThan(0);
    }

    [Fact]
    public void AChosenPageTurnedOffWithNoOtherOnIsChosenNoMoreUntilOneIsOn()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);
        MenuNode inventory = builder.Find("Inventory");
        MenuNode items = builder.Find("Items");
        MenuNode gear = builder.Find("Gear");
        gear.IsEnabled = false;

        items.IsEnabled = false;
        MenuNode? none = inventory.Selected;
        bool wasSelected = items.IsSelected;
        builder.Game.Frame();
        gear.IsEnabled = true;

        none.Should().BeNull();
        wasSelected.Should().BeFalse();
        inventory.Selected.Should().BeSameAs(gear);
        builder.Content("Gear").IsShown.Should().BeTrue();
    }

    [Fact]
    public void AHeldDirectionMovesOnAndOwesNoMovesAfterALongFrame()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        ButtonsModel model = new ButtonsModel(6);
        menus.Actions.RepeatInterval = 0.05f;
        menus.Open(builder.Single("Column", model));
        builder.Game.Frame();
        builder.Game.Press(Key.Down);
        builder.Game.Frame();
        builder.Game.Frame(0.5f);
        builder.Tap(Key.Enter);

        builder.Game.Frame(0.02f);
        builder.Tap(Key.Enter);

        model.Presses.Should().Equal(0, 0, 1, 1, 0, 0);
    }

    private static void ThrowYes()
    {
        throw new InvalidOperationException("The yes went wrong.");
    }
}
