using System.Numerics;
using AwesomeAssertions;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Navigation.Ground;
using Xunit;

namespace Straylight.Framework.Gameplay.Navigation.Tests.Ground;

/// <summary>The walkable ground built from the physics world in tiles, and the ways found over it.</summary>
public sealed class PathFinderTests
{
    [Fact]
    public void AFloorIsBuiltIntoTilesAtTheFirstUpdate()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        PathFinder paths = builder.Build();
        builder.Floor(0, 0, 10, 10, 0);

        builder.Frame();

        paths.TileCount.Should().BeGreaterThan(16);
        paths.PolygonCount.Should().BeGreaterThan(0);
        paths.IsBuilding.Should().BeFalse();
        paths.IsWalkable(new Vector3(3, 0, 4)).Should().BeTrue();
        paths.IsWalkable(new Vector3(3, 2, 4)).Should().BeFalse();
        paths.IsWalkable(new Vector3(12, 0, 4)).Should().BeFalse();
    }

    [Fact]
    public void AStraightWayAcrossTilesIsOneLineWithAPointWhereverItCrossesIntoAnotherPolygon()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        builder.Build();
        builder.Floor(0, 0, 10, 10, 0);
        builder.Frame();

        Vector3[] points = builder.FindPath(new Vector3(-8, 0, 0.1f), new Vector3(8, 0, 0.1f));

        points.Length.Should().BeGreaterThan(4);
        points[0].X.Should().BeApproximately(-8, 0.01f);
        points[^1].X.Should().BeApproximately(8, 0.01f);
        for (int i = 0; i < points.Length; i++)
        {
            points[i].Z.Should().BeApproximately(0.1f, 0.01f);
            points[i].Y.Should().BeApproximately(0, 0.01f);
            if (i > 0)
            {
                points[i].X.Should().BeGreaterThan(points[i - 1].X);
            }
        }
    }

    [Fact]
    public void TheGroundLiesOnTheFloorItWasBuiltFromWhateverTheFloorsHeight()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        PathFinder paths = builder.Build();
        builder.Floor(0, 0, 10, 10, 0.37f);
        builder.Floor(30, 0, 10, 10, -2.04f);
        builder.Frame();

        Vector3[] upper = builder.FindPath(new Vector3(-6, 0.37f, 3), new Vector3(7, 0.37f, -4));
        Vector3[] lower = builder.FindPath(new Vector3(24, -2.04f, 1), new Vector3(36, -2.04f, -5));

        upper.Length.Should().BeGreaterThan(1);
        lower.Length.Should().BeGreaterThan(1);
        for (int i = 0; i < upper.Length; i++)
        {
            upper[i].Y.Should().BeApproximately(0.37f, 0.01f);
        }

        for (int i = 0; i < lower.Length; i++)
        {
            lower[i].Y.Should().BeApproximately(-2.04f, 0.01f);
        }

        paths.FindNearest(new Vector3(0, 1, 0), 2, out Vector3 walkable).Should().BeTrue();
        walkable.Y.Should().BeApproximately(0.37f, 0.01f);
    }

    [Fact]
    public void AWayGoesRoundABoxClearOfItByTheWalkersRadius()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        builder.Build();
        builder.Floor(0, 0, 10, 10, 0);
        builder.Box(new Vector3(0, 1, 0), new Vector3(1, 1, 1));
        builder.Frame();

        Vector3[] points = builder.FindPath(new Vector3(-5, 0, 0), new Vector3(5, 0, 0));

        points[^1].X.Should().BeApproximately(5, 0.01f);
        PathFinderTestsBuilder.LengthAcross(points).Should().BeGreaterThan(10.2f).And.BeLessThan(11.5f);
        float margin = builder.Options.WalkerRadius - builder.Options.CellSize;
        PathFinderTestsBuilder.KeepsOutOf(points, new Vector2(-1, -1), new Vector2(1, 1), margin).Should().BeTrue();
    }

    [Fact]
    public void AWayUpARampKeepsToItsSlope()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        builder.Build();
        builder.Floor(0, 0, 4, 3, 0);
        builder.Ramp(new Vector3(4, 0, 0), new Vector3(10, 1.5f, 0), 1.5f);
        builder.Floor(13, 0, 3, 3, 1.5f);
        builder.Frame();

        Vector3[] points = builder.FindPath(new Vector3(0, 0, 0), new Vector3(14, 1.5f, 0));

        points[^1].X.Should().BeApproximately(14, 0.01f);
        points[^1].Y.Should().BeApproximately(1.5f, 0.01f);
        for (int i = 0; i < points.Length; i++)
        {
            float ground = Math.Clamp((points[i].X - 4) / 6, 0, 1) * 1.5f;
            points[i].Y.Should().BeApproximately(ground, 0.05f);
        }
    }

    [Fact]
    public void TheGroundOfAnUpperFloorIsKeptApartFromTheOneUnderIt()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        PathFinder paths = builder.Build();
        builder.Floor(0, 0, 8, 8, 0);
        builder.Floor(0, 0, 4, 4, 3);
        builder.Frame();

        Vector3[] above = builder.FindPath(new Vector3(-3, 3, -3), new Vector3(3, 3, 3));
        Vector3[] below = builder.FindPath(new Vector3(-6, 0, -6), new Vector3(6, 0, 6));

        above.Should().OnlyContain(point => MathF.Abs(point.Y - 3) < 0.15f);
        below.Should().OnlyContain(point => MathF.Abs(point.Y) < 0.15f);
        paths.IsWalkable(new Vector3(0, 0, 0)).Should().BeTrue();
        paths.IsWalkable(new Vector3(0, 3, 0)).Should().BeTrue();
    }

    [Fact]
    public void AnEndThatCannotBeReachedEndsTheWayAtTheNearestPointThatCan()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        builder.Build();
        builder.Floor(-5, 0, 4, 4, 0);
        builder.Floor(6, 0, 4, 4, 0);
        builder.Frame();

        Vector3[] points = builder.FindPath(new Vector3(-5, 0, 0), new Vector3(3, 0, 0));

        points.Should().NotBeEmpty();
        points[^1].X.Should().BeApproximately(-1 - builder.Options.WalkerRadius, 0.25f);
        points[^1].Z.Should().BeApproximately(0, 0.25f);
    }

    [Fact]
    public void NoGroundNearAnEndGivesNoWay()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        builder.Build();
        builder.Floor(0, 0, 5, 5, 0);
        builder.Frame();

        builder.FindPath(new Vector3(0, 0, 0), new Vector3(30, 0, 0)).Should().BeEmpty();
        builder.FindPath(new Vector3(0, 10, 0), new Vector3(1, 0, 0)).Should().BeEmpty();
    }

    [Fact]
    public void TheNearestGroundToAPointInsideABoxIsBesideIt()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        PathFinder paths = builder.Build();
        builder.Floor(0, 0, 10, 10, 0);
        builder.Box(new Vector3(0, 1, 0), new Vector3(1, 1, 1));
        builder.Frame();

        paths.IsWalkable(new Vector3(0.2f, 0, 0)).Should().BeFalse();
        paths.FindNearest(new Vector3(0.2f, 0, 0), 2, out Vector3 walkable).Should().BeTrue();
        paths.FindNearest(new Vector3(0.2f, 0, 0), 0.5f, out _).Should().BeFalse();

        float cell = builder.Options.CellSize;
        float clear = 1 + builder.Options.WalkerRadius;
        MathF.Max(MathF.Abs(walkable.X), MathF.Abs(walkable.Z)).Should().BeInRange(clear - cell, clear + cell * 2);
        walkable.Y.Should().BeApproximately(0, 0.01f);
    }

    [Fact]
    public void AnObstacleIsWalkedRoundOnceTheGroundUnderItHasSettled()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        PathFinder paths = builder.Build();
        builder.Floor(0, 0, 10, 10, 0);
        builder.Frame();
        Vector3 from = new Vector3(-5, 0, 0);
        Vector3 to = new Vector3(5, 0, 0);

        Entity cart = builder.Cart(new Vector3(0, 1, 30), new Vector3(1, 1, 1));
        builder.Frame();
        builder.Physics.MoveKinematic(cart, new Vector3(0, 1, 0), Quaternion.Identity);
        builder.Run(builder.Options.SettleSeconds * 0.5f);
        Vector3[] before = builder.FindPath(from, to);
        bool waiting = paths.IsBuilding;
        builder.Run(builder.Options.SettleSeconds);
        Vector3[] after = builder.FindPath(from, to);

        waiting.Should().BeTrue();
        PathFinderTestsBuilder.LengthAcross(before).Should().BeApproximately(10, 0.01f);
        paths.IsBuilding.Should().BeFalse();
        PathFinderTestsBuilder.KeepsOutOf(after, new Vector2(-1, -1), new Vector2(1, 1), 0.1f).Should().BeTrue();
    }

    [Fact]
    public void ARemovedObstacleOpensTheWayAgain()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        builder.Build();
        builder.Floor(0, 0, 10, 10, 0);
        Entity wall = builder.Box(new Vector3(0, 1, 0), new Vector3(0.5f, 1, 10));
        builder.Frame();
        Vector3[] closed = builder.FindPath(new Vector3(-5, 0, 0), new Vector3(5, 0, 0));

        builder.Physics.RemoveBody(wall);
        builder.Frame();
        Vector3[] open = builder.FindPath(new Vector3(-5, 0, 0), new Vector3(5, 0, 0));

        closed[^1].X.Should().BeLessThan(0);
        open[^1].X.Should().BeApproximately(5, 0.01f);
    }

    [Fact]
    public void GroundNeverBuiltIsBuiltAtOnceOnTheWorkersAndChangedGroundAFewTilesAFrame()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        PathFinder paths = builder.WithWorkers(3).Build();
        builder.Floor(0, 0, 20, 20, 0);
        builder.Frame();
        int first = paths.BuiltLastUpdate;
        int tiles = paths.TileCount;

        Entity wall = builder.Cart(new Vector3(0, 10, 0), new Vector3(15, 1, 0.5f));
        builder.Frame();
        builder.Physics.MoveKinematic(wall, new Vector3(0, 1, 0), Quaternion.Identity);
        builder.Run(builder.Options.SettleSeconds + 0.05f);
        int most = 0;
        int frames = 0;
        while (paths.IsBuilding && frames < 100)
        {
            builder.Frame();
            most = Math.Max(most, paths.BuiltLastUpdate);
            frames++;
        }

        first.Should().Be(tiles);
        most.Should().Be(builder.Options.RebuildsPerFrame);
        paths.IsBuilding.Should().BeFalse();
        builder.Physics.HasBody(wall).Should().BeTrue();
    }

    [Fact]
    public void ARebuildAskedForBuildsTheAreaAtTheNextUpdate()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        PathFinder paths = builder.Build();
        builder.Floor(0, 0, 10, 10, 0);
        builder.Frame();

        paths.Rebuild(new Bounds(new Vector3(-1, -1, -1), new Vector3(1, 1, 1)));
        builder.Frame();

        paths.BuiltLastUpdate.Should().BeGreaterThan(0);
        paths.ChangedSlots.Length.Should().Be(paths.BuiltLastUpdate);
        paths.IsBuilding.Should().BeFalse();
    }

    [Fact]
    public void MovingAlongTheGroundSlidesAlongAWallInTheWay()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        PathFinder paths = builder.Build();
        builder.Floor(0, 0, 10, 10, 0);
        builder.Box(new Vector3(0, 1, 0), new Vector3(1, 1, 1));
        builder.Frame();
        Vector3 from = new Vector3(-1.5f, 0, -0.5f);
        paths.FindPolygon(from, 1, out int polygon, out Vector3 start).Should().BeTrue();

        Vector3 reached = paths.MoveAlong(polygon, start, new Vector3(-0.5f, 0, 0), out int after);

        reached.X.Should().BeLessThan(-1.2f);
        reached.Z.Should().BeGreaterThan(-0.5f);
        paths.IsWalkable(reached).Should().BeTrue();
        after.Should().NotBe(PathFinder.None);
    }

    [Fact]
    public void AWallThatComesAndGoesIsKnownInTheNextFrame()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        builder.Build();
        builder.Floor(0, 0, 10, 10, 0);
        builder.Frame();
        Vector3 from = new Vector3(-5, 0, 0);
        Vector3 to = new Vector3(5, 0, 0);

        Entity wall = builder.Box(new Vector3(0, 1, 0), new Vector3(0.5f, 1, 10));
        builder.Frame();
        Vector3[] closed = builder.FindPath(from, to);
        builder.Physics.RemoveBody(wall);
        builder.Frame();
        Vector3[] open = builder.FindPath(from, to);

        closed[^1].X.Should().BeLessThan(0);
        open[^1].X.Should().BeApproximately(5, 0.01f);
    }

    [Fact]
    public void ASearchWithNoEndAnswers()
    {
        using PathFinderTestsBuilder builder = new PathFinderTestsBuilder();
        PathFinder paths = builder.Build();
        builder.Floor(0, 0, 10, 10, 0);
        builder.Frame();

        paths.FindNearest(new Vector3(0, 1, 0), 1e30f, out Vector3 nearest).Should().BeTrue();
        paths.FindNearest(new Vector3(50, 0, 0), 5000, out Vector3 edge).Should().BeTrue();
        paths.FindNearest(new Vector3(1e30f, 0, 0), 2, out _).Should().BeFalse();
        paths.FindNearest(new Vector3(float.NaN, 0, 0), 2, out _).Should().BeFalse();

        nearest.Y.Should().BeApproximately(0, 0.01f);
        nearest.X.Should().BeApproximately(0, 0.01f);
        edge.X.Should().BeInRange(9, 10);
    }
}
