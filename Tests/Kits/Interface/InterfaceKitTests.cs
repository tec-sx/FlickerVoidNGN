using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Menus;
using Straylight.Kits.Interface.Hud;
using Straylight.Kits.Interface.Pages;
using Straylight.Kits.Interface.Saves;
using Straylight.Kits.Interface.Settings;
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
        string shown = builder.Drawn();
        shown.Should().Contain("A part of the game's.").And.Contain("Hub");
        shown.Should().NotContain(".right", "the top right panel has no part and no notes");
        hud.HubHint.Label.Text.Should().Be("Hub");
        hud.HubHint.Keys.Should().ContainSingle().Which.Should().NotBeEmpty();
        builder.Kit.HudView!.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void ANoteShowsTheTopRightPanel()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        builder.Game.UI!.Notes.Post(in InterfaceKitTestsBuilder.NotesPage, null, 1);
        builder.Frame();

        string shown = builder.Drawn();
        shown.Should().Contain(".right").And.Contain("\"NOTES\"");
    }

    [Fact]
    public void NotesWaitUnderAMenu()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);
        builder.Game.UI!.Notes.Post(in InterfaceKitTestsBuilder.NotesPage, null, 0.2f);
        builder.Kit.OpenHub();
        builder.Run(1);
        int waiting = builder.Game.UI.Notes.Notes.Count;

        builder.Kit.HubMenu!.Menu.Close();
        builder.Run(0.3f);

        waiting.Should().Be(1);
        builder.Game.UI.Notes.Notes.Should().BeEmpty();
    }

    [Fact]
    public void TheHubKeyOpensTheHubOverThePausedGameWithTheGamesPageAfterGame()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);
        builder.Kit.HubKeyPage = builder.PageNode;

        builder.Tap(Key.Tab);

        builder.Kit.HubMenu!.Menu.IsOpen.Should().BeTrue();
        builder.Kit.HudView!.IsVisible.Should().BeFalse("the HUD hides under a menu");
        builder.Game.UI!.Menus.IsPausing(builder.Game.Tags.Get(InterfaceKit.PauseReason)).Should().BeTrue();
        InterfaceKitTestsBuilder.WayOf(builder.Kit.HubMenu.Menu).Should().Be("NOTES");
        builder.Shown<FakePage>().Shows.Should().Be(1);
        builder.Tap(Key.F);
        InterfaceKitTestsBuilder.WayOf(builder.Kit.HubMenu.Menu).Should().Be("GAME");
    }

    [Fact]
    public void AHubWithoutTheGamePageOpensAtTheGamesFirstPageAndTakesPagesOfSections()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);

        builder.Tap(Key.Tab);

        builder.Kit.HasGamePage.Should().BeFalse();
        builder.Kit.HubMenu!.Menu.IsOpen.Should().BeTrue();
        InterfaceKitTestsBuilder.WayOf(builder.Kit.HubMenu.Menu).Should().Be("NOTES");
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
        bool opened = builder.Kit.PauseMenu!.Menu.IsOpen;
        string path = InterfaceKitTestsBuilder.WayOf(builder.Kit.PauseMenu.Menu);
        bool paused = builder.Game.UI!.Menus.IsPausing(builder.Game.Tags.Get(InterfaceKit.PauseReason));
        builder.Tap(Key.Escape);

        opened.Should().BeTrue();
        path.Should().Be("GAME");
        paused.Should().BeTrue();
        builder.Kit.GameFlow.Should().BeSameAs(builder.Kit.PauseMenu.Menu.Pages[0].Content);
        builder.Kit.PauseMenu.Menu.IsOpen.Should().BeFalse();
        builder.Kit.HubMenu.Should().BeNull("Back opens the pause menu, not the hub");
    }

    [Fact]
    public void SavingInASlotListsItUnderLoadAndLoadingItAsksThenClosesThePauseMenu()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Game.Texts.Add(StringTable.Read("{ \"culture\": \"en\", \"texts\": { \"Scene.Start.Name\": \"The Inn\" } }"));
        builder.Run(0.1f);
        builder.Kit.OpenPauseMenu();
        builder.Frame();
        MenuNode saves = builder.Kit.PauseMenu!.Menu.Pages[2];
        builder.Kit.PauseMenu.Menu.Go(saves.Children[1]);
        builder.Frame();
        SavesContent save = (SavesContent)saves.Children[1].Content!;

        string chip = save.Cards[0].Chip;
        bool wasEmpty = save.Cards[0].IsEmpty;
        save.TakeChosen();
        builder.Frame();
        builder.Frame();
        bool written = !save.Cards[0].IsEmpty;
        builder.Kit.PauseMenu.Menu.Go(saves.Children[0]);
        builder.Frame();
        SavesContent load = (SavesContent)saves.Children[0].Content!;
        string listed = load.Cards[0].Slot;
        load.TakeChosen();
        bool asked = builder.Kit.PauseMenu.Menu.Question is not null;
        builder.Kit.PauseMenu.Menu.Question!.Accept();
        builder.Frame();

        chip.Should().Be("SLOT 01");
        wasEmpty.Should().BeTrue();
        written.Should().BeTrue();
        listed.Should().Be("Save1");
        load.Cards[0].Title.Should().Be("THE INN", "the place has a shown name");
        load.Cards[0].Picture.Should().BeNull("a game without graphics has no picture");
        asked.Should().BeTrue("loading in a game loses what is not saved");
        builder.Kit.PauseMenu.Menu.IsOpen.Should().BeFalse();
        builder.Game.Saves.Events.Length.Should().Be(1, "the save is laid back");
    }

    [Fact]
    public void EveryLabelFollowsALanguageChangedInTheMenuItself()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        string json = """
            { "culture": "pl", "texts": {
              "Interface.Menu.Paused": "PAUZA", "Interface.Page.Settings": "USTAWIENIA", "Interface.Settings.Language": "JEZYK",
              "Interface.Settings.Text": "TEKST", "Interface.Settings.Setting": "OPCJA", "Interface.Settings.TextLanguage": "Jezyk",
              "Interface.Menu.Back": "Wroc", "Interface.Hud.Hub": "Menu" } }
            """;
        builder.Game.Texts.Add(StringTable.Read(json));
        builder.Run(0.1f);
        builder.Kit.OpenHub();
        builder.Kit.HubMenu!.Menu.Go(builder.JournalNode!);
        builder.Run(0.1f);
        builder.Kit.HubMenu.Menu.Close();
        builder.Kit.OpenPauseMenu();
        builder.Frame();
        MenuNode settings = builder.Kit.PauseMenu!.Menu.Pages[1];
        builder.Kit.PauseMenu.Menu.Go(settings.Children[0].Children[2]);
        builder.Run(0.5f);
        string before = builder.Drawn();

        builder.Game.Engine.Configuration.FindVariable(TextManager.CultureVariable)!.Set("pl");
        builder.Run(0.5f);

        string after = builder.Drawn();
        before.Should().ContainAll("\"PAUSED\"", "\"LANGUAGE\"", "\"TEXT\"", "\"SETTING\"", "\"Back\"");
        after.Should().ContainAll("PAUZA", "JEZYK", "TEKST", "OPCJA", "Wroc", "USTAWIENIA");
        after.Should().NotContainAny("\"PAUSED\"", "\"LANGUAGE\"", "\"TEXT\"", "\"SETTING\"");
        after.Should().Contain("\"Menu\"", "the HUD under the menu follows too");
        builder.Game.UI!.Menus.Top.Should().BeSameAs(builder.Kit.PauseMenu.Menu);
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

        InterfaceKitTestsBuilder.WayOf(builder.Kit.HubMenu.Menu).Should().Be("JOURNAL / LETTERS / NOTES");
        builder.Kit.HubMenu.Hints[1].Keys.Should().Equal("1", "2", "3");
    }

    [Fact]
    public void TheKeyHintsFollowAKeyBoundAnew()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);
        builder.Kit.OpenPauseMenu();
        builder.Run(0.1f);
        ActionManager input = builder.Game.Input!;
        Tag hub = builder.Game.Tags.Get(InterfaceKit.HubAction);
        Tag back = builder.Game.Tags.Get(InterfaceKit.BackAction);

        input.Bindings.Bind(hub, Vector2.UnitX, InputBinding.OfKey(Key.H));
        input.Bindings.Bind(back, Vector2.UnitX, InputBinding.OfKey(Key.B));
        builder.Run(0.1f);

        builder.Kit.Hud!.HubHint.Keys.Should().Equal("H");
        builder.Kit.PauseMenu!.Hints[3].Keys.Should().Equal("B");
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

        InterfaceKitTestsBuilder.WayOf(builder.Kit.HubMenu.Menu).Should().Be("JOURNAL / LETTERS / SENT");
    }

    [Fact]
    public void BackOpensTheGamePageAndClosesItAgain()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        builder.Tap(Key.Escape);

        builder.Kit.HubMenu!.Menu.IsOpen.Should().BeTrue("the press that opened it does not close it again");
        FlowContent flow = builder.Shown<FlowContent>();
        flow.IsTitle.Should().BeFalse();
        flow.Actions[0].Title.Text.Should().Be("Resume");
        InterfaceKitTestsBuilder.WayOf(builder.Kit.HubMenu.Menu).Should().Be("GAME");
        builder.Kit.GameFlow!.SetNow("Town", "Streets", "Inn");
        flow.Place.Should().Be("Town");
        flow.Tracked.Should().Be("Inn");
        builder.Tap(Key.R);
        InterfaceKitTestsBuilder.WayOf(builder.Kit.HubMenu.Menu).Should().Be("NOTES");
        builder.Tap(Key.Escape);
        builder.Kit.HubMenu.Menu.IsOpen.Should().BeFalse();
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

        builder.Kit.TitleMenu!.Menu.IsOpen.Should().BeTrue();
        builder.Kit.TitleMenu.Menu.CanClose.Should().BeFalse();
        builder.Tap(Key.Escape);
        builder.Kit.TitleMenu.Menu.IsOpen.Should().BeTrue();
        FlowContent flow = (FlowContent)builder.Kit.TitleMenu.Menu.Current.Content!;
        flow.IsTitle.Should().BeTrue();
        flow.Version.Should().Be("0.1");
        flow.Actions[0].IsEnabled.Should().BeFalse("Continue needs a save");
        builder.Kit.TitleMenu.Menu.Pages[2].Children[1].IsEnabled.Should().BeFalse("there is no game to save on the title");
        flow.Actions[1].Take();
        builder.Frame();
        builder.Kit.TitleMenu.Menu.IsOpen.Should().BeFalse();
        builder.Kit.HubMenu.Should().BeNull("the hub is made as it first opens");
    }

    [Fact]
    public void NewGameChosenOnTheTitleLeavesNothingOfTheWorldBehindIt()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        Game game = builder.WithTitle().Build();
        builder.Kit.NewGameScene = "Start.slscene";
        builder.Run(0.5f);
        Entity before = game.Names.Find(new EntityId(0xa1));
        int count = game.Transforms.Count;

        builder.Tap(Key.Enter);
        builder.Run(0.5f);

        builder.Kit.TitleMenu!.Menu.IsOpen.Should().BeFalse();
        game.Names.Find(new EntityId(0xa1)).Should().NotBe(before);
        game.Transforms.Count.Should().Be(count);
    }

    [Fact]
    public void TheSettingsRowsSetTheirVariables()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);
        builder.Kit.OpenPauseMenu();
        builder.Frame();
        MenuNode settings = builder.Kit.PauseMenu!.Menu.Pages[1];
        MenuNode system = settings.Children[0];
        builder.Kit.PauseMenu.Menu.Go(system.Children[1]);
        builder.Frame();
        SettingsContent sound = (SettingsContent)system.Children[1].Content!;
        SettingLine master = sound.Groups[0].Lines[0];
        master.Row.Value = 0.5f;
        builder.Frame();
        builder.Kit.PauseMenu.Menu.Go(system.Children[0]);
        builder.Frame();
        SettingsContent graphics = (SettingsContent)system.Children[0].Content!;
        SettingLine vSync = graphics.Groups[0].Lines[1];
        vSync.Row.Value = 0;
        builder.Frame();

        settings.Title.Text.Should().Be("SETTINGS");
        InterfaceKitTestsBuilder.WayOf(builder.Kit.PauseMenu.Menu).Should().Be("SETTINGS / SYSTEM / GRAPHICS");
        master.Row.Name.Text.Should().Be("Everything");
        master.Row.IsAmount.Should().BeTrue();
        builder.Game.Engine.Configuration.FindVariable("audio.Master")!.Number.Should().Be(0.5f);
        vSync.Row.Name.Text.Should().Be("V-sync");
        vSync.Row.IsSwitch.Should().BeTrue();
        builder.Game.Engine.Configuration.FindVariable("r.VSync")!.Boolean.Should().BeFalse();
        system.Children[2].IsEnabled.Should().BeTrue("the text's language is always there to choose");
    }

    [Fact]
    public void TheAntiAliasingRowListsItsFiveChoicesAndSetsEachTheMomentItIsChosen()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);
        builder.Kit.OpenPauseMenu();
        builder.Frame();
        MenuNode graphicsNode = builder.Kit.PauseMenu!.Menu.Pages[1].Children[0].Children[0];
        builder.Kit.PauseMenu.Menu.Go(graphicsNode);
        builder.Frame();
        SettingsContent graphics = (SettingsContent)graphicsNode.Content!;
        SettingLine? antiAliasing = null;
        foreach (SettingGroup group in graphics.Groups)
        {
            foreach (SettingLine line in group.Lines)
            {
                if (line.Row.Name.Text == "Anti-aliasing")
                {
                    antiAliasing = line;
                }
            }
        }

        ConfigVariable variable = builder.Game.Engine.Configuration.FindVariable("r.AntiAliasing")!;
        List<string> set = new List<string>();
        List<string> shown = new List<string>();
        for (int choice = 0; choice < 5; choice++)
        {
            antiAliasing!.Row.Value = choice;
            set.Add(variable.Text);
            builder.Frame();
            shown.Add(antiAliasing.Row.ValueText.Text);
        }

        antiAliasing!.Row.Maximum.Should().Be(4);
        set.Should().Equal(new string[] { "Off", "Cmaa2", "Msaa4x", "Dlaa", "DlssQuality" }, "the variable holds a choice the moment its row does, and the renderer follows the variable at once, so no frame is drawn with the old choice");
        shown.Should().Equal("Off", "CMAA 2", "MSAA 4x", "DLAA", "DLSS Quality");
    }

    [Fact]
    public void AWindowChangeAsksToBeKeptAndGoesBackWhenNot()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);
        builder.Kit.OpenPauseMenu();
        builder.Frame();
        MenuNode graphicsNode = builder.Kit.PauseMenu!.Menu.Pages[1].Children[0].Children[0];
        builder.Kit.PauseMenu.Menu.Go(graphicsNode);
        builder.Frame();
        SettingsContent graphics = (SettingsContent)graphicsNode.Content!;
        SettingLine window = graphics.Groups[0].Lines[0];
        window.Row.Value = 1;
        builder.Frame();
        string changed = builder.Game.Engine.Configuration.FindVariable("window.Mode")!.Text;
        bool asked = builder.Kit.PauseMenu.Menu.Question is not null;
        builder.Kit.PauseMenu.Menu.Question!.Decline();
        builder.Frame();

        changed.Should().Be("Borderless");
        asked.Should().BeTrue("a window may not show, so its change is kept only when the player says so");
        builder.Game.Engine.Configuration.FindVariable("window.Mode")!.Text.Should().Be("Windowed");
    }

    [Fact]
    public void AKeyBindingRowBindsTheKeyHeardNamesAClashAndBacksKeyKeepsTheOldKey()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.WithoutGamePage().Build();
        builder.Run(0.1f);
        builder.Kit.OpenPauseMenu();
        builder.Frame();
        MenuNode bindingsNode = builder.Kit.PauseMenu!.Menu.Pages[1].Children[1].Children[0];
        builder.Kit.PauseMenu.Menu.Go(bindingsNode);
        builder.Frame();
        KeyBindingsContent bindings = (KeyBindingsContent)bindingsNode.Content!;
        BindingLine hub = bindings.Groups[0].Lines[0];
        BindingLine next = bindings.Groups[1].Lines[0];
        string before = hub.Keys[0];
        hub.Listen();
        builder.Tap(Key.H);
        string bound = hub.Keys[0];
        hub.Listen();
        builder.Tap(Key.Escape);
        bool keptOpen = builder.Kit.PauseMenu.Menu.IsOpen;
        next.Listen();
        builder.Tap(Key.F);

        bindings.Groups.Length.Should().Be(2, "the talk context reads only Back, which the world's column has");
        bindings.Groups[0].Title.Text.Should().Be("WORLD");
        bindings.Groups[1].Title.Text.Should().Be("MENU");
        hub.Name.Text.Should().Be("Hub");
        next.Name.Text.Should().Be("Next page");
        before.Should().Be("TAB");
        bound.Should().Be("H");
        hub.Keys[0].Should().Be("H", "Back's key keeps the old one");
        keptOpen.Should().BeTrue("Back's key stops the listening, not the menu");
        next.IsListening.Should().BeTrue("a key another action takes waits on");
        next.Clash.Should().Be("TAKEN BY PREVIOUS PAGE");
        next.Keys[0].Should().Be("R");
    }

    [Fact]
    public void KeyBindingsHaveAsManyColumnsAsTheGameLaysOut()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        string[] actions = new string[] { "Input.Hub", "Input.Accept", "Input.NextPage", "Input.PreviousPage", "Input.Section.1" };
        builder.WithoutGamePage().WithColumns(actions).Build();
        builder.Run(0.1f);
        builder.Kit.OpenPauseMenu();
        MenuNode node = builder.Kit.PauseMenu!.Menu.Pages[1].Children[1].Children[0];
        KeyBindingsContent bindings = (KeyBindingsContent)node.Content!;

        bindings.Groups.Select(group => group.Title.Text).Should().Equal(actions);
    }

    [Fact]
    public void ASpeedometerTellsWholeKilometresAndItsShareOfTheBar()
    {
        SpeedModel speed = new SpeedModel(200);

        speed.ShowSpeed(49.6f, false);
        speed.ShowLamps(true, false, false);

        speed.Speed.Should().Be(50);
        speed.Share.Should().BeApproximately(0.25f, 0.001f);
        speed.IsLit.Should().BeTrue();
    }

    [Fact]
    public void TheOddsNameWhatIsRolledInWholeHundredthsAndGoWhereNothingIs()
    {
        OddsModel odds = new OddsModel();

        odds.Show("Persuasion", 0.583f);
        string rolled = odds.Name;
        odds.Hide();

        rolled.Should().Be("PERSUASION");
        odds.Percent.Should().Be(58);
        odds.Name.Should().BeEmpty();
    }

    [Fact]
    public void ASheetFillsAsItShowsAndKeepsTheLineChosenAsItIsFilledAgain()
    {
        FakeSheet source = new FakeSheet();
        SheetContent page = new SheetContent(source);
        page.Show();
        page.Lines[0].Heading.Should().Be("Body");
        page.Lines[1].Heading.Should().BeEmpty("the group's name shows once");
        page.Card.Should().BeSameAs(page.Lines[0]);
        page.Card = page.Lines[1];

        page.Act();

        source.Acted.Should().Equal("Breath");
        page.Card.Should().BeSameAs(page.Lines[1]);
        page.Card!.Value.Should().Be("2", "it was filled anew after the act");
        page.Card.IsChosen.Should().BeTrue();
    }
}
