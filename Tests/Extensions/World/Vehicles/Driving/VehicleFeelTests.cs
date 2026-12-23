using System.Numerics;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Tests.Driving;

/// <summary>How each preset drives, against the numbers measured as it was designed, with 15 % of room.</summary>
public class VehicleFeelTests
{
    private const float Fifty = 50 / 3.6f;
    private const float Room = 0.15f;

    [Theory]
    [InlineData("SmallCar", 5.2f, 86)]
    [InlineData("Van", 5.8f, 76)]
    [InlineData("Truck", 8.3f, 62)]
    [InlineData("Motorcycle", 5.1f, 86)]
    public void ItGathersSpeedAndKeepsToItsTop(string name, float seconds, float top)
    {
        using VehicleTableTestsBuilder builder = OnTheRoad(name);
        float at = 0;
        float fastest = 0;
        builder.Drive(1);
        for (int i = 0; i < 40 * 60; i++)
        {
            builder.Run();
            fastest = MathF.Max(fastest, builder.Speed);
            if (at == 0 && builder.Speed >= Fifty)
            {
                at = (i + 1) / 60f;
            }
        }

        TestContext.Current.TestOutputHelper!.WriteLine(name + ": 0 to 50 in " + at + " s, top " + (fastest * 3.6f) + " km/h");
        at.Should().BeInRange(seconds * (1 - Room), seconds * (1 + Room));
        (fastest * 3.6f).Should().BeInRange(top * 0.93f, top * 1.07f);
    }

    [Theory]
    [InlineData("SmallCar", 12)]
    [InlineData("Van", 11.7f)]
    [InlineData("Truck", 12)]
    [InlineData("Motorcycle", 17.5f)]
    public void ItStopsFromFifty(string name, float metres)
    {
        using VehicleTableTestsBuilder builder = OnTheRoad(name);
        builder.SpeedUp(Fifty + 0.3f);
        Vector3 from = builder.Place;

        builder.Drive(0, brake: 1);
        builder.RunUntilSlower(0.05f);

        float stopped = Vector3.Distance(from, builder.Place);
        TestContext.Current.TestOutputHelper!.WriteLine(name + ": stops in " + stopped + " m");
        stopped.Should().BeInRange(metres * (1 - Room), metres * (1 + Room));
    }

    [Theory]
    [InlineData("SmallCar", 91)]
    [InlineData("Van", 92)]
    [InlineData("Truck", 91)]
    [InlineData("Motorcycle", 120)]
    public void ItRollsOutWithNothingPressed(string name, float metres)
    {
        using VehicleTableTestsBuilder builder = OnTheRoad(name);
        builder.SpeedUp(Fifty);
        Vector3 from = builder.Place;

        builder.Drive(0);
        builder.RunUntilSlower(0.2f);

        float rolled = Vector3.Distance(from, builder.Place);
        TestContext.Current.TestOutputHelper!.WriteLine(name + ": rolls " + rolled + " m");
        rolled.Should().BeInRange(metres * (1 - Room), metres * (1 + Room));
    }

    [Theory]
    [InlineData("SmallCar", 10)]
    [InlineData("Van", 13.2f)]
    [InlineData("Truck", 15.9f)]
    [InlineData("Motorcycle", 5.9f)]
    public void ItTurnsInACircleOfItsSize(string name, float metres)
    {
        using VehicleTableTestsBuilder builder = OnTheRoad(name);
        VehicleFile file = builder.Vehicles.GetFile(builder.Vehicle);
        Vector3 least = new Vector3(float.MaxValue);
        Vector3 most = new Vector3(float.MinValue);
        for (int i = 0; i < 40 * 60; i++)
        {
            float throttle = 0;
            if (builder.Speed < 2)
            {
                throttle = 0.5f;
            }

            builder.Drive(throttle, 1);
            builder.Run();
            if (i > 8 * 60)
            {
                least = Vector3.Min(least, builder.Place);
                most = Vector3.Max(most, builder.Place);
            }
        }

        float circle = ((most.X - least.X + most.Z - least.Z) * 0.5f) + (2 * file.Wheels.Axles[0].HalfTrack) + file.Wheels.Width;
        TestContext.Current.TestOutputHelper!.WriteLine(name + ": a circle of " + circle + " m");
        circle.Should().BeInRange(metres * (1 - Room), metres * (1 + Room));
    }

