using System.Numerics;
using Straylight.Extensions.Vehicles.Marks;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Extensions.Vehicles.Tests.Marks;

public class WheelMarksTests
{
    [Fact]
    public void DrivingLeavesNothingAndLockedWheelsLeaveTheirWay()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        builder.Build();
        builder.SitDown();
        builder.SpeedUp(14);
        Marks(builder).Should().BeEmpty();
        float from = builder.Place.Z;

        builder.Drive(0, 0, 1, 1);
        builder.RunUntilSlower(0.1f);

        List<Entity> marks = Marks(builder);
        marks.Count.Should().BeInRange(12, 100);
        foreach (Entity mark in marks)
        {
            Vector3 place = builder.Game.Transforms.GetWorldPosition(mark);
            place.Y.Should().BeApproximately(0.008f, 0.01f);
            place.Z.Should().BeInRange(from - 3, builder.Place.Z + 3);
            MathF.Abs(MathF.Abs(place.X - builder.Place.X) - 0.7f).Should().BeLessThan(0.4f);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void AStartThatSpinsTheVansWheelsLeavesNothing(float throttle)
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("Van");
        builder.Build();
        builder.SitDown();

        builder.Drive(throttle);
        builder.Run(90);

        Marks(builder).Should().BeEmpty();
    }

    [Fact]
    public void TheMarksOfASlideLieUnderTheMiddlesOfTheWheels()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        builder.Build();
        builder.SitDown();
        builder.SpeedUp(14);
        List<Vector2>[] ways = new List<Vector2>[4];
        for (int i = 0; i < ways.Length; i++)
        {
            ways[i] = new List<Vector2>();
        }

        builder.Drive(0, 1, 0, 1);
        WheelState[] wheels = new WheelState[4];
        while (builder.Speed > 2)
        {
            builder.Run();
            builder.Physics.Wheels.GetWheels(builder.Vehicle, wheels);
            Matrix4x4 place = builder.Game.Transforms.GetWorld(builder.Vehicle);
            for (int i = 0; i < wheels.Length; i++)
            {
                Vector3 middle = Vector3.Transform(wheels[i].Position, place);
                ways[i].Add(new Vector2(middle.X, middle.Z));
            }
        }

        List<Entity> marks = Marks(builder);
        marks.Count.Should().BeGreaterThan(8);
        foreach (Entity mark in marks)
        {
            Vector3 place = builder.Game.Transforms.GetWorldPosition(mark);
            float nearest = ways.Min(way => DistanceTo(way, new Vector2(place.X, place.Z)));
            nearest.Should().BeLessThan(0.04f);
        }
    }

    [Fact]
    public void AWheelThatStrikesAKerbLeavesNoMarkAcrossItsEdge()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar")
            .WithWall(new Vector3(-52, 0, 60), new Vector3(100, 0.12f, 200), "00000000000000d1");
        builder.Build();
        builder.SitDown();
        builder.SpeedUp(14);

        builder.Drive(0, 1, 0, 1);
        builder.Run(0.5f);
        builder.Drive(0, 0, 0, 1);
        builder.RunUntilSlower(0.1f);

        builder.Place.X.Should().BeLessThan(-1.2f, "it went against the kerb");
        List<Entity> marks = Marks(builder);
        marks.Count.Should().BeGreaterThan(8);
        foreach (Entity mark in marks)
        {
            Matrix4x4 place = builder.Game.Transforms.GetWorld(mark);
            place.M22.Should().BeGreaterThan(0.99f, "it lies flat");
        }
    }

    [Fact]
    public void ThereAreNeverMoreThanTheMostAndTheyGoWithTheGame()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        builder.Build();
        builder.SitDown();
        for (int i = 0; i < 4; i++)
        {
            builder.SpeedUp(14);
            builder.Drive(0, 0, 1, 1);
            builder.RunUntilSlower(0.1f);
        }

        Marks(builder).Count.Should().BeLessThanOrEqualTo(WheelMarks.Most);
    }

    private static float DistanceTo(List<Vector2> way, Vector2 point)
    {
        float nearest = float.MaxValue;
        for (int i = 1; i < way.Count; i++)
        {
            Vector2 run = way[i] - way[i - 1];
            float share = Math.Clamp(Vector2.Dot(point - way[i - 1], run) / Math.Max(run.LengthSquared(), 1e-6f), 0, 1);
            nearest = Math.Min(nearest, Vector2.Distance(point, way[i - 1] + (run * share)));
        }

        return nearest;
    }

    private static List<Entity> Marks(VehicleTableTestsBuilder builder)
    {
        List<Entity> marks = new List<Entity>();
        foreach (Entity entity in builder.Game.Graphics!.Meshes.Entities)
        {
            string name = builder.Game.Graphics.Meshes.GetMesh(entity)?.Name ?? string.Empty;
            if (name.StartsWith("Vehicle/Mark/", StringComparison.Ordinal))
            {
                marks.Add(entity);
            }
        }

        return marks;
    }
}
