using System;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Entities;
using Straylight.Kits.Interface.Hub;
using Straylight.Kits.Interface.Hud;
using Straylight.Kits.Interface.Title;
using Straylight.Kits.Inventory;

namespace Straylight.Kits.Interface.Tests;

public sealed class InterfaceKitTests
{
    [Fact]
    public void TheHudShowsWhatThePlayerFacesWithItsOffersAndKeys()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        ActionsModel actions = builder.Kit.Hud!.Actions;
        actions.IsPointing.Should().BeTrue();
        actions.Prompt.Title.Should().Be("Bell");
        actions.Prompt.Kind.Should().Be("BELL");
        actions.Prompt.Offers[0].IsShown.Should().BeTrue();
        actions.Prompt.Offers[0].Name.Should().Be("Ring");
        actions.Prompt.Offers[0].Keys.Should().ContainSingle().Which.Should().NotBeEmpty();
        actions.Prompt.Offers[1].IsShown.Should().BeFalse();
        actions.HubHint.Label.Should().Be("Hub");
    }

    [Fact]
    public void TheCompassShowsTheWayFacedInTheMiddleAndWhatLiesAhead()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        CompassModel compass = builder.Kit.Hud!.Compass;
        compass.IsVisible.Should().BeTrue();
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
        builder.Kit.Hud.Notifications.Minimap.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void TheHubKeyOpensTheItemsPageOverTheGameWithWhatThePlayerCarries()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        builder.Tap(Key.Tab);

        builder.Kit.HubMenu!.IsOpen.Should().BeTrue();
        builder.Kit.HudView!.IsVisible.Should().BeFalse("the HUD hides under a menu");
        builder.Game.UI!.Menus.IsPausing(builder.Game.Tags.Get(InterfaceKit.PauseReason)).Should().BeTrue();
        ItemsContent items = builder.Shown<ItemsContent>();
        items.Money.Should().Be("12");
        items.Cells[0].Name.Should().Be("Ale");
        items.Cells[0].Quantity.Should().Be("3");
        items.Cells[1].Name.Should().Be("Coat");
        items.Cells[2].IsEmpty.Should().BeTrue();
        items.Selected.Should().BeSameAs(items.Cells[0]);
        items.SelectedCategory.Should().Be("DRINK");
        items.CanWear.Should().BeFalse();
    }

    [Fact]
    public void TheItemCardPutsOnAndTakesOffWhatCanBeWorn()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);
        builder.Kit.OpenItems();
        builder.Frame();
        ItemsContent items = builder.Shown<ItemsContent>();

        items.Cells[1].IsSelected = true;
        items.CanWear.Should().BeTrue();
        items.WearLabel.Should().Be("Wear");
        items.ToggleWornCommand.Execute(null);
        builder.Frame();

        Entity ada = builder.Find(InterfaceKitTestsBuilder.Ada);
        Inventory.Inventory carried = builder.Inventory.Inventories.Get(ada)!;
        ItemDefinition coat = items.Cells[1].Item!;
        carried.IsWearing(coat).Should().BeTrue();
        items.WearLabel.Should().Be("Take off");
    }

    [Fact]
    public void TheMapPageShowsTheMarkersAndTheChosenOneBecomesTheWaypoint()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);
        builder.Kit.OpenMap();
        builder.Frame();
        MapContent map = builder.Shown<MapContent>();

        map.HasMap.Should().BeTrue();
        map.Storeys.Should().ContainSingle().Which.Name.Should().Be("Streets");
        map.IsPlayerShown.Should().BeTrue();
        map.PlayerX.Should().BeApproximately(MapContent.PlanWidth / 2, 0.01f);
        map.PlayerAngle.Should().BeApproximately(180, 0.01f);
        MapPin? inn = null;
        for (int i = 0; i < map.Markers.Count; i++)
        {
            if (map.Markers[i].Name == "Inn")
            {
                inn = map.Markers[i];
            }
        }

        inn.Should().NotBeNull();
        inn!.Y.Should().BeApproximately(map.Height * 0.3f, 0.01f);
        inn.IsChosen = true;
        map.CardTitle.Should().Be("Inn");
        map.CardAway.Should().Be("20 m");
        map.WaypointLabel.Should().Be("Set waypoint");
        map.WaypointCommand.Execute(null);

        builder.MapKit.Maps.Tracked.Should().Be(builder.Find(InterfaceKitTestsBuilder.Inn));
        inn.IsTracked.Should().BeTrue();
        builder.Tap(Key.Escape);
        builder.Kit.HubMenu!.IsOpen.Should().BeFalse();
        builder.Frame();
        NotificationsModel notifications = builder.Kit.Hud!.Notifications;
        notifications.HasTracked.Should().BeTrue();
        notifications.TrackedName.Should().Be("Inn");
        notifications.TrackedAway.Should().Be("20 m");
    }

    [Fact]
    public void BackOpensTheGamePageWithWhatIsGoingOnNowAndClosesItAgain()
    {
        using InterfaceKitTestsBuilder builder = new InterfaceKitTestsBuilder();
        builder.Build();
        builder.Run(0.1f);

        builder.Tap(Key.Escape);

        builder.Kit.HubMenu!.IsOpen.Should().BeTrue("it opens the frame after Back, which the menus read too");
        FlowContent flow = builder.Shown<FlowContent>();
        flow.ShowsNow.Should().BeTrue();
        flow.Place.Should().Be("Town");
        flow.PlaceLine.Should().Be("Streets");
        flow.Actions[0].Title.Should().Be("Resume");
        builder.Kit.HubMenu.Path.Should().Be("GAME");
        builder.Tap(Key.R);
        builder.Kit.HubMenu.Path.Should().Be("ITEMS");
        builder.Tap(Key.Escape);
        builder.Kit.HubMenu.IsOpen.Should().BeFalse();
        builder.Kit.HudView!.IsVisible.Should().BeTrue();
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
        flow.Actions[0].TakeCommand.Execute(null);
        builder.Frame();
        builder.Kit.TitleMenu.IsOpen.Should().BeFalse();
        builder.Kit.HubMenu!.IsOpen.Should().BeFalse();
    }
}
