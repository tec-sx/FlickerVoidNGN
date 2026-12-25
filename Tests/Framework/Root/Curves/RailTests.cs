using System.Numerics;
using Straylight.Framework.Curves;

namespace Straylight.Framework.Tests.Curves;

public sealed class RailTests
{
    [Fact]
    public void ARailPassesThroughItsPointsAndIsMeasuredAlongItsLength()
    {
        Rail rail = new Rail(new Vector3[] { new Vector3(0, 0, 0), new Vector3(10, 0, 0), new Vector3(20, 0, 0) }, false);

        rail.Length.Should().BeApproximately(20, 1e-3f);
        rail.GetPointDistance(1).Should().BeApproximately(10, 1e-3f);
        int point = 0;
        rail.GetShare(5, ref point).Should().BeApproximately(0.5f, 1e-3f);
        rail.GetShare(15, ref point).Should().BeApproximately(0.5f, 1e-3f);
        point.Should().Be(1);
        Vector3 middle = rail.GetPoint(5);
        middle.X.Should().BeApproximately(5, 1e-2f);
        rail.GetPoint(-1).Should().Be(new Vector3(0, 0, 0));
        rail.GetPoint(99).Should().Be(new Vector3(20, 0, 0));
    }

    [Fact]
    public void ACurvedRailBendsThroughItsMiddlePointAtAnEvenSpeed()
    {
        Rail rail = new Rail(new Vector3[] { new Vector3(0, 0, 0), new Vector3(5, 0, 5), new Vector3(10, 0, 0) }, false);

        Vector3 point = rail.GetPoint(rail.GetPointDistance(1));
        Vector3.Distance(point, new Vector3(5, 0, 5)).Should().BeLessThan(1e-3f);
        float first = Vector3.Distance(rail.GetPoint(1), rail.GetPoint(2));
        float second = Vector3.Distance(rail.GetPoint(rail.Length - 2), rail.GetPoint(rail.Length - 1));
        first.Should().BeApproximately(second, 0.02f, "positions are measured by arc length");
    }

    [Fact]
    public void TheNearestPointOfARailToAnotherIsFoundAlongIt()
    {
        Rail rail = new Rail(new Vector3[] { new Vector3(-10, 5, 8), new Vector3(10, 5, 8) }, false);

        rail.FindNearest(new Vector3(3, 0, 0)).Should().BeApproximately(13, 1e-3f);
        rail.FindNearest(new Vector3(-50, 0, 0)).Should().Be(0);
        rail.FindNearest(new Vector3(50, 0, 0)).Should().BeApproximately(20, 1e-3f);
    }

    [Fact]
    public void TheNearestPlaceOfAWindingRailIsTheNearestOfAllItsPlaces()
    {
        Vector3[] points = new Vector3[24];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = i * 0.9f;
            points[i] = new Vector3(MathF.Cos(angle) * (4 + i * 0.3f), MathF.Sin(i * 0.5f), MathF.Sin(angle) * (4 + i * 0.3f));
        }

        Rail rail = new Rail(points, true);
        Random random = new Random(7);

        for (int test = 0; test < 200; test++)
        {
            Vector3 point = new Vector3((random.NextSingle() * 24) - 12, (random.NextSingle() * 4) - 2, (random.NextSingle() * 24) - 12);
            float found = rail.FindNearest(point);
            float best = float.MaxValue;
            for (float along = 0; along <= rail.Length; along += 0.005f)
            {
                best = MathF.Min(best, Vector3.Distance(point, rail.GetPoint(along)));
            }

            Vector3 place = rail.GetPoint(found);
            Vector3.Distance(point, place).Should().BeLessThan(best + 0.01f);
        }
    }

    [Fact]
    public void ARailOfOnePointIsThatPoint()
    {
        Rail rail = new Rail(new Vector3[] { new Vector3(1, 2, 3) }, false);

        rail.Length.Should().Be(0);
        rail.GetPoint(4).Should().Be(new Vector3(1, 2, 3));
        rail.FindNearest(new Vector3(9, 9, 9)).Should().Be(0);
    }

    [Fact]
    public void AClosedRailLeadsFromItsLastPointBackToItsFirstAndGoesRound()
    {
        Vector3[] square = new Vector3[] { new Vector3(0, 0, 0), new Vector3(10, 0, 0), new Vector3(10, 0, 10), new Vector3(0, 0, 10) };
        Rail open = new Rail(square, false);
        Rail closed = new Rail(square, true);

        closed.IsClosed.Should().BeTrue();
        closed.Length.Should().BeGreaterThan(open.Length + 9, "a closed rail has a fourth stretch, back to its first point");
        closed.GetPointDistance(3).Should().BeLessThan(closed.Length);
        Vector3.Distance(closed.GetPoint(closed.Length), square[0]).Should().BeLessThan(1e-3f);
        Vector3 past = closed.GetPoint(closed.Length + 2);
        Vector3.Distance(past, closed.GetPoint(2)).Should().BeLessThan(1e-3f, "it goes round");
        Vector3 before = closed.GetPoint(-2);
        Vector3.Distance(before, closed.GetPoint(closed.Length - 2)).Should().BeLessThan(1e-3f);
        float nearest = closed.FindNearest(new Vector3(-1, 0, 5));
        Vector3.Distance(closed.GetPoint(nearest), new Vector3(-1, 0, 5)).Should().BeLessThan(2, "the way back from the last point is a part of it");
    }

    [Fact]
    public void ARailGivesTheWayItRunsAtADistanceAlongIt()
    {
        Rail rail = new Rail(new Vector3[] { new Vector3(0, 0, 0), new Vector3(10, 0, 0), new Vector3(10, 0, 10) }, false);

        Vector3 start = rail.GetDirection(1);
        start.X.Should().BeApproximately(1, 0.05f);
        start.Length().Should().BeApproximately(1, 1e-4f);
        Vector3 end = rail.GetDirection(rail.Length - 0.5f);
        end.Z.Should().BeApproximately(1, 0.05f);
        rail.GetDirection(rail.Length + 5).Should().Be(rail.GetDirection(rail.Length), "the ends hold");
        new Rail(new Vector3[] { new Vector3(1, 2, 3) }, false).GetDirection(0).Should().Be(Vector3.UnitZ, "one point runs nowhere: forward is taken");
    }
}
