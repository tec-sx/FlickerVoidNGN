using System.Numerics;

namespace Straylight.Extensions.Water.Bodies.Tests;

public sealed class FlowSolverTests
{
    [Fact]
    public void AsMuchWaterRunsThroughEverySectionPastARock()
    {
        RiverCourse course = Straight();
        WaterBed bed = MakeBed(course, true);

        FlowSolver.Solve(course, bed);

        float above = Amount(course, bed, 10);
        for (int section = 10; section < bed.Columns - 10; section++)
        {
            Amount(course, bed, section).Should().BeApproximately(above, above * 0.12f);
        }
    }

    [Fact]
    public void NoWaterRunsInARockAndTheWaterBesideItRunsFaster()
    {
        RiverCourse course = Straight();
        WaterBed bed = MakeBed(course, true);

        FlowSolver.Solve(course, bed);

        int middle = bed.Columns / 2;
        int row = bed.Rows / 2;
        Speed(bed, middle, row).Should().BeLessThan(0.05f);
        Speed(bed, middle, row + 8).Should().BeGreaterThan(Speed(bed, 10, row + 8));
    }

    [Fact]
    public void DeepWaterRunsFasterThanShallow()
    {
        RiverCourse course = Straight();
        WaterBed bed = MakeBed(course, false);
        for (int i = 0; i < bed.Depths.Length; i++)
        {
            if (i / bed.Columns > bed.Rows / 2)
            {
                bed.Depths[i] *= 0.3f;
            }
        }

        FlowSolver.Solve(course, bed);

        Speed(bed, 30, 10).Should().BeGreaterThan(Speed(bed, 30, bed.Rows - 11) * 1.3f);
    }

    private static RiverCourse Straight()
    {
        Matrix4x4 place = Matrix4x4.Identity;
        RiverPoint[] points = new RiverPoint[] { Water.Tests.WaterTableTestsBuilder.Point(0, 0, 0, 6), Water.Tests.WaterTableTestsBuilder.Point(0, 0, 30, 6) };
        return new RiverCourse(points, in place);
    }

    private static WaterBed MakeBed(RiverCourse course, bool rock)
    {
        WaterBed bed = new WaterBed(course.Count, WaterBed.RiverRows);
        for (int row = 0; row < bed.Rows; row++)
        {
            for (int column = 0; column < bed.Columns; column++)
            {
                float share = FlowSolver.ToShare(row);
                float across = share * course.HalfWidths[column];
                float along = (column - (bed.Columns / 2)) * course.Step;
                bool stands = rock && (across * across) + (along * along) < 0.6f;
                bed.Depths[(row * bed.Columns) + column] = stands ? -0.5f : MathF.Max(1 - (share * share), 0.02f);
            }
        }

        return bed;
    }

    private static float Speed(WaterBed bed, int column, int row)
    {
        return bed.Flows[(row * bed.Columns) + column].Length();
    }

    private static float Amount(RiverCourse course, WaterBed bed, int column)
    {
        float sum = 0;
        for (int row = 0; row < bed.Rows; row++)
        {
            int here = (row * bed.Columns) + column;
            sum += MathF.Max(bed.Depths[here], 0) * Vector2.Dot(bed.Flows[here], course.Downs[column]);
        }

        return sum;
    }
}
