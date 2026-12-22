using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Presentation.Architect.Plans;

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
    public void TwoHalvesOfOneWallPushedTogetherStayStraight()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();
        PlanEdits.AddWall(storey, new Vector2(3, 2), new Vector2(6, 2), false);
        float along;
        PlanWall low = PlanEdits.FindWall(storey, new Vector2(6, 1), 0.1f, out along)!;
        PlanWall high = PlanEdits.FindWall(storey, new Vector2(6, 3), 0.1f, out along)!;
        List<int> walls = new List<int>();
        walls.Add(low.Id);
        walls.Add(high.Id);
        List<float> distances = new List<float>();
        distances.Add(1);
        distances.Add(1);

        float share = PlanEdits.PushWalls(storey, walls, distances, 0);

        share.Should().Be(1);
        PlanEditsTestsBuilder.PointOf(storey, low.From).Should().Be(new Vector2(7, 0));
        PlanEditsTestsBuilder.PointOf(storey, low.To).Should().Be(new Vector2(7, 2), "the corner the halves share moves once");
        PlanEditsTestsBuilder.PointOf(storey, high.To).Should().Be(new Vector2(7, 4));
    }

    [Fact]
    public void TwoWallsMeetingAtACornerPushedTogetherMoveItToWhereTheirLinesCross()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();
        List<int> walls = new List<int>();
        walls.Add(PlanEditsTestsBuilder.FirstWall);
        walls.Add(PlanEditsTestsBuilder.FirstWall + 1);
        List<float> distances = new List<float>();
        distances.Add(1);
        distances.Add(1);

        PlanEdits.PushWalls(storey, walls, distances, 0);

        PlanEditsTestsBuilder.PointOf(storey, 2).Should().Be(new Vector2(7, -1));
        PlanEditsTestsBuilder.PointOf(storey, 1).Should().Be(new Vector2(0, -1), "the bottom's other end slides along the left wall");
        PlanEditsTestsBuilder.PointOf(storey, 3).Should().Be(new Vector2(7, 4), "the right wall's other end slides along the top");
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
    public void ARoomDrawnAlongAShorterWallLeavesOneWallOnEachStretch()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();
        List<PlanOpening> freed = new List<PlanOpening>();
        PlanEdits.AddWall(storey, new Vector2(3, 1), new Vector2(3, 2), false);
        PlanEdits.AddRoom(storey, new Vector2(1, 1), new Vector2(3, 3), "Store");
        PlanEditsTestsBuilder.SpansAtX(storey, 3).Should().HaveCount(2, "the room's side runs over the short wall and past it");

        bool merged = PlanEdits.MergeOverlaps(storey, freed);

        merged.Should().BeTrue();
        List<Vector2> spans = PlanEditsTestsBuilder.SpansAtX(storey, 3);
        spans.Should().Equal(new Vector2(1, 2), new Vector2(2, 3));
        freed.Should().BeEmpty();
        PlanEdits.MergeOverlaps(storey, freed).Should().BeFalse("nothing overlaps any more");
    }

    [Fact]
    public void OfTwoWallsOnTheSameCornersTheFirstIsKeptWithBothDoorsInTheirPlaces()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();
        PlanEdits.AddWall(storey, new Vector2(3, 0), new Vector2(3, 4), false);
        PlanWall kept = storey.Walls[storey.Walls.Count - 1];
        PlanWall twin = new PlanWall(PlanEdits.NextId(storey), kept.To, kept.From, false);
        storey.Walls.Add(twin);
        PlanOpening first = new PlanOpening(PlanEdits.NextId(storey), kept.Id, 1);
        storey.Openings.Add(first);
        PlanOpening second = new PlanOpening(PlanEdits.NextId(storey), twin.Id, 1);
        second.Door = new PlanDoor();
        storey.Openings.Add(second);
        List<PlanOpening> freed = new List<PlanOpening>();

        PlanEdits.MergeOverlaps(storey, freed);

        storey.FindWall(twin.Id).Should().BeNull();
        storey.FindWall(kept.Id).Should().NotBeNull();
        first.Wall.Should().Be(kept.Id);
        first.Along.Should().BeApproximately(1, 0.001f);
        second.Wall.Should().Be(kept.Id);
        second.Along.Should().BeApproximately(3, 0.001f, "the twin ran the other way, so one metre from its start is three from the kept wall's");
        second.Door!.Outward.Should().BeFalse("it still opens to the same side");
    }

    [Fact]
    public void DeletingAWallJoinsTheHalvesItSplitWithTheirDoorsInPlace()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();
        List<int> inner = PlanEdits.AddWall(storey, new Vector2(3, 0), new Vector2(3, 4), false);
        PlanOpening bottom = PlanEditsTestsBuilder.AddDoorAt(storey, new Vector2(4.5f, 0));
        PlanOpening top = PlanEditsTestsBuilder.AddDoorAt(storey, new Vector2(1.5f, 4));
        List<PlanOpening> freed = new List<PlanOpening>();

        PlanEdits.RemoveWall(storey, inner[0], freed);

        storey.Walls.Should().HaveCount(4, "the bottom and the top are one wall each again");
        storey.Corners.Should().HaveCount(4);
        freed.Should().BeEmpty();
        PlanEditsTestsBuilder.OpeningPoint(storey, bottom).Should().Be(new Vector2(4.5f, 0));
        PlanEditsTestsBuilder.OpeningPoint(storey, top).Should().Be(new Vector2(1.5f, 4));
        bottom.Door!.Outward.Should().BeTrue("the joined wall runs the same way as the half it was on");
    }

    [Fact]
    public void JoinedHalvesThatRanOppositeWaysKeepEachDoorOpeningToItsSide()
    {
        Vector2[] points = new Vector2[] { new Vector2(3, 0), new Vector2(0, 0), new Vector2(6, 0), new Vector2(3, 2) };
        PlanStorey storey = PlanEditsTestsBuilder.Lines(points, new int[] { 1, 2, 1, 3, 1, 4 });
        PlanOpening left = PlanEditsTestsBuilder.AddDoorAt(storey, new Vector2(2, 0));
        PlanOpening right = PlanEditsTestsBuilder.AddDoorAt(storey, new Vector2(4, 0));
        List<PlanOpening> freed = new List<PlanOpening>();

        PlanEdits.RemoveWall(storey, PlanEditsTestsBuilder.FirstWall + 2, freed);

        storey.Walls.Should().HaveCount(1);
        right.Wall.Should().Be(left.Wall);
        PlanEditsTestsBuilder.OpeningPoint(storey, left).Should().Be(new Vector2(2, 0));
        PlanEditsTestsBuilder.OpeningPoint(storey, right).Should().Be(new Vector2(4, 0));
        left.Door!.Outward.Should().BeTrue("the joined wall runs the way the left half ran");
        right.Door!.Outward.Should().BeFalse("the right half ran the other way, so its flag turns to open to the same side");
    }

    [Fact]
    public void DeletingAWallLeavesASplitMadeElsewhereAndHalvesOfDifferentThickness()
    {
        PlanStorey storey = PlanEditsTestsBuilder.Rectangle();
        PlanEdits.SplitWall(storey, PlanEditsTestsBuilder.FirstWall, 2);
        List<int> inner = PlanEdits.AddWall(storey, new Vector2(4, 0), new Vector2(4, 4), false);
        float along;
        PlanWall topHalf = PlanEdits.FindWall(storey, new Vector2(5, 4), 0.1f, out along)!;
        topHalf.Thickness = topHalf.Thickness + 0.1f;
        List<PlanOpening> freed = new List<PlanOpening>();

        PlanEdits.RemoveWall(storey, inner[0], freed);

        PlanEdits.FindCorner(storey, new Vector2(2, 0), 0.01f).Should().NotBeNull("Split wall made that cut on purpose");
        PlanEdits.FindCorner(storey, new Vector2(4, 0), 0.01f).Should().BeNull("the bottom halves at the deleted wall are joined");
        PlanEdits.FindCorner(storey, new Vector2(4, 4), 0.01f).Should().NotBeNull("the top halves differ in thickness");
        storey.Walls.Should().HaveCount(6);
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
