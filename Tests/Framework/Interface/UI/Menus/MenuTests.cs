using System.Collections.Generic;
using AwesomeAssertions;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Tests.Menus;

/// <summary>
/// A menu shows its pages, sections and parts as tabs, each node with one chosen child, down to the content shown; the keys turn
/// the pages and open the sections; Back answers a question no, then lets the content take it, then closes the menu.
/// </summary>
public sealed class MenuTests
{
    [Fact]
    public void OpeningShowsTheFirstChildOfEachLevelDownToItsContent()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();

        menus.Open(hub);
        builder.Game.Frame();

        hub.Current.Should().BeSameAs(builder.Find("Items"));
        hub.Page.Should().BeSameAs(builder.Find("Inventory"));
        builder.Find("Inventory").IsShown.Should().BeTrue();
        builder.Find("Items").IsShown.Should().BeTrue();
        builder.Find("Items").IsSelected.Should().BeTrue();
        builder.Find("Gear").IsShown.Should().BeFalse();
        builder.Content("Items").Shows.Should().Be(1);
        builder.Content("Gear").Shows.Should().Be(0);
        builder.Content("Items").IsShown.Should().BeTrue();
        builder.Content("Items").Menu.Should().BeSameAs(hub);
    }

    [Fact]
    public void ThePageKeysTurnThePagesRoundSkippingThoseOff()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        builder.Find("Character").IsEnabled = false;
        menus.Open(hub);
        builder.Game.Frame();

        builder.Tap(Key.E);
        MenuNode next = hub.Page!;
        builder.Tap(Key.E);
        MenuNode round = hub.Page!;
        builder.Tap(Key.Q);

        next.Should().BeSameAs(builder.Find("Journal"));
        round.Should().BeSameAs(builder.Find("Inventory"));
        hub.Page.Should().BeSameAs(builder.Find("Journal"));
        builder.Content("Items").Hides.Should().Be(2);
        builder.Content("Journal").Shows.Should().Be(2);
    }

    [Fact]
    public void TheSectionKeysOpenThePagesSections()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);
        builder.Game.Frame();

        builder.Tap(Key.Number2);

        hub.Current.Should().BeSameAs(builder.Find("Gear"));
        builder.Find("Items").IsShown.Should().BeFalse();
        builder.Content("Items").Hides.Should().Be(1);
        builder.Content("Gear").Shows.Should().Be(1);
        builder.Tap(Key.Number3);
        hub.Current.Should().BeSameAs(builder.Find("Gear"), "the page has two sections");
    }

    [Fact]
    public void GoingToANodeChoosesTheWayDownToIt()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);

        hub.Go(builder.Find("Perks"));

        hub.Page.Should().BeSameAs(builder.Find("Character"));
        builder.Find("Character").Selected.Should().BeSameAs(builder.Find("Abilities"));
        hub.Current.Should().BeSameAs(builder.Find("Perks"));
        builder.Content("Perks").IsShown.Should().BeTrue();
        builder.Content("Items").IsShown.Should().BeFalse();

        builder.Find("Skills").SelectCommand.Execute(null);

        hub.Current.Should().BeSameAs(builder.Find("Skills"), "a click on a tab chooses it");
    }

    [Fact]
    public void BackAnswersAQuestionNoThenLetsTheContentTakeItThenClosesTheMenu()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);
        builder.Game.Frame();
        int yes = 0;
        int no = 0;
        Question leave = new Question(MenuStackTestsBuilder.Text("Leave"), LocalizedText.Empty, () => yes++, () => no++, 0);
        builder.Content("Items").TakesBack = 1;

        builder.Content("Items").Ask(leave);
        bool asked = hub.Question == leave;
        builder.Tap(Key.Escape);
        bool answered = hub.Question is null;
        builder.Tap(Key.Escape);
        bool stayed = hub.IsOpen;
        builder.Tap(Key.Escape);

        asked.Should().BeTrue();
        answered.Should().BeTrue();
        no.Should().Be(1);
        yes.Should().Be(0);
        leave.IsAnswered.Should().BeTrue();
        stayed.Should().BeTrue("the content took the second Back");
        builder.Content("Items").Backs.Should().Be(2);
        hub.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void AMenuThatCanNotBeClosedStaysOpenOnBack()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu title = builder.Hub();
        title.CanClose = false;
        menus.Open(title);

        builder.Tap(Key.Escape);
        title.Close();

        title.IsOpen.Should().BeTrue();
        menus.Close(title);
        title.IsOpen.Should().BeFalse("the game closes it, as the title's when a game starts");
    }

    [Fact]
    public void ANewQuestionAnswersTheOneWaitingNo()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);
        List<string> answers = new List<string>();
        Question first = new Question(MenuStackTestsBuilder.Text("First"), LocalizedText.Empty, () => answers.Add("first yes"), () => answers.Add("first no"), 0);
        Question second = new Question(MenuStackTestsBuilder.Text("Second"), LocalizedText.Empty, () => answers.Add("second yes"), null, 0);

        hub.Ask(first);
        hub.Ask(second);
        second.Accept();
        second.Decline();

        answers.Should().Equal("first no", "second yes");
        hub.Question.Should().BeNull();
    }

    [Fact]
    public void AQuestionAnswersItselfNoAfterItsTime()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);
        int no = 0;
        Question keep = new Question(MenuStackTestsBuilder.Text("Keep"), MenuStackTestsBuilder.Text("Keep.Line"), () => { }, () => no++, 2);

        hub.Ask(keep);
        builder.Game.Frame();
        int shown = keep.SecondsLeft;
        builder.Game.Run(1.5f);
        int later = keep.SecondsLeft;
        builder.Game.Run(0.6f);

        shown.Should().Be(2);
        later.Should().Be(1);
        no.Should().Be(1);
        hub.Question.Should().BeNull();
        keep.Said.Should().Be("Keep");
        keep.Line.Should().Be("Keep.Line");
    }

    [Fact]
    public void TheContentShownIsKeptUpEachFrameAndNoneWhileClosed()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Menu hub = builder.Hub();
        menus.Open(hub);

        builder.Game.Run(0.1f);
        int open = builder.Content("Items").Refreshes;
        menus.Close(hub);
        builder.Game.Run(0.1f);

        open.Should().Be(5);
        builder.Content("Items").Refreshes.Should().Be(5);
        builder.Content("Items").Hides.Should().Be(1);
        builder.Content("Gear").Refreshes.Should().Be(0);
    }

    [Fact]
    public void TitlesAreInTheChosenLanguage()
    {
        using MenuStackTestsBuilder builder = new MenuStackTestsBuilder();
        MenuStack menus = builder.Build();
        Dictionary<string, string> french = new Dictionary<string, string>();
        french.Add("Menu.Inventory", "Inventaire");
        builder.Game.Game.Texts.Add(new StringTable("fr", french));
        Menu hub = builder.Hub();

        menus.Open(hub);
        string english = builder.Find("Inventory").Text;
        builder.Game.Game.Engine.Configuration.FindVariable(TextManager.CultureVariable)!.Set("fr");

        english.Should().Be("Inventory");
        builder.Find("Inventory").Text.Should().Be("Inventaire");
        builder.Find("Inventory").Number.Should().Be("01");
        builder.Find("Journal").Number.Should().Be("03");
    }
}
