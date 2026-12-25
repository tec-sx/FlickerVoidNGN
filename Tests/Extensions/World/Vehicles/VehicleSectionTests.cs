using System.Numerics;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Tests;

public class VehicleSectionTests
{
    private const string RailId = "00000000000000b1";
    private const string DriverId = "00000000000000e1";

    [Fact]
    public void AVehicleInTheMiddleOfADriveComesBackRollingWithItsDriver()
    {
        using VehicleTableTestsBuilder builder = Start();
        Entity driver = builder.Find(DriverId);
        builder.Vehicles.Seats.Seat(builder.Vehicle, 0, driver).Should().BeTrue();
        builder.SpeedUp(10);
        builder.Vehicles.Lamps.SetOn(builder.Vehicle, true);
        builder.Vehicles.Lamps.SetIndicators(builder.Vehicle, IndicatorType.Both);
        builder.Vehicles.Wear.SetCondition(builder.Vehicle, VehicleSideType.Rear, 0.5f);
        builder.Vehicles.Wear.Detach(builder.Vehicle, "bumper.rear").Should().BeTrue();
        builder.Vehicles.OpenDoor(builder.Vehicle, "door.1R", true);
        builder.Run(1.5f);
        Entity bumper = builder.Vehicles.Wear.FindLoose(builder.Vehicles.Get(builder.Vehicle), PartOf(builder, "bumper.rear"));
        Vector3 lies = builder.Game.Transforms.GetWorldPosition(bumper);
        Vector3 place = builder.Place;
        float speed = builder.Speed;
        builder.Save();

        builder.Drive(0, 1, 1);
        builder.Vehicles.Wear.Repair(builder.Vehicle);
        builder.Vehicles.Lamps.SetOn(builder.Vehicle, false);
        builder.Run(4);
        builder.LoadSaved();

        Vector3.Distance(builder.Place, place).Should().BeLessThan(speed * 0.1f);
        builder.Speed.Should().BeApproximately(speed, 1);
        builder.Vehicles.IsDriven(builder.Vehicle).Should().BeTrue();
        builder.Vehicles.Seats.GetOccupant(builder.Vehicle, 0).Should().Be(builder.Find(DriverId));
        builder.Vehicles.Lamps.IsOn(builder.Vehicle).Should().BeTrue();
        builder.Vehicles.Lamps.GetIndicators(builder.Vehicle).Should().Be(IndicatorType.Both);
        builder.Vehicles.Wear.GetCondition(builder.Vehicle, VehicleSideType.Rear).Should().Be(0.5f);
        builder.Vehicles.FindPart(builder.Vehicle, "bumper.rear").IsNone.Should().BeTrue();
        builder.Vehicles.IsDoorOpen(builder.Vehicle, "door.1R").Should().BeTrue();
        bumper = builder.Vehicles.Wear.FindLoose(builder.Vehicles.Get(builder.Vehicle), PartOf(builder, "bumper.rear"));
        Vector3.Distance(builder.Game.Transforms.GetWorldPosition(bumper), lies).Should().BeLessThan(0.2f);
        float after = builder.Speed;
        builder.Drive(1);
        builder.Run(3);
        builder.Speed.Should().BeGreaterThan(after, "the wheels and the gears have caught up");
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void WhatLayOnItsRoofLiesThereStillAndIsNotToldAgain()
    {
        using VehicleTableTestsBuilder builder = Start();
        builder.Run(1);
        builder.TurnOver();
        builder.Told.Should().ContainSingle(told => told.Type == VehicleEventType.TurnedOver);
        builder.Save();
        builder.Told.Clear();

        builder.LoadSaved();
        builder.Vehicles.IsOverturned(builder.Vehicle).Should().BeTrue();
        builder.Run(2);

        builder.Vehicles.IsOverturned(builder.Vehicle).Should().BeTrue();
        builder.Told.Should().NotContain(told => told.Type == VehicleEventType.TurnedOver, "a story that hears of it would tell it twice");
    }

    [Fact]
    public void AVehicleNobodyTouchedIsNotInTheSaveAndOneMovedStandsWhereItWas()
    {
        using VehicleTableTestsBuilder builder = Start();
        builder.Run(2);
        builder.Vehicles.Get(builder.Vehicle).IsUsed.Should().BeFalse();
        builder.Vehicles.Park(builder.Vehicle, new Vector3(20, 0, 30), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1));
        builder.Vehicles.SetLocked(builder.Vehicle, true);
        builder.Run(1);
        builder.Save();

        builder.Vehicles.Park(builder.Vehicle, Vector3.Zero, Quaternion.Identity);
        builder.Vehicles.SetLocked(builder.Vehicle, false);
        builder.Run(1);
        builder.LoadSaved();

        Vector3.Distance(builder.Place, new Vector3(20, 0, 30)).Should().BeLessThan(0.05f);
        builder.Vehicles.IsLocked(builder.Vehicle).Should().BeTrue();
        builder.Vehicles.IsParked(builder.Vehicle).Should().BeTrue();
    }

    [Fact]
    public void ARouteGoesOnFromASave()
    {
        using VehicleTableTestsBuilder builder = Start();
        builder.Vehicles.SetRoute(builder.Vehicle, builder.Find(RailId), 7);
        builder.Run(3);
        builder.Save();
        builder.Run(2);

        builder.LoadSaved();
        builder.Run(20);

        builder.Place.Z.Should().BeGreaterThan(79);
        builder.Told.Should().Contain(e => e.Type == VehicleEventType.Arrived);
    }

    private static int PartOf(VehicleTableTestsBuilder builder, string part)
    {
        return builder.Vehicles.GetFile(builder.Vehicle).FindPart(part);
    }

    private static VehicleTableTestsBuilder Start()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar")
            .WithRail(RailId, false, new Vector3(0, 0, 0), new Vector3(0, 0, 80))
            .WithEntity("{ \"id\": \"" + DriverId + "\", \"name\": \"Driver\", \"transform\": { \"position\": [5, 0, 0] } }");
        builder.Build();
        builder.Run();
        return builder;
    }
}
