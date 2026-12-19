using System;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Kits.Interface.Hud;
using Straylight.Kits.Interface.Saves;
using Straylight.Kits.Interface.Title;

namespace Straylight.Kits.Interface.Tests;

public sealed class InterfaceKitTests
{
    [Fact]
    public void TheHudShowsTheGamesPartsAndTheKeyToTheHub()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        HudShell hud = builder.Kit.Hud!;
        hud.Bottom.Should().BeSameAs(builder.Part);
        hud.Top.Should().BeNull("the game put nothing in the top strip");
        hud.ShowsCorner.Should().BeFalse("the top right panel has no part and no notes");
        hud.HubHint.Label.Should().Be("Hub");
        hud.HubHint.Keys.Should().ContainSingle().Which.Should().NotBeEmpty();
        builder.Kit.HudView!.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void ANoteShowsTheTopRightPanel()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        builder.Game.UI!.Hud.Notes.Post(in InterfaceKitTestsBuilder.NotesPage, null, 1);
        builder.Frame();

        builder.Kit.Hud!.HasNotes.Should().BeTrue();
        builder.Kit.Hud.ShowsCorner.Should().BeTrue();
    }

    [Fact]
    public void TheHubKeyOpensTheHubOverThePausedGameWithTheGamesPageAfterGame()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);
        builder.Kit.HubKeyPage = builder.PageNode;

        builder.Tap(Key.Tab);

        builder.Kit.HubMenu!.IsOpen.Should().BeTrue();
        builder.Kit.HudView!.IsVisible.Should().BeFalse("the HUD hides under a menu");
        builder.Game.UI!.Menus.IsPausing(builder.Game.Tags.Get(InterfaceKit.PauseReason)).Should().BeTrue();
        builder.Kit.HubMenu.Path.Should().Be("NOTES");
        builder.Shown<FakePage>().Shows.Should().Be(1);
        builder.Tap(Key.F);
        builder.Kit.HubMenu.Path.Should().Be("GAME");
    }

    [Fact]
    public void AHubWithoutTheGamePageOpensAtTheGamesFirstPageAndTakesPagesOfSections()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);

        builder.Tap(Key.Tab);

        builder.Kit.HasGamePage.Should().BeFalse();
        builder.Kit.HubMenu!.IsOpen.Should().BeTrue();
        builder.Kit.HubMenu.Path.Should().Be("NOTES");
        builder.Kit.HubMenu.Menu.Root.Children.Count.Should().Be(2);
        builder.JournalNode!.Children.Count.Should().Be(2);
    }

    [Fact]
    public void BackOpensThePauseMenuWhenTheHubHasNoGamePageAndClosesItAgain()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);

        builder.Tap(Key.Escape);
        bool opened = builder.Kit.PauseMenu!.IsOpen;
        string path = builder.Kit.PauseMenu.Path;
        bool paused = builder.Game.UI!.Menus.IsPausing(builder.Game.Tags.Get(InterfaceKit.PauseReason));
        builder.Tap(Key.Escape);

        opened.Should().BeTrue();
        path.Should().Be("GAME");
        paused.Should().BeTrue();
        builder.Kit.GameFlow.Should().BeSameAs(builder.Kit.PauseMenu.Pages[0].Content);
        builder.Kit.PauseMenu.IsOpen.Should().BeFalse();
        builder.Kit.HubMenu.Should().BeNull("Back opens the pause menu, not the hub");
    }

    [Fact]
    public void SavingInASlotListsItUnderLoadAndLoadingItAsksThenClosesThePauseMenu()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);
        builder.Kit.OpenPauseMenu();
        builder.Frame();
        MenuNode saves = builder.Kit.PauseMenu!.Pages[1];
        builder.Kit.PauseMenu.Menu.Go(saves.Children[1]);
        builder.Frame();
        SavesContent save = (SavesContent)saves.Children[1].Content!;

        string chip = save.Cards[0].Chip;
        bool wasEmpty = save.Cards[0].IsEmpty;
        save.TakeChosenCommand.Execute(null);
        builder.Frame();
        builder.Frame();
        bool written = !save.Cards[0].IsEmpty;
        builder.Kit.PauseMenu.Menu.Go(saves.Children[0]);
        builder.Frame();
        SavesContent load = (SavesContent)saves.Children[0].Content!;
        string listed = load.Cards[0].Slot;
        load.TakeChosenCommand.Execute(null);
        bool asked = builder.Kit.PauseMenu.Question is not null;
        builder.Kit.PauseMenu.Question!.AcceptCommand.Execute(null);
        builder.Frame();

        chip.Should().Be("SLOT 01");
        wasEmpty.Should().BeTrue();
        written.Should().BeTrue();
        listed.Should().Be("Save1");
        asked.Should().BeTrue("loading in a game loses what is not saved");
        builder.Kit.PauseMenu.IsOpen.Should().BeFalse();
        builder.Game.Saves.Events.Length.Should().Be(1, "the save is laid back");
    }

    [Fact]
    public void TheSectionKeysChooseASectionOfThePageShown()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);
        builder.Tap(Key.Tab);
        builder.Kit.HubMenu!.Menu.Go(builder.JournalNode!);
        builder.Run(0.1f);

        builder.Tap(Key.Number2);

        builder.Kit.HubMenu.Path.Should().Be("JOURNAL / LETTERS / NOTES");
        builder.Kit.HubMenu.Hints[1].Keys.Should().Equal("1", "2", "3");
    }

    [Fact]
    public void ThePathNamesEveryLevelDownToThePartShown()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);
        builder.Tap(Key.Tab);
        MenuNode part = builder.JournalNode!.Children[1].Children[1];

        builder.Kit.HubMenu!.Menu.Go(part);
        builder.Run(0.1f);

        builder.Kit.HubMenu.Path.Should().Be("JOURNAL / LETTERS / SENT");
    }

    [Fact]
    public void BackOpensTheGamePageAndClosesItAgain()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        builder.Tap(Key.Escape);

        builder.Kit.HubMenu!.IsOpen.Should().BeTrue("it opens the frame after Back, which the menus read too");
        FlowContent flow = builder.Shown<FlowContent>();
        flow.ShowsNow.Should().BeTrue();
        flow.Actions[0].Title.Should().Be("Resume");
        builder.Kit.HubMenu.Path.Should().Be("GAME");
        builder.Kit.GameFlow!.SetNow("Town", "Streets", "Inn");
        flow.Place.Should().Be("Town");
        flow.Tracked.Should().Be("Inn");
        builder.Tap(Key.R);
        builder.Kit.HubMenu.Path.Should().Be("NOTES");
        builder.Tap(Key.Escape);
        builder.Kit.HubMenu.IsOpen.Should().BeFalse();
        builder.Kit.HudView!.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void BackDoesNotOpenTheHubWhileAnotherContextHoldsTheKeys()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);
        builder.Game.Input!.PushContext(builder.Game.Tags.Declare("Input.Context.Talk"));

        builder.Tap(Key.Escape);
        builder.Frame();

        builder.Game.Input.WasPressed(builder.Game.Tags.Get(InterfaceKit.BackAction)).Should().BeFalse();
        builder.Kit.HubMenu.Should().BeNull("the talk context reads Back for itself");
    }

    [Fact]
    public void TheHubHoldsThreePagesAtMostAndTakesNoneOnceMade()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();

        builder.Kit.AddHubPage(InterfaceKitTestsBuilder.NotesPage, new FakePage());
        FakePage page = new FakePage();
        Action fourth = () => builder.Kit.AddHubPage(InterfaceKitTestsBuilder.NotesPage, page);
        fourth.Should().Throw<InvalidOperationException>();
        builder.Kit.OpenHub();
        builder.Frame();
        builder.Kit.HubMenu!.Menu.Root.Children.Count.Should().Be(MenuNode.MaxChildren);
    }

    [Fact]
    public void TheTitleShowsAtTheStartAndBackDoesNotCloseIt()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithTitle();
        builder.Build();
        builder.Run(0.1f);

        builder.Kit.TitleMenu!.IsOpen.Should().BeTrue();
        builder.Kit.TitleMenu.CanClose.Should().BeFalse();
        builder.Tap(Key.Escape);
        builder.Kit.TitleMenu.IsOpen.Should().BeTrue();
        FlowContent flow = (FlowContent)builder.Kit.TitleMenu.Menu.Current.Content!;
        flow.IsTitle.Should().BeTrue();
        flow.Version.Should().Be("0.1");
        flow.Actions[0].IsEnabled.Should().BeFalse("Continue needs a save");
        builder.Kit.TitleMenu.Pages[1].Children[1].IsEnabled.Should().BeFalse("there is no game to save on the title");
        flow.Actions[1].TakeCommand.Execute(null);
        builder.Frame();
        builder.Kit.TitleMenu.IsOpen.Should().BeFalse();
        builder.Kit.HubMenu.Should().BeNull("the hub is made as it first opens");
    }

}
