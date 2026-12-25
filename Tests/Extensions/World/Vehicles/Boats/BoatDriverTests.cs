using System.Numerics;
using Straylight.Framework.Audio;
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
    public void ItsOarsPullUnderTheWaterComeBackOverItAndLieStillWithNobodyRowing()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithPreset("RowingBoat");
        builder.Build();
        builder.SitDown();
        builder.Run(2);
        Vector3 rest = Blade(builder);
        builder.Drive(1);
        builder.Run(4.4f);
        float lowest = float.MaxValue;
        float highest = float.MinValue;
        float pulled = 0;
        float returned = 0;
        Vector3 before = Blade(builder);
        for (int i = 0; i < 132; i++)
        {
            builder.Run();
            Vector3 now = Blade(builder);
            float level = Vector3.Transform(now, builder.Game.Transforms.GetWorld(builder.Vehicle)).Y;
            lowest = MathF.Min(lowest, level);
            highest = MathF.Max(highest, level);
            if (level < -0.02f)
            {
                pulled += now.Z - before.Z;
            }
            else
            {
                returned += now.Z - before.Z;
            }

            before = now;
        }

        TestContext.Current.TestOutputHelper!.WriteLine("blade " + lowest + " to " + highest + " m over the water, pulls " + pulled + ", comes back " + returned);
        lowest.Should().BeLessThan(-0.05f);
        highest.Should().BeGreaterThan(0.12f);
        pulled.Should().BeLessThan(-0.8f, "it goes toward the stern in the water");
        returned.Should().BeGreaterThan(0.8f);
        builder.StandUp();
        builder.Run();
        Vector3.Distance(Blade(builder), rest).Should().BeLessThan(0.001f);
    }

    [Fact]
    public void TheRowersHandsStayOnTheHandles()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithPreset("RowingBoat");
        builder.Build();
        builder.SitDown();
        builder.Drive(1);
        float farthest = 0;
        Vector3 least = new Vector3(float.MaxValue);
        Vector3 most = new Vector3(float.MinValue);
        for (int i = 0; i < 300; i++)
        {
            builder.Run();
            Vehicle boat = builder.Vehicles.Get(builder.Vehicle);
            Vector3 left = builder.Vehicles.Seats.FindHold(boat, boat.File.Seats[0].LeftHand);
            Vector3 right = builder.Vehicles.Seats.FindHold(boat, boat.File.Seats[0].RightHand);
            Entity oar = builder.Vehicles.FindPart(builder.Vehicle, "oar.L");
            Transform turned = builder.Game.Transforms.GetLocal(oar);
            Vector3 handle = turned.Position + Vector3.Transform(new Vector3(-0.366f, 0.09f, 0), turned.Rotation);
            farthest = MathF.Max(farthest, Vector3.Distance(right, handle));
            left.X.Should().BeNegative();
            least = Vector3.Min(least, right);
            most = Vector3.Max(most, right);
        }

        farthest.Should().BeLessThan(0.05f);
        (most.Z - least.Z).Should().BeInRange(0.25f, 0.6f, "they go to and fro with it");
    }

    [Fact]
    public void TheMotorBoatsHandsGoWithItsWheelAndNotWithItsMotor()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithLake().WithPreset("MotorBoat");
        builder.Build();
        builder.SitDown();
        builder.Drive(0, 1);
        builder.Run(1.5f);

        Vehicle boat = builder.Vehicles.Get(builder.Vehicle);
        Vector3 hand = boat.File.Seats[0].LeftHand;
        Vector3 held = builder.Vehicles.Seats.FindHold(boat, hand);

        Vector3.Distance(held, hand).Should().BeInRange(0.1f, 0.33f);
        Vector3.Distance(held, new Vector3(0.3f, 0.98f, 0.25f)).Should().BeLessThan(0.2f, "it is on the rim");
    }

    [Fact]
    public void EachStrokeIsHeard()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Heard().WithLake().WithPreset("RowingBoat");
        builder.Build();
        builder.SitDown();
        builder.Run(2);
        AudioStatistics statistics = new AudioStatistics();
        builder.Game.Audio!.GetStatistics(ref statistics);
        int before = statistics.Voices;

        builder.Drive(1);
        builder.Run(0.1f);

        builder.Game.Audio!.GetStatistics(ref statistics);
        statistics.Voices.Should().Be(before + 1);
    }

    private static Vector3 Blade(VehicleTableTestsBuilder builder)
    {
        Entity oar = builder.Vehicles.FindPart(builder.Vehicle, "oar.L");
        Transform turned = builder.Game.Transforms.GetLocal(oar);
        return turned.Position + Vector3.Transform(new Vector3(1.164f, -0.29f, 0), turned.Rotation);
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
