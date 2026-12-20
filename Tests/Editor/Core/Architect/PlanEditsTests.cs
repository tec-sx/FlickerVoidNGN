using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Gameplay.Architect.Plans;

namespace Straylight.Editor.Core.Tests.Architect;

public sealed class PlanEditsTests
{
    private const int Top = PlanEditsTestsBuilder.FirstWall + 2;

    [Fact]
    public void APushedWallSlidesItsEndsAlongTheAngledWallsMeetingIt()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Trapezoid();
        PlanWall top = storey.FindWall(Top)!;
        Vector2 normal = PlanEdits.GetNormal(storey, top);

        float pushed = PlanEdits.PushWall(storey, Top, -2, 0);

        normal.Y.Should().BeApproximately(1, 1e-4f);
        pushed.Should().BeApproximately(-2, 1e-4f);
        Vector2 right = PlanEditsTestsBuilder.PointOf(storey, 3);
        Vector2 left = PlanEditsTestsBuilder.PointOf(storey, 4);
        right.X.Should().BeApproximately(5.5f, 1e-3f);
        right.Y.Should().BeApproximately(2, 1e-3f);
        left.X.Should().BeApproximately(0.5f, 1e-3f);
        left.Y.Should().BeApproximately(2, 1e-3f);
    }

    [Fact]
    public void APushPastTheOppositeWallStopsShortAndKeepsThePlanSound()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();

        float pushed = PlanEdits.PushWall(storey, Top, -10, 0);

        pushed.Should().BeGreaterThan(-4);
        pushed.Should().BeLessThan(-3.5f);
        PlanEditsTestsBuilder.HasNumbers(storey).Should().BeTrue();
        PlanEdits.IsSound(storey).Should().BeTrue();
    }

    [Fact]
    public void AWallPushedIntoWallsThatMeetShrinksNoShorterThanTheShortestWall()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Narrowing();

        PlanEdits.PushWall(storey, Top, 20, 0);

        Vector2 right = PlanEditsTestsBuilder.PointOf(storey, 3);
        Vector2 left = PlanEditsTestsBuilder.PointOf(storey, 4);
        float length = PlanEditsTestsBuilder.Distance(right, left);
        length.Should().BeGreaterThanOrEqualTo(PlanEdits.ShortestWall);
        length.Should().BeLessThan(0.2f);
        PlanEditsTestsBuilder.HasNumbers(storey).Should().BeTrue();
        PlanEdits.IsSound(storey).Should().BeTrue();
    }

    [Fact]
    public void ACornerMovedAcrossAWallStopsShortOfIt()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();

        PlanEdits.MoveCorner(storey, 3, new Vector2(3, -2), 0);

        Vector2 corner = PlanEditsTestsBuilder.PointOf(storey, 3);
        corner.Y.Should().BeGreaterThan(0);
        PlanEdits.IsSound(storey).Should().BeTrue();
    }

    [Fact]
    public void ACornerMovedThroughTheWallFacingItStopsBeforeTheOutsideTurnsInsideOut()
    {
        Vector2[] points = new Vector2[] { new Vector2(0, 0), new Vector2(6, 0), new Vector2(3, 4) };
        PlanStorey storey = PlanEditsTestsBuilder.Outline(points);

        PlanEdits.MoveCorner(storey, 3, new Vector2(3, -4), 0);

        Vector2 corner = PlanEditsTestsBuilder.PointOf(storey, 3);
        corner.Y.Should().BeGreaterThan(0);
    }

    [Fact]
    public void FindsAPlanUnsoundWhenWallsCross()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();
        PlanCorner corner = storey.FindCorner(3)!;

        corner.X = 3;
        corner.Z = -2;

        PlanEdits.IsSound(storey).Should().BeFalse();
    }

    [Fact]
    public void ARoomsAreaIsItsFloorsInSquareMetres()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();
        PlanEdits.SyncRooms(storey);

        float area = PlanEdits.GetRoomArea(storey, storey.Rooms[0]);

        area.Should().BeApproximately(24, 0.01f, "the rectangle is six metres by four");
    }

    [Fact]
    public void SplittingAnArcKeepsBothHalvesOnItsCircle()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();
        PlanWall bottom = storey.FindWall(PlanEditsTestsBuilder.FirstWall)!;
        PlanEdits.SetBulge(storey, bottom.Id, -1, 0);
        float length = PlanEdits.GetLength(storey, bottom);

        int corner = PlanEdits.SplitWall(storey, bottom.Id, length / 2);

        PlanWall second = storey.FindWall(storey.Walls[storey.Walls.Count - 1].Id)!;
        Vector2 middle = PlanEditsTestsBuilder.PointOf(storey, corner);
        middle.X.Should().BeApproximately(3, 0.02f);
        middle.Y.Should().BeApproximately(-1, 0.02f, "the split stands on the arc's middle");
        bottom.Bulge.Should().BeLessThan(0);
        second.Bulge.Should().BeApproximately(bottom.Bulge, 1e-4f, "the halves are alike");
    }
}
