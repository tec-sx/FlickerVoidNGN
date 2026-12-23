using System.Numerics;
using Straylight.Extensions.Vehicles.Marks;
using Straylight.Framework.Entities;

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
        List<Entity> before = Marks(builder);
        float from = builder.Place.Z;
        foreach (Entity mark in before)
        {
            float along = builder.Game.Transforms.GetWorldPosition(mark).Z;
            along.Should().BeLessThan(10, "only the start spun a wheel");
        }

        builder.Drive(0, 0, 1, 1);
        builder.RunUntilSlower(0.1f);

        List<Entity> marks = Marks(builder);
        (marks.Count - before.Count).Should().BeInRange(12, 100);
        foreach (Entity mark in marks.Except(before))
        {
            Vector3 place = builder.Game.Transforms.GetWorldPosition(mark);
            place.Y.Should().BeApproximately(0.008f, 0.01f);
            place.Z.Should().BeInRange(from - 3, builder.Place.Z + 3);
            MathF.Abs(MathF.Abs(place.X - builder.Place.X) - 0.7f).Should().BeLessThan(0.4f);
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