    [Theory]
    [InlineData("SmallCar", 3.55f)]
    [InlineData("Van", 3.94f)]
    [InlineData("Truck", 2.36f)]
    [InlineData("Motorcycle", 24.7f)]
    public void FullLockAtFullSpeedLeansItAndNeverRollsIt(string name, float degrees)
    {
        using VehicleTableTestsBuilder builder = OnTheRoad(name);
        builder.SpeedUp(builder.Vehicles.GetFile(builder.Vehicle).Drive.TopSpeed - 1.5f);
        float leaned = 0;
        float side = 1;
        for (int i = 0; i < 12 * 60; i++)
        {
            if (i % 180 == 179)
            {
                side = -side;
            }

            builder.Drive(1, side);
            builder.Run();
            leaned = MathF.Max(leaned, builder.Lean);
        }

        TestContext.Current.TestOutputHelper!.WriteLine(name + ": leans " + leaned + " degrees");
        leaned.Should().BeInRange(degrees * (1 - Room), degrees * (1 + Room));
    }

    [Theory]
    [InlineData("SmallCar", 0)]
    [InlineData("SmallCar", 35)]
    [InlineData("Van", 0)]
    [InlineData("Van", 35)]
    [InlineData("Truck", 0)]
    [InlineData("Truck", 35)]
    [InlineData("Motorcycle", 0)]
    [InlineData("Motorcycle", 35)]
    public void OverAKerbAtThirtyItRollsOnUpright(string name, float yaw)
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset(name, 0, yaw)
            .WithWall(new Vector3(0, 0, 60), new Vector3(200, 0.12f, 80), "00000000000000b1");
        builder.Build();
        builder.SitDown();
        builder.Run(2);
        builder.SpeedUp(30 / 3.6f);
        float leaned = 0;
        float highest = 0;
        float slowest = float.MaxValue;
        while (builder.Place.Z < 32)
        {
            float ask = builder.Speed < 30 / 3.6f ? 0.3f : 0;
            builder.Drive(ask);
            builder.Run();
            leaned = MathF.Max(leaned, builder.Lean);
            highest = MathF.Max(highest, builder.Place.Y);
            slowest = MathF.Min(slowest, builder.Speed);
        }

        int knocks = builder.Told.Count(told => told.Type == VehicleEventType.Crashed);
        TestContext.Current.TestOutputHelper!.WriteLine(name + " at " + yaw + ": leans " + leaned + " degrees, " + highest + " m high, not under " + (slowest * 3.6f) + " km/h, " + knocks + " knocks");
        leaned.Should().BeLessThan(name == "Motorcycle" ? 30 : 12);
        highest.Should().BeLessThan(0.35f, "it does not take off");
        (slowest * 3.6f).Should().BeGreaterThan(18);
        knocks.Should().Be(0);
    }

    [Theory]
    [InlineData("SmallCar", 43.8f)]
    [InlineData("Van", 36.8f)]
    [InlineData("Truck", 22.3f)]
    [InlineData("Motorcycle", 60.6f)]
    public void ItClimbsAStreetOfOneInFive(string name, float metres)
    {
        using VehicleTableTestsBuilder builder = OnTheRoad(name, 0.2f);
        Vector3 from = builder.Place;

        builder.Drive(1);
        builder.Run(8);

        float climbed = Vector3.Distance(from, builder.Place);
        TestContext.Current.TestOutputHelper!.WriteLine(name + ": climbs " + climbed + " m in 8 s");
        climbed.Should().BeInRange(metres * (1 - Room), metres * (1 + Room));
    }

    [Theory]
    [InlineData("SmallCar", 0)]
    [InlineData("SmallCar", 90)]
    [InlineData("Van", 0)]
    [InlineData("Van", 90)]
    [InlineData("Truck", 0)]
    [InlineData("Truck", 90)]
    [InlineData("Motorcycle", 0)]
    [InlineData("Motorcycle", 90)]
    public void ParkedOnAStreetOfOneInFiveItStaysAndSleeps(string name, float yaw)
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad(0.2f).WithPreset(name, 0.2f, yaw);
        builder.Build();
        builder.Run(1);
        Vector3 from = builder.Place;

        builder.Run(30);

        Vector3.Distance(from, builder.Place).Should().BeLessThan(0.02f);
        builder.Physics.Wheels.IsResting(builder.Vehicle).Should().BeTrue();
    }

    [Fact]
    public void ADriverWhoPressesNothingStandsOnTheSlopeToo()
    {
        using VehicleTableTestsBuilder builder = OnTheRoad("SmallCar", 0.2f);
        Vector3 from = builder.Place;

        builder.Run(20);

        Vector3.Distance(from, builder.Place).Should().BeLessThan(0.05f);
        builder.Physics.Wheels.IsResting(builder.Vehicle).Should().BeTrue();
        builder.Drive(1);
        builder.Run(3);
        builder.Speed.Should().BeGreaterThan(4);
    }

    private static VehicleTableTestsBuilder OnTheRoad(string name, float slope = 0)
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad(slope).WithPreset(name, slope);
        builder.Build();
        builder.SitDown();
        builder.Run(2);
        return builder;
    }
}
