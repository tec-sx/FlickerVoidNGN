using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Tests.Wading;

public class VehicleWadingTests
{
    [Fact]
    public void ACarWadesThroughAFordAndIsHeldBackByIt()
    {
        using VehicleTableTestsBuilder dry = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar");
        using VehicleTableTestsBuilder ford = Ford(0.3f);
        dry.Build();
        dry.SitDown();

        dry.Drive(1);
        ford.Drive(1);
        dry.Run(4);
        ford.Run(4);

        ford.Speed.Should().BeInRange(2, dry.Speed - 1);
        ford.Vehicles.IsFlooded(ford.Vehicle).Should().BeFalse();
        ford.Vehicles.Get(ford.Vehicle).IsWet.Should().BeTrue();
        dry.Vehicles.Get(dry.Vehicle).IsWet.Should().BeFalse();
        TestContext.Current.TestOutputHelper!.WriteLine("4 s of full pull: " + dry.Speed + " m/s on the road, " + ford.Speed + " in 30 cm of water");
    }

    [Fact]
    public void DeeperThanItWadesItsEngineGoesOutUntilItIsPutBackOnTheRoad()
    {
        using VehicleTableTestsBuilder builder = Slipway();
        builder.Drive(1);
        builder.Run(12);

        builder.Vehicles.IsFlooded(builder.Vehicle).Should().BeTrue();
        builder.Vehicles.Wear.IsStalled(builder.Vehicle).Should().BeTrue();
        builder.Told.Should().ContainSingle(told => told.Type == VehicleEventType.Flooded);
        MathF.Abs(builder.Speed).Should().BeLessThan(1);
        TestContext.Current.TestOutputHelper!.WriteLine("it stands at " + builder.Place + ", leaning " + builder.Lean);

        builder.Vehicles.ParkAgain(builder.Vehicle);
        builder.Run(1);

        builder.Vehicles.IsFlooded(builder.Vehicle).Should().BeFalse();
        builder.Vehicles.Get(builder.Vehicle).IsWet.Should().BeFalse();
        builder.Drive(1);
        builder.Run(2);
        builder.Speed.Should().BeGreaterThan(3);
    }

    [Fact]
    public void OneFloodedInASaveIsNotToldAgain()
    {
        using VehicleTableTestsBuilder builder = Slipway();
        builder.Drive(1);
        builder.Run(12);
        builder.Save();
        builder.Told.Clear();

        builder.LoadSaved();
        builder.Run(2);

        builder.Vehicles.IsFlooded(builder.Vehicle).Should().BeTrue();
        builder.Told.Should().NotContain(told => told.Type == VehicleEventType.Flooded);
    }

    [Fact]
    public void WhoeverSitsInItGetsOut()
    {
        using VehicleTableTestsBuilder builder = Slipway();
        Entity driver = builder.Vehicles.Seats.GetOccupant(builder.Vehicle, 0);
        builder.Drive(1);
        builder.Run(12);

        builder.Vehicles.Seats.Leave(driver).Should().BeTrue();
        builder.Run(1);

        builder.Vehicles.Seats.GetOccupant(builder.Vehicle, 0).Should().Be(Entity.None);
    }

    [Fact]
    public void WadingAllocatesNothing()
    {
        using VehicleTableTestsBuilder builder = Ford(0.3f);
        builder.Drive(0.5f, 0.5f);
        builder.Run(2);

        Allocations.Least(() => builder.Run()).Should().Be(0);
    }

    // A lake over a floor so deep under it.
    private static VehicleTableTestsBuilder Ford(float deep)
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithWall(new Vector3(0, -2 - deep, 0), new Vector3(120, 2, 180), "00000000000000e5")
            .WithVehicle(VehiclesExtension.SmallCar, new Vector3(0, -deep, -20));
        builder.Build();
        builder.SitDown();
        builder.Run(1);
        return builder;
    }

    // A road of one in eight that goes down into the lake from its shore at 0.
    private static VehicleTableTestsBuilder Slipway()
    {
        const float Slope = -0.125f;
        Vector3 up = Vector3.Normalize(new Vector3(0, Slope, 1)) * -12;
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithRoad(Slope).WithVehicle(VehiclesExtension.SmallCar, up, Slope);
        builder.Build();
        builder.SitDown();
        builder.Run(1);
        return builder;
    }
}
