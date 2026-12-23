using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Tests.Boats;

public class BoatDriverTests
{
    private const string River = "{ \"shape\": \"river\", \"look\": \"Extensions/Water/Looks/MountainRiver.slwater\", \"points\": [[0, 0, -60, 16, 2, 1.2], [0, 0, 60, 16, 2, 1.2]], \"carve\": false, \"sound\": false }";

    [Theory]
    [InlineData("MotorBoat")]
    [InlineData("RowingBoat")]
    public void ABoatFloatsLevelWithItsRailWellOverTheWater(string boat)
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithPreset(boat);
        builder.Build();
        builder.Run(6);
        builder.Place.Y.Should().BeInRange(-0.35f, -0.05f, "its keel is under water and its floor is not far under");
        builder.Lean.Should().BeLessThan(4);
        builder.Vehicles.IsParked(builder.Vehicle).Should().BeTrue();
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void AMotorBoatGoesTurnsAndStops()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithPreset("MotorBoat");
        builder.Build();
        builder.SitDown();
        builder.Run(2);
        builder.Drive(1);
        builder.Run(8);
        builder.Speed.Should().BeInRange(4, 9);
        builder.Lean.Should().BeLessThan(12);
        MathF.Abs(builder.Place.X).Should().BeLessThan(1);

        builder.Drive(1, 1);
        builder.Run(4);
        builder.Speed.Should().BeGreaterThan(3, "it goes through the turn and does not spin on its place");
        Vector3 nose = Vector3.Transform(Vector3.UnitZ, builder.Game.Transforms.GetWorldRotation(builder.Vehicle));
        nose.X.Should().BeLessThan(-0.4f, "right of the nose is -X");
        builder.Lean.Should().BeLessThan(20);

        builder.Drive(0, 0, 1);
        builder.Run(8);
        MathF.Abs(builder.Speed).Should().BeLessThan(0.3f);
    }

    [Fact]
    public void ARowingBoatGoesInStrokes()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithPreset("RowingBoat");
        builder.Build();
        builder.SitDown();
        builder.Run(2);
        builder.Drive(1);
        builder.Run(12);
        float slowest = float.MaxValue;
        float fastest = 0;
        for (int i = 0; i < 264; i++)
        {
            builder.Run();
            slowest = MathF.Min(slowest, builder.Speed);
            fastest = MathF.Max(fastest, builder.Speed);
        }

        fastest.Should().BeInRange(1.2f, 3.5f);
        (fastest - slowest).Should().BeGreaterThan(0.2f);
    }

    [Fact]
    public void OnLandItsPropellerPushesNothing()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithWall(new Vector3(0, -2, 0), new Vector3(20, 3, 20), "00000000000000e5").WithVehicle(VehiclesExtension.MotorBoat, new Vector3(0, 1.05f, 0));
        builder.Build();
        builder.SitDown();
        builder.Run(1);
        builder.Drive(1);
        builder.Run(2);
        MathF.Abs(builder.Speed).Should().BeLessThan(0.05f);
    }

    [Fact]
    public void ARiverCarriesABoatNobodyDrives()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithWater(River).WithPreset("RowingBoat");
        builder.Build();
        builder.Run(10);
        builder.Place.Z.Should().BeGreaterThan(4);
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void OneGetsOutAtAJettyAndNotInTheMiddleOfALake()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithWall(new Vector3(-1.75f, -3, 0), new Vector3(1.2f, 3.4f, 8), "00000000000000e5").WithPreset("MotorBoat");
        builder.Build();
        Entity driver = builder.SitDown();
        builder.Run(1);
        builder.Vehicles.Seats.Leave(driver).Should().BeTrue("the jetty is beside the other seat");
        builder.Game.Transforms.GetWorldPosition(driver).X.Should().BeLessThan(-1.1f);
        builder.Vehicles.Seats.Seat(builder.Vehicle, 0, driver).Should().BeTrue();
        builder.Drive(1);
        builder.Run(6);
        builder.Vehicles.Seats.Leave(driver).Should().BeFalse();
        builder.Run();
        builder.Told.Should().Contain(told => told.Type == VehicleEventType.Blocked);
        builder.Vehicles.IsDriven(builder.Vehicle).Should().BeTrue();
    }

    [Fact]
    public void WithNoWaterInTheGameItLiesOnTheGroundAndThatIsToldOnce()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("MotorBoat").WithVehicle(VehiclesExtension.RowingBoat, new Vector3(6, 0, 0), id: "00000000000000c2");
        builder.Build();
        builder.Run(2);
        builder.Place.Y.Should().BeApproximately(0, 0.05f);
        builder.LogText().Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().ContainSingle().Which.Should().Contain("Water");
    }

    [Fact]
    public void DrivingABoatAllocatesNothing()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithPreset("MotorBoat");
        builder.Build();
        builder.SitDown();
        builder.Drive(1);
        builder.Run(3);
        Allocations.Least(() => builder.Run()).Should().Be(0);
    }
}
