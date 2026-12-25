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
        SpeedUp(builder);
        Marks(builder).Should().BeEmpty();
        float from = builder.Place.Z;

        builder.Drive(0, 0, 1, 1);
        builder.RunUntilSlower(0.1f);

        List<Entity> marks = Marks(builder);
        marks.Count.Should().BeInRange(12, 100);
        foreach (Entity mark in marks)
        {
            Vector3 place = builder.Game.Transforms.GetWorldPosition(mark);
            place.Y.Should().BeApproximately(0, 0.01f);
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
        builder.Game.Graphics!.MainView.Enabled = false;
        builder.SitDown();

        builder.Drive(throttle);
        builder.Run(90);

        Marks(builder).Should().BeEmpty();
    }

    [Fact]
    public void TheMarksOfASlideLieUnderTheMiddlesOfTheWheels()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        SpeedUp(builder);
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
        SpeedUp(builder);

        builder.Drive(0, 1, 0, 1);
        builder.Run(0.5f);
        builder.Drive(0, 0, 0, 1);
        builder.RunUntilSlower(0.1f);

        builder.Place.X.Should().BeLessThan(-1.2f, "it went against the kerb");
        List<Entity> marks = Marks(builder);
        marks.Count.Should().BeGreaterThan(8);
        foreach (Entity mark in marks)
        {
            Vector3 up = Vector3.Transform(Vector3.UnitZ, builder.Game.Transforms.GetWorldRotation(mark));
            up.Y.Should().BeGreaterThan(0.99f, "it lies flat");
        }
    }

    [Fact]
    public void AMarkComesUpWhereItsWheelBeganToSlideAndGoesOutWhereItTookHold()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        SpeedUp(builder);

        builder.Drive(0, 0, 1, 1);
        builder.RunUntilSlower(0.1f);

        List<Entity> marks = Marks(builder);
        int ends = 0;
        foreach (Entity mark in marks)
        {
            if (builder.Game.Graphics!.Decals.Get(mark).Material!.Name == WheelMarks.EndMaterial)
            {
                ends++;
                CountThatMeet(builder, marks, mark, -0.5f).Should().Be(1, "where its picture is whole the mark goes on");
                CountThatMeet(builder, marks, mark, 0.5f).Should().Be(0, "where its picture is gone nothing follows");
            }
        }

        ends.Should().BeGreaterThan(3).And.Match(count => count % 2 == 0, "a mark has two");
        marks.Count.Should().BeGreaterThan(ends);
    }

    [Fact]
    public void AShortSlideComesUpAndGoesOutTooAndIsNowhereCutOff()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        SpeedUp(builder);

        builder.Drive(0, 0, 1, 1);
        while (Marks(builder).Count == 0)
        {
            builder.Run();
        }

        builder.Run(2 * VehicleTableTestsBuilder.FrameSeconds);
        builder.Drive(0.2f);
        builder.Run(1);

        List<Entity> marks = Marks(builder);
        marks.Count.Should().BeGreaterThan(1);
        foreach (Entity mark in marks)
        {
            builder.Game.Graphics!.Decals.Get(mark).Material!.Name.Should().Be(WheelMarks.EndMaterial);
            CountThatMeet(builder, marks, mark, -0.5f).Should().Be(1);
            CountThatMeet(builder, marks, mark, 0.5f).Should().Be(0);
        }
    }

    [Fact]
    public void ThereAreNeverMoreThanTheMostAndTheyGoWithTheGame()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        builder.Build();
        builder.Game.Graphics!.MainView.Enabled = false;
        builder.SitDown();
        for (int i = 0; i < 4; i++)
        {
            builder.SpeedUp(14);
            builder.Drive(0, 0, 1, 1);
            builder.RunUntilSlower(0.1f);
        }

        Marks(builder).Count.Should().BeLessThanOrEqualTo(WheelMarks.Most);
    }

    [Fact]
    public void AMarkGoesWithTheGroundItLiesOn()
    {
        using VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().Drawn().WithRoad().WithPreset("SmallCar");
        SpeedUp(builder);
        builder.Drive(0, 0, 1, 1);
        builder.RunUntilSlower(0.1f);
        Marks(builder).Should().NotBeEmpty();

        builder.Game.Entities.Destroy(builder.Find("0000000000000001"));
        builder.Run();

        Marks(builder).Should().BeEmpty();
    }

    // On its way at 14 m/s: the marks are looked for in their table, so no picture is drawn.
    private static void SpeedUp(VehicleTableTestsBuilder builder)
    {
        builder.Build();
        builder.Game.Graphics!.MainView.Enabled = false;
        builder.SitDown();
        builder.SpeedUp(14);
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
        return new List<Entity>(builder.Game.Graphics!.Decals.Entities.ToArray());
    }

    // How many of the others begin or end where this one does, on its picture's left (-0.5) or right (0.5).
    private static int CountThatMeet(VehicleTableTestsBuilder builder, List<Entity> marks, Entity mark, float side)
    {
        Vector3 end = Vector3.Transform(new Vector3(side, 0, 0), builder.Game.Transforms.GetWorld(mark));
        int count = 0;
        foreach (Entity other in marks)
        {
            Matrix4x4 place = builder.Game.Transforms.GetWorld(other);
            float left = Vector3.Distance(end, Vector3.Transform(new Vector3(-0.5f, 0, 0), place));
            float right = Vector3.Distance(end, Vector3.Transform(new Vector3(0.5f, 0, 0), place));
            if (other != mark && Math.Min(left, right) < 0.001f)
            {
                count++;
            }
        }

        return count;
    }
}
