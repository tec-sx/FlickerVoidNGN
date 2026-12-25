using System.Diagnostics;
using System.Numerics;
using Straylight.Extensions.Architect.Making;

namespace Straylight.Extensions.Architect.Tests;

public sealed class PlanOverlayTests
{
    [Fact]
    public void TwoSquaresThatOverlapGiveThreeFacesWithTheirLayers()
    {
        PlanOverlayTestsBuilder builder = new PlanOverlayTestsBuilder().With(0, 0, 0, 2, 2).With(1, 1, 1, 3, 3);
        PlanOverlay overlay = builder.Build();

        overlay.FaceCount.Should().Be(3);
        builder.GetArea(1).Should().BeApproximately(3, 0.001f);
        builder.GetArea(2).Should().BeApproximately(3, 0.001f);
        builder.GetArea(3).Should().BeApproximately(1, 0.001f);
    }

    [Fact]
    public void ASquareInsideAnotherGivesFacesWithNoPointTwice()
    {
        PlanOverlayTestsBuilder builder = new PlanOverlayTestsBuilder().With(0, 0, 0, 4, 4).With(1, 1, 1, 2, 2).With(1, 2.5f, 1.2f, 3, 3);
        PlanOverlay overlay = builder.Build();

        for (int i = 0; i < overlay.FaceCount; i++)
        {
            Vector2[] face = overlay.GetFace(i).ToArray();
            face.Distinct().Count().Should().Be(face.Length);
        }

        builder.GetArea(1).Should().BeApproximately(16 - 1 - 0.9f, 0.001f);
        builder.GetArea(3).Should().BeApproximately(1.9f, 0.001f);
    }

    [Fact]
    public void TwoSquaresSharingAnEdgeHaveOneRectangleAsTheirRim()
    {
        PlanOverlayTestsBuilder builder = new PlanOverlayTestsBuilder().With(0, 0, 0, 2, 2).With(0, 2, 0, 4, 2);
        PlanOverlay overlay = builder.Build();
        overlay.GetOutlines(1, 0, builder.Points, builder.Sizes);

        overlay.FaceCount.Should().Be(2);
        builder.Sizes.Should().Equal(4);
        PlanGeometry.SignedArea(builder.Points.ToArray()).Should().BeApproximately(16, 0.001f);
    }

    [Fact]
    public void EdgesOnOneLineAreCutAtEachOthersEnds()
    {
        PlanOverlayTestsBuilder builder = new PlanOverlayTestsBuilder().With(0, 0, 0, 3, 2).With(1, 1, 0, 5, 1);
        builder.Build();

        builder.GetArea(1).Should().BeApproximately(4, 0.001f);
        builder.GetArea(2).Should().BeApproximately(2, 0.001f);
        builder.GetArea(3).Should().BeApproximately(2, 0.001f);
    }

    [Fact]
    public void TheRimOfAFaceWithAHoleIsTheOuterLoopAndTheHolesTheOtherWayRound()
    {
        PlanOverlayTestsBuilder builder = new PlanOverlayTestsBuilder().With(0, 0, 0, 4, 4).With(1, 1, 1, 2, 2);
        builder.Build().GetOutlines(1, 2, builder.Points, builder.Sizes);

        builder.Sizes.Should().Equal(4, 4);
        float first = PlanGeometry.SignedArea(builder.Points.ToArray().AsSpan(0, 4));
        float second = PlanGeometry.SignedArea(builder.Points.ToArray().AsSpan(4, 4));
        MathF.Max(first, second).Should().BeApproximately(32, 0.001f);
        MathF.Min(first, second).Should().BeApproximately(-2, 0.001f);
    }

    [Fact]
    public void TwoHundredEdgesAreLaidOverEachOtherWithinAFewMilliseconds()
    {
        PlanOverlayTestsBuilder builder = new PlanOverlayTestsBuilder().With(0, 0, 0, 100, 100);
        for (int i = 0; i < 49; i++)
        {
            builder.With(1, 1 + ((i % 7) * 10), 1 + ((i / 7) * 10), 9 + ((i % 7) * 10), 8 + ((i / 7) * 10));
        }

        Stopwatch watch = Stopwatch.StartNew();
        builder.Build();
        watch.Stop();

        TestContext.Current.TestOutputHelper!.WriteLine("200 edges: " + watch.Elapsed.TotalMilliseconds + " ms");
        builder.GetArea(1).Should().BeApproximately(10000 - (49 * 56), 0.1f);
        watch.Elapsed.TotalMilliseconds.Should().BeLessThan(200);
    }
}
