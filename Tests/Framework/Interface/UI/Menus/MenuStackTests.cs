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
    private const string Column = "<StackPanel xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">"
        + "<Button x:Name=\"B0\" Height=\"20\"/><Button x:Name=\"B1\" Height=\"20\"/><Button x:Name=\"B2\" Height=\"20\"/>"
        + "<Button x:Name=\"B3\" Height=\"20\"/><Button x:Name=\"B4\" Height=\"20\"/><Button x:Name=\"B5\" Height=\"20\"/></StackPanel>";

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
        builder.Game.UI.Layers.Contains(hub.View).Should().BeFalse();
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
        builder.Game.UI.Statistics.Errors.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ACommandThatThrowsAsAButtonIsClickedIsTold()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.ExpectingProblems();
        builder.Build();
        builder.UI.LayoutSize = new System.Numerics.Vector2(1280, 720);
        builder.Show("<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Button Command=\"{Binding Press}\"><Border Background=\"White\" Width=\"1280\" Height=\"720\"/></Button></Grid>", new ThrowingModel(), 0);
        builder.Frame();

        builder.Click(640, 360);

        builder.Warnings().Should().Contain("The press went wrong.");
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
    public void AHeldDirectionOwesNoMovesAfterALongFrame()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        View column = builder.Game.UI.Views.Parse(Column, new EmptyModel());
        Menu menu = new Menu(column, new MenuNode(MenuStackTestsBuilder.Text("Column"), null, Array.Empty<MenuNode>()));
        menu.InputContext = builder.MenuContext;
        menus.Actions.RepeatInterval = 0.05f;
        menus.Open(menu);
        builder.Game.Frame();
        builder.Game.Press(Key.Down);
        builder.Game.Frame();
        builder.Game.Frame(0.5f);
        int after = FocusedOf(column);

        builder.Game.Frame(0.02f);
        builder.Game.Frame(0.02f);

        after.Should().Be(2);
        FocusedOf(column).Should().Be(2);
    }

    private static int FocusedOf(View column)
    {
        for (int i = 0; i < 6; i++)
        {
            if (UIManagerTestsBuilder.Find<Noesis.Button>(column, "B" + i).IsKeyboardFocused)
            {
                return i;
            }
        }

        return -1;
    }

    private static void ThrowYes()
    {
        throw new InvalidOperationException("The yes went wrong.");
    }

    private sealed class ThrowingModel
    {
        public UICommand Press { get; } = new UICommand(ThrowPress);

        private static void ThrowPress()
        {
            throw new InvalidOperationException("The press went wrong.");
        }
    }
}
