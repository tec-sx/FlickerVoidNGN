using System.Numerics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Extensions.Architect.Tests;

public sealed class StairsLayoutTests
{
    [Fact]
    public void AStraightStairCountsItsStepsFromTheClimb()
    {
        StairsLayout layout = new StairsLayoutTestsBuilder().Build();

        layout.Steps.Should().Be(18);
        layout.Rise.Should().BeApproximately(3.2f / 18, 0.0001f);
        layout.TreadCount.Should().Be(17);
        for (int i = 0; i < layout.TreadCount; i++)
        {
            layout.GetTop(i).Should().BeApproximately((i + 1) * layout.Rise, 0.0001f);
        }

        layout.ArrivalFrom.Y.Should().BeApproximately(17 * 0.28f, 0.001f);
        layout.ArrivalWay.Y.Should().BeApproximately(1, 0.001f);
    }

    [Theory]
    [InlineData(StairsKindType.L, false, false)]
    [InlineData(StairsKindType.L, true, false)]
    [InlineData(StairsKindType.L, false, true)]
    [InlineData(StairsKindType.L, true, true)]
    [InlineData(StairsKindType.U, false, false)]
    [InlineData(StairsKindType.U, true, false)]
    [InlineData(StairsKindType.Spiral, false, false)]
    [InlineData(StairsKindType.Spiral, true, false)]
    public void EveryKindHasOneTreadLessThanItsStepsAndEachTouchesTheNext(StairsKindType kind, bool right, bool winders)
    {
        StairsLayoutTestsBuilder builder = new StairsLayoutTestsBuilder().Of(kind);
        builder.Stairs.TurnsRight = right;
        builder.Stairs.Winders = winders;
        StairsLayout layout = builder.Build();

        layout.TreadCount.Should().Be(layout.Steps - 1);
        for (int i = 0; i < layout.TreadCount; i++)
        {
            builder.GetTreadArea(i).Should().BeGreaterThan(0.05f, "tread " + i + " runs counter-clockwise");
            Vector2[] tread = layout.GetTread(i).ToArray();
            Vector2[] next = new Vector2[] { layout.ArrivalFrom, layout.ArrivalTo };
            if (i + 1 < layout.TreadCount)
            {
                next = layout.GetTread(i + 1).ToArray();
            }

            int touching = 0;
            for (int p = 0; p < next.Length; p++)
            {
                for (int e = 0; e < tread.Length; e++)
                {
                    Vector2 a = tread[e];
                    Vector2 b = tread[(e + 1) % tread.Length];
                    float t = Math.Clamp(Vector2.Dot(next[p] - a, b - a) / (b - a).LengthSquared(), 0, 1);
                    if (Vector2.Distance(next[p], Vector2.Lerp(a, b, t)) < 0.002f)
                    {
                        touching++;
                        break;
                    }
                }
            }

            // A U's landing reaches across both runs, so its next tread's two points lie on it.
            touching.Should().BeGreaterThanOrEqualTo(1, "tread " + i + " shares an edge with the next");
        }
    }

    [Fact]
    public void WindersFillTheCornersSquare()
    {
        StairsLayoutTestsBuilder builder = new StairsLayoutTestsBuilder().Of(StairsKindType.L);
        builder.Stairs.Winders = true;
        StairsLayout layout = builder.Build();

        int first = layout.FirstRun;
        float area = builder.GetTreadArea(first) + builder.GetTreadArea(first + 1) + builder.GetTreadArea(first + 2);
        area.Should().BeApproximately(1.44f, 0.001f);
    }

    [Fact]
    public void AUComesBackBesideItselfAtItsGap()
    {
        StairsLayout layout = new StairsLayoutTestsBuilder().Of(StairsKindType.U).Build();

        layout.ArrivalWay.Y.Should().BeApproximately(-1, 0.001f);
        MathF.Min(MathF.Abs(layout.ArrivalFrom.X), MathF.Abs(layout.ArrivalTo.X)).Should().BeApproximately(0.7f, 0.001f);
        MathF.Abs(layout.ArrivalFrom.X - layout.ArrivalTo.X).Should().BeApproximately(1.2f, 0.001f);
        layout.IsLanding(layout.FirstRun).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStairTurnsToTheSideOfWhoClimbsIt(bool right)
    {
        StairsLayoutTestsBuilder builder = new StairsLayoutTestsBuilder().Of(StairsKindType.U);
        builder.Stairs.TurnsRight = right;
        builder.Stairs.Heading = 90;
        StairsLayout layout = builder.Build();

        // One who faces +X with +Y up has +Z at the right hand.
        float aside = ((layout.ArrivalFrom.Y + layout.ArrivalTo.Y) / 2) - builder.Stairs.Z;
        (aside > 0).Should().Be(right);
    }

    [Fact]
    public void ASpiralTurnsLessThanOnceSoNoTreadIsOverAnother()
    {
        StairsLayoutTestsBuilder builder = new StairsLayoutTestsBuilder().Of(StairsKindType.Spiral);
        StairsLayout layout = builder.Build();

        float walked = StairsLayout.Pole + (builder.Stairs.Width / 2);
        (layout.Tread / walked * layout.TreadCount).Should().BeInRange(3, 5.3f);
    }

    [Fact]
    public void TheHoleLiesOverTheStepsWithoutHeadroomAndEndsWhereTheStairDoes()
    {
        StairsLayoutTestsBuilder builder = new StairsLayoutTestsBuilder();
        StairsLayout layout = builder.Build();

        builder.IsOpen(new Vector2(0, 4.7f)).Should().BeTrue();
        builder.IsOpen(new Vector2(0.65f, 4)).Should().BeTrue("the margin is open too");
        builder.IsOpen(new Vector2(0, 4.8f)).Should().BeFalse("the floor begins where the last step ends");
        builder.IsOpen(new Vector2(0, 0.5f)).Should().BeFalse("there is room to stand under the floor there");
        builder.IsOpen(new Vector2(0, (4.5f * 0.28f) + 0.2f)).Should().BeTrue("the sixth step is 1.07 m up, 1.93 m under the floor");
        layout.TreadCount.Should().Be(17);
    }

    [Fact]
    public void AHigherStoreyGivesMoreSteps()
    {
        StairsLayoutTestsBuilder builder = new StairsLayoutTestsBuilder();
        builder.Climb = 4.2f;

        builder.Build().Steps.Should().Be(24);
    }

    [Fact]
    public void AStairOfTooFewStepsForItsCornerSaysSo()
    {
        StairsLayoutTestsBuilder builder = new StairsLayoutTestsBuilder().Of(StairsKindType.L);
        builder.Stairs.Winders = true;
        builder.Stairs.Rise = 0.3f;

        builder.Layout.Lay(builder.Stairs, 1.2f, 0.2f).Should().BeFalse();

        builder.Layout.Problem.Should().Be("4 steps are too few for an L with winders (6 at least)");
    }
}
