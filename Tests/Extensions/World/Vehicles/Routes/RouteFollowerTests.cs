using System.Numerics;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Tests.Routes;

public class RouteFollowerTests
{
    private const string RailId = "00000000000000b1";

    [Theory]
    [InlineData("SmallCar", 8)]
    [InlineData("Van", 8)]
    [InlineData("Truck", 6)]
    [InlineData("Motorcycle", 8)]
    public void ItDrivesToTheEndOfItsRailAndStandsThere(string preset, float speed)
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad()
            .WithRail(RailId, false, new Vector3(0, 0, 0), new Vector3(0, 0, 30), new Vector3(-12, 0, 55), new Vector3(-40, 0, 62))
            .WithVehicle(VehiclesExtension.Folder + preset + ".slvehicle", more: ", \"route\": \"" + RailId + "\", \"routeSpeed\": " + speed);
        builder.Build();
        Entity rail = builder.Find(RailId);
        float fastest = 0;
        float farthest = 0;
        for (int i = 0; i < 60 * 40 && !builder.Vehicles.GetRoute(builder.Vehicle).IsNone; i++)
        {
            builder.Run();
            fastest = MathF.Max(fastest, builder.Speed);
            float along = builder.Game.Rails.FindNearest(rail, builder.Place);
            float off = Vector3.Distance(builder.Place, builder.Game.Rails.GetWorldPoint(rail, along));
            farthest = MathF.Max(farthest, off);
        }

        builder.Told.Should().ContainSingle(e => e.Type == VehicleEventType.Arrived).Which.Who.Should().Be(rail);
        Vector3.Distance(builder.Place, new Vector3(-40, 0, 62)).Should().BeLessThan(1);
        fastest.Should().BeInRange(speed * 0.8f, speed * 1.1f);
        farthest.Should().BeLessThan(1.2f, "it keeps to its rail");
        builder.Run(1);
        builder.Vehicles.IsParked(builder.Vehicle).Should().BeTrue();
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void ItGoesRoundAClosedRailUntilToldToStop()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad()
            .WithRail(RailId, true, new Vector3(0, 0, 0), new Vector3(0, 0, 40), new Vector3(-30, 0, 40), new Vector3(-30, 0, 0))
            .WithVehicle(VehiclesExtension.SmallCar, new Vector3(0, 0, 10), more: ", \"route\": \"" + RailId + "\", \"routeSpeed\": 8");
        builder.Build();
        bool wasFar = false;
        bool cameBack = false;
        for (int i = 0; i < 60 * 60 && !cameBack; i++)
        {
            builder.Run();
            wasFar |= builder.Place.X < -28;
            cameBack = wasFar && builder.Place.X > -1 && builder.Place.Z > 12 && builder.Place.Z < 20;
        }

        cameBack.Should().BeTrue();
        builder.Vehicles.SetRoute(builder.Vehicle, Entity.None, 0);
        builder.Run(4);
        builder.Vehicles.IsParked(builder.Vehicle).Should().BeTrue();
    }

    [Fact]
    public void ItStopsForAPersonAndDrivesOnOnceTheyAreGone()
    {
        using VehicleTableTestsBuilder builder = Straight();
        Entity person = builder.AddPerson(new Vector3(0.6f, 0, 40));

        builder.Run(15);

        builder.Place.Z.Should().BeInRange(30, 37.5f);
        MathF.Abs(builder.Speed).Should().BeLessThan(0.05f);
        builder.Vehicles.GetRoute(builder.Vehicle).IsNone.Should().BeFalse("it waits");
        builder.Game.Entities.Destroy(person);
        builder.Run(20);
        builder.Place.Z.Should().BeGreaterThan(79);
    }

    [Fact]
    public void ItStopsForAPersonWithoutABodyAndForAThingInItsWay()
    {
        using VehicleTableTestsBuilder builder = Straight();
        Entity person = builder.AddPerson(new Vector3(-0.5f, 0, 30));
        builder.Physics.RemoveBody(person);
        builder.Run(12);
        builder.Place.Z.Should().BeInRange(20, 28);
        builder.Game.Entities.Destroy(person);

        Entity block = builder.Throw(new Vector3(0, 0.3f, 55), Vector3.Zero, 300);
        builder.Run(12);
        builder.Place.Z.Should().BeInRange(44, 53);
        builder.Vehicles.Wear.GetCondition(builder.Vehicle, VehicleSideType.None).Should().Be(1);
        builder.Game.Entities.Destroy(block);
    }

    [Fact]
    public void WhoStandsBesideTheWayDoesNotHoldItUp()
    {
        using VehicleTableTestsBuilder builder = Straight();
        builder.AddPerson(new Vector3(2, 0, 40));

        builder.Run(20);

        builder.Place.Z.Should().BeGreaterThan(79);
    }

    [Fact]
    public void ItBlinksBeforeABend()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad()
            .WithRail(RailId, false, new Vector3(0, 0, 0), new Vector3(0, 0, 40), new Vector3(6, 0, 47), new Vector3(40, 0, 47))
            .WithVehicle(VehiclesExtension.SmallCar, more: ", \"route\": \"" + RailId + "\", \"routeSpeed\": 8");
        builder.Build();
        builder.Run(2);
        builder.Vehicles.Lamps.GetIndicators(builder.Vehicle).Should().Be(IndicatorType.None);
        bool blinked = false;
        for (int i = 0; i < 60 * 10; i++)
        {
            builder.Run();
            blinked |= builder.Vehicles.Lamps.GetIndicators(builder.Vehicle) == IndicatorType.Left && builder.Place.Z < 40;
        }

        blinked.Should().BeTrue();
        builder.Run(10);
        builder.Vehicles.Lamps.GetIndicators(builder.Vehicle).Should().Be(IndicatorType.None);
    }

    [Fact]
    public void ADriverTakesTheWheelAndTheRouteGoesOnWhenTheyLeave()
    {
        using VehicleTableTestsBuilder builder = Straight();
        builder.Run(3);
        builder.SitDown();
        builder.Drive(0, 0, 1);
        builder.Run(3);
        MathF.Abs(builder.Speed).Should().BeLessThan(0.05f);

        builder.StandUp();
        builder.Run(3);

        builder.Speed.Should().BeGreaterThan(3);
    }

    private static VehicleTableTestsBuilder Straight()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad()
            .WithRail(RailId, false, new Vector3(0, 0, 0), new Vector3(0, 0, 80))
            .WithVehicle(VehiclesExtension.SmallCar, more: ", \"route\": \"" + RailId + "\", \"routeSpeed\": 8");
        builder.Build();
        return builder;
    }
}
