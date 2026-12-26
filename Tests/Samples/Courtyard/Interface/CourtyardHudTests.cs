using System;
using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Extensions.Vehicles.Towing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;
using Straylight.Kits.Driving;
using Straylight.Kits.Interface;
using Straylight.Kits.Interface.Pages;
using Straylight.Kits.Interface.Title;
using Straylight.Kits.Inventory;
using Straylight.Kits.Inventory.Items;
using Straylight.Samples.Courtyard.Interface.Hud;
using Straylight.Samples.Courtyard.Interface.Pages;

namespace Straylight.Samples.Courtyard.Tests.Interface;

public sealed class CourtyardHudTests
{
    [Fact]
    public void TheHudShowsWhatThePlayerFacesWithItsOffersAndKeys()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        ActionsModel actions = builder.Hud.Actions;
        actions.IsPointing.Should().BeTrue();
        actions.Prompt.Title.Should().Be("Bell");
        actions.Prompt.Kind.Should().BeEmpty("its kind says no more than its name");
        actions.Prompt.Offers[0].IsShown.Should().BeTrue();
        actions.Prompt.Offers[0].Name.Should().Be("Ring");
        actions.Prompt.Offers[0].Keys.Should().ContainSingle().Which.Should().NotBeEmpty();
        actions.Prompt.Offers[1].IsShown.Should().BeFalse();
        builder.Kit.Hud!.HubHint.Label.Text.Should().Be("Hub");
    }

    [Fact]
    public void TheKeysOfDrivingAreThoseTheInputMapBindsAlsoAfterOneIsBoundAnew()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        Game game = builder.Build();
        DrivingKit driving = new DrivingKit();
        DrivingKey[] keys = driving.GetKeys();
        DrivingPrompt driven = new DrivingPrompt(game, keys);
        PromptModel prompt = new PromptModel();
        DriveReading reading = new DriveReading();

        driven.Show(prompt, in reading);

        prompt.Offers[0].Keys.Should().Equal("W", "A", "S", "D");
        prompt.Offers[0].Name.Should().Be("Drive and steer");
        prompt.Offers[1].Keys.Should().Equal("Space");
        prompt.Offers[1].Name.Should().Be("Handbrake", "the pedals are on no key of the keyboard");
        prompt.Offers[2].Keys.Should().Equal("E");
        prompt.Offers[3].IsShown.Should().BeFalse();

        InputBinding other = InputBinding.OfKey(Key.Q);
        Tag brake = game.Tags.Declare("Input.Drive.HandBrake");
        game.Input!.Bindings.Bind(brake, Vector2.UnitX, in other);
        driven.Show(prompt, in reading);

        prompt.Offers[1].Keys.Should().Equal("Q");
    }

    [Fact]
    public void WithATrailerNearItsKeySaysWhatItDoesOrWhyItDoesNothing()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        Game game = builder.Build();
        DrivingPrompt driven = new DrivingPrompt(game, new DrivingKit().GetKeys());
        PromptModel prompt = new PromptModel();
        DriveReading reading = new DriveReading { Trailer = HitchStateType.TooFar };

        driven.Show(prompt, in reading);
        prompt.Offers[2].Keys.Should().Equal("T");
        prompt.Offers[2].Name.Should().Be("Hitch trailer");
        prompt.Offers[2].IsAvailable.Should().BeFalse();
        prompt.Offers[2].LockedReason.Should().Be("Back up closer");

        reading.Trailer = HitchStateType.Ready;
        driven.Show(prompt, in reading);
        prompt.Offers[2].IsAvailable.Should().BeTrue();
        prompt.Offers[2].LockedReason.Should().BeEmpty();

        reading.Trailer = HitchStateType.Hitched;
        reading.IsTowing = true;
        driven.Show(prompt, in reading);
        prompt.Offers[2].Name.Should().Be("Unhitch trailer");

        reading = new DriveReading();
        driven.Show(prompt, in reading);
        prompt.Offers[2].Name.Should().Be("Get out");
        prompt.Offers[3].IsShown.Should().BeFalse();
    }

    [Fact]
    public void TheCompassShowsTheWayFacedInTheMiddleAndWhatLiesAhead()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        CompassModel compass = builder.Hud.Compass;
        compass.IsVisible.Should().BeTrue();
        builder.Kit.Hud!.Top.Should().BeSameAs(compass, "the courtyard puts its compass in the top strip");
        CompassSlot north = compass.Marks[0];
        CompassSlot south = compass.Marks[2];
        float middle = (CompassModel.StripWidth / 2) - (CompassModel.SlotWidth / 2);
        north.IsShown.Should().BeFalse("north is behind Ada, who faces south");
        south.IsShown.Should().BeTrue();
        south.X.Should().BeApproximately(middle, 0.01f);
        CompassSlot well = compass.Marks[4];
        well.IsShown.Should().BeTrue("the well lies ahead");
        well.IsPlace.Should().BeTrue();
        well.X.Should().BeApproximately(middle, 0.01f);
        compass.Marks[5].IsShown.Should().BeFalse("the inn lies behind");
        builder.Hud.Waypoint.Minimap.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void TheHubKeyOpensTheItemsPageOverTheGameWithWhatThePlayerCarries()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        builder.Tap(Key.Tab);

        builder.Kit.HubMenu!.Menu.IsOpen.Should().BeTrue();
        builder.Kit.HudView!.IsVisible.Should().BeFalse("the HUD hides under a menu");
        builder.Game.UI!.Menus.IsPausing(builder.Game.Tags.Get(InterfaceKit.PauseReason)).Should().BeTrue();
        ItemsContent items = builder.Shown<ItemsContent>();
        items.Money.Should().Be(12);
        items.Cells[0].Name.Text.Should().Be("Ale");
        items.Cells[0].Quantity.Should().Be("3");
        items.Cells[1].Name.Text.Should().Be("Coat");
        items.Cells[2].IsEmpty.Should().BeTrue();
        items.Selected.Should().BeSameAs(items.Cells[0]);
        items.Selected!.Category.Should().Be("DRINK");
        items.Selected.CanWear.Should().BeFalse();
    }

    [Fact]
    public void TheItemCardPutsOnAndTakesOffWhatCanBeWorn()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        builder.Build();
        builder.Run(0.1f);
        builder.Kit.OpenHubAt(builder.Hud.ItemsNode);
        builder.Frame();
        ItemsContent items = builder.Shown<ItemsContent>();

        items.Selected = items.Cells[1];
        items.Selected.CanWear.Should().BeTrue();
        items.Selected.WearLabel.Text.Should().Be("Wear");
        items.ToggleWorn();
        builder.Frame();

        Entity ada = builder.Find(CourtyardHudTestsBuilder.Ada);
        ItemBag carried = builder.Inventory.Inventories.Get(ada)!;
        ItemDefinition coat = items.Cells[1].Item!;
        carried.IsWearing(coat).Should().BeTrue();
        items.Selected.WearLabel.Text.Should().Be("Take off");
    }

    [Fact]
    public void TheMapPageShowsTheMarkersAndTheChosenOneBecomesTheWaypoint()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        builder.Build();
        builder.Run(0.1f);
        builder.Kit.OpenHubAt(builder.Hud.MapNode);
        builder.Frame();
        MapContent map = builder.Shown<MapContent>();

        map.HasMap.Should().BeTrue();
        map.Storeys.Should().ContainSingle().Which.Name.Text.Should().Be("Streets");
        map.IsPlayerShown.Should().BeTrue();
        map.PlayerX.Should().BeApproximately(MapContent.PlanWidth / 2, 0.01f);
        map.PlayerAngle.Should().BeApproximately(180, 0.01f);
        MapPin? inn = null;
        for (int i = 0; i < map.Markers.Count; i++)
        {
            if (map.Markers[i].Name.Text == "Inn")
            {
                inn = map.Markers[i];
            }
        }

        inn.Should().NotBeNull();
        inn!.Y.Should().BeApproximately(map.Height * 0.3f, 0.01f);
        map.Chosen = inn;
        inn.IsChosen.Should().BeTrue();
        map.Away.Should().BeApproximately(20, 0.01f);
        map.WaypointLabel.Text.Should().Be("Set waypoint");
        map.ToggleWaypoint();

        builder.MapKit.Maps.Tracked.Should().Be(builder.Find(CourtyardHudTestsBuilder.Inn));
        inn.IsTracked.Should().BeTrue();
        builder.Tap(Key.Escape);
        builder.Kit.HubMenu!.Menu.IsOpen.Should().BeFalse();
        builder.Frame();
        WaypointPanel notifications = builder.Hud.Waypoint;
        notifications.HasTracked.Should().BeTrue();
        notifications.TrackedName.Should().Be("Inn");
        notifications.Metres.Should().Be(20);
    }

    [Fact]
    public void BackOpensTheGamePageWithWhatIsGoingOnNowAndClosesItAgain()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        builder.Tap(Key.Escape);

        builder.Kit.HubMenu!.Menu.IsOpen.Should().BeTrue("it opens the frame after Back, which the menus read too");
        FlowContent flow = builder.Shown<FlowContent>();
        flow.IsTitle.Should().BeFalse();
        flow.Place.Should().Be("Town");
        flow.PlaceLine.Should().Be("Streets");
        flow.Actions[0].Title.Text.Should().Be("Resume");
        CourtyardHudTestsBuilder.WayOf(builder.Kit.HubMenu.Menu).Should().Be("GAME");
        builder.Tap(Key.R);
        CourtyardHudTestsBuilder.WayOf(builder.Kit.HubMenu.Menu).Should().Be("ITEMS");
        builder.Tap(Key.Escape);
        builder.Kit.HubMenu.Menu.IsOpen.Should().BeFalse();
        builder.Kit.HudView!.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void ATalkPutsTheConversationInTheActionBarAndAStartedQuestShowsItsNextStep()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        builder.Talk();
        builder.Frame();

        builder.Kit.Hud!.Bottom.Should().BeSameAs(builder.Hud.Conversation);
        ConversationPanel panel = builder.Hud.Conversation;
        panel.HasLine.Should().BeTrue();
        panel.Speaker.Should().Be("The bell");
        panel.Line.Should().Be("Dong.");
        panel.Waits.Should().BeTrue();
        builder.Dialogue.Conversations.Advance();
        builder.Frame();
        builder.Frame();
        panel.HasChoices.Should().BeTrue();
        panel.Choices[0].Text.Should().Be("Ring?");
        panel.Choices[2].IsShown.Should().BeFalse();
        builder.Dialogue.Conversations.Choose(0).Should().BeTrue();
        builder.Run(0.1f);

        builder.Kit.Hud.Bottom.Should().BeSameAs(builder.Hud.Actions, "the conversation ended");
        WaypointPanel waypoint = builder.Hud.Waypoint;
        waypoint.HasQuest.Should().BeTrue();
        waypoint.QuestName.Should().Be("Ring out");
        waypoint.QuestStep.Should().Be("Ring the bell");
        builder.Kit.OpenHubAt(builder.Hud.MapNode);
        builder.Frame();
        builder.Hud.Map!.Journal!.Entries.Should().ContainSingle().Which.Name.Text.Should().Be("Ring out");
    }

    [Fact]
    public void AFrameThatShowsWhatThePlayerFacesAllocatesNothing()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        builder.Build();
        builder.Run(1);

        long made = Allocations.Least(() => builder.Run(1));

        builder.Hud.Actions.IsPointing.Should().BeTrue();
        made.Should().Be(0);
    }

    [Fact]
    public void TheCharacterPageShowsWhereEachNumberComesFromAndWhatAsksForIt()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder().WithSheet();
        builder.Build();
        builder.Run(0.1f);

        builder.Kit.OpenHubAt(builder.Hud.SheetNode!);
        builder.Frame();

        SheetContent page = builder.Shown<SheetContent>();
        SheetLine line = page.Lines.Should().ContainSingle().Which;
        line.Name.Should().Be("Persuasion");
        line.Heading.Should().Be("SKILL");
        line.Value.Should().Be("5");
        line.Share.Should().BeApproximately(0.5f, 0.001f);
        line.Limit.Should().Be("OF 10");
        line.Blocks[0].Parts.Select(part => part.Name + " " + part.Value + " " + part.Note).Should().Equal("Base 4 ", "Good manners +1 STATE");
        line.Blocks[1].Parts.Select(part => part.Name + " " + part.Value + " " + part.Note).Should().Equal("Ask 72 % CHECK", "Silver tongue 5 / 8 PERK", "Ring 72 % BELL");
        page.Card.Should().BeSameAs(line);
    }

    [Fact]
    public void ThePerksPageTellsWhatEachWouldChangeAndTheWayToItAndLearnsOne()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder().WithSheet();
        builder.Build();
        builder.Run(0.1f);
        builder.Kit.OpenHubAt(builder.Hud.PerksNode!);
        builder.Frame();
        SheetContent page = builder.Shown<SheetContent>();
        SheetLine silver = Find(page, "Silver tongue");
        silver.Stand.Should().Be(SheetStandType.Shut);
        silver.Blocks[0].Parts.Select(part => part.Name + " " + part.Before + " " + part.Value).Should().Equal("Persuasion 5 7", "Ask 72 % 92 %");
        SheetBlock way = silver.Blocks[1];
        way.Parts.Select(part => part.Name + " " + part.Value).Should().Equal("Persuasion 5 / 8", "Small talk +1");
        way.Parts[0].Stand.Should().Be(SheetStandType.Short);
        way.Parts[1].Stand.Should().Be(SheetStandType.Open, "it can be learned now");
        Find(page, "Bow").Stand.Should().Be(SheetStandType.Shut, "nobody gave her the bow");
        SheetLine talk = Find(page, "Small talk");
        talk.Stand.Should().Be(SheetStandType.Open);

        page.Card = talk;
        builder.Frame();
        page.Act();
        builder.Frame();

        page.Card!.Name.Should().Be("Small talk", "the line stays chosen as the page is filled again");
        page.Card.Stand.Should().Be(SheetStandType.Own);
        page.Card.Action.Should().BeEmpty();
        page.Card.Blocks[0].Parts.Select(part => part.Name + " " + part.Value).Should().Equal("Persuasion +1");
    }

    [Fact]
    public void AnOfferWithACheckShowsItsOdds()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder().WithSheet();
        builder.Build();
        builder.Run(0.1f);

        builder.Hud.Actions.Prompt.Offers[0].Odds.Name.Should().Be("PERSUASION");
        builder.Hud.Actions.Prompt.Offers[0].Odds.Percent.Should().Be(72);
        builder.Drawn().Should().Contain("PERSUASION 72 %");
    }

    [Fact]
    public void ThePartsAndPagesAreDrawnWithWhatTheyShow()
    {
        using CourtyardHudTestsBuilder builder = new CourtyardHudTestsBuilder();
        builder.Build();
        builder.Run(0.1f);
        builder.Drawn().Should().Contain("\"Bell\"").And.Contain("\"Ring\"").And.Contain("\"S\"").And.NotContain("\"N\"", "north lies behind");

        builder.Tap(Key.Tab);
        builder.Drawn().Should().Contain("\"Ale\"").And.Contain("\"0.5 kg\"").And.Contain("\"DRINK\"").And.Contain("\"Back\"");

        builder.Kit.OpenHubAt(builder.Hud.MapNode);
        builder.Frame();
        MapContent map = builder.Shown<MapContent>();
        map.Chosen = map.Markers[0];
        builder.Frame();
        builder.Drawn().Should().Contain("\"Set waypoint\"").And.Contain("\"Streets\"");
    }

    private static SheetLine Find(SheetContent page, string name)
    {
        foreach (SheetLine line in page.Lines)
        {
            if (line.Name == name)
            {
                return line;
            }
        }

        throw new InvalidOperationException("No line is named " + name + ".");
    }
}
