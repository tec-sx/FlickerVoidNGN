using System.Numerics;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Painting.Tests.Outlines;

/// <summary>A line along an outline becomes an outline of its own that fills what the line covers.</summary>
public sealed class StrokerTests
{
    [Theory]
    [InlineData(LineEndType.Flat, 20f)]
    [InlineData(LineEndType.Square, 24f)]
    [InlineData(LineEndType.Round, 20f + MathF.PI)]
    public void ALineIsAsLongAsItsEndsMakeIt(LineEndType ends, float area)
    {
        Outline line = Stroke("M0 0H10", 2, ends, LineJoinType.Sharp);

        OutlineFacts.Area(line, 0.05f).Should().BeApproximately(area, 0.1f);
    }

    [Theory]
    [InlineData(LineJoinType.Sharp, 40f)]
    [InlineData(LineJoinType.Cut, 39.5f)]
    [InlineData(LineJoinType.Round, 39f + (MathF.PI / 4))]
    public void ACornerIsAsFullAsItsJoinMakesIt(LineJoinType joins, float area)
    {
        Outline right = Stroke("M0 0H10V10", 2, LineEndType.Flat, joins);
        Outline left = Stroke("M0 0H10V-10", 2, LineEndType.Flat, joins);

        OutlineFacts.Area(right, 0.05f).Should().BeApproximately(area, 0.1f);
        OutlineFacts.Area(left, 0.05f).Should().BeApproximately(area, 0.1f);
    }

    [Fact]
    public void AClosedLineLeavesItsMiddleOpen()
    {
        Outline box = Stroke("M0 0H10V10H0Z", 2, LineEndType.Flat, LineJoinType.Sharp);

        OutlineFacts.Fills(box, 5, 5).Should().BeFalse();
        OutlineFacts.Fills(box, -0.9f, -0.9f).Should().BeTrue("the corner where it closes is as sharp as the others");
        OutlineFacts.Area(box, 0.05f).Should().BeApproximately(80, 0.1f);
    }

    [Theory]
    [InlineData("M20 10A10 10 0 1 1 0 10A10 10 0 1 1 20 10Z")]
    [InlineData("M20 10A10 10 0 1 0 0 10A10 10 0 1 0 20 10Z")]
    public void ACircleIsARing(string path)
    {
        Outline ring = Stroke(path, 2, LineEndType.Round, LineJoinType.Round);

        OutlineFacts.Area(ring, 0.05f).Should().BeApproximately(MathF.PI * (121 - 81), 0.4f);
    }

    [Theory]
    [InlineData("M5 5A1 1 0 1 1 5 5.01")]
    [InlineData("M0 0Q10 0 0 1")]
    [InlineData("M0 0Q0.2 0 0.2 0.2V5")]
    public void ABendTighterThanTheLineIsWideStaysWhole(string path)
    {
        Outline bend = Stroke(path, 2, LineEndType.Round, LineJoinType.Round);

        Outline source = new Outline();
        OutlineReader.Read(path, source, 0.01f);
        foreach (Curve curve in source.Curves)
        {
            for (float time = 0; time <= 1; time += 0.05f)
            {
                Vector2 point = curve.GetPoint(time) + new Vector2(0.01f, 0.013f);
                OutlineFacts.Fills(bend, point.X, point.Y).Should().BeTrue();
            }
        }
    }

    [Fact]
    public void ALineOfNoLengthIsADotWhereItsEndsAreRound()
    {
        Outline round = Stroke("M5 5L5 5", 2, LineEndType.Round, LineJoinType.Round);
        Outline flat = Stroke("M5 5L5 5", 2, LineEndType.Flat, LineJoinType.Round);

        OutlineFacts.Area(round, 0.02f).Should().BeApproximately(MathF.PI, 0.05f);
        flat.Curves.Length.Should().Be(0);
    }

    [Fact]
    public void AVerySharpCornerIsCutOffRatherThanRunningOn()
    {
        Outline corner = Stroke("M0 0L10 0.2L0 0.4", 2, LineEndType.Flat, LineJoinType.Sharp);

        corner.GetBounds(out Vector2 least, out Vector2 most);
        most.X.Should().BeLessThan(11.1f);
        least.X.Should().BeGreaterThan(-0.1f);
    }

    [Fact]
    public void OnceGrownItAllocatesNothing()
    {
        Outline source = new Outline();
        OutlineReader.Read("M20 10A10 10 0 1 1 0 10A10 10 0 1 1 20 10ZM0 0H10V10", source, 0.01f);
        Stroker stroker = new Stroker();
        Outline target = new Outline();
        Stroke stroke = new Stroke(2, LineEndType.Round, LineJoinType.Round);

        long allocated = Allocations.Least(() =>
        {
            target.Clear();
            stroker.Add(source, stroke, target);
        });

        allocated.Should().Be(0);
    }

    private static Outline Stroke(string path, float width, LineEndType ends, LineJoinType joins)
    {
        Outline source = new Outline();
        OutlineReader.Read(path, source, 0.01f);
        Outline target = new Outline();
        Stroke stroke = new Stroke(width, ends, joins);
        new Stroker().Add(source, stroke, target);
        return target;
    }
}
