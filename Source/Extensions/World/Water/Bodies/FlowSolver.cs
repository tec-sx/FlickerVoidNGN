using System;
using System.Numerics;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>
/// How a river runs over its bed. The water between two lines of flow never crosses them, so the share of the river that passes left of
/// a place (0 at the left bank, 1 at the right) says it all: it is found for the whole grid at once so that the water's fall is the same
/// whichever way round a rock it takes. Water over rough ground runs faster the deeper it is (Manning's law), so it hurries through
/// narrows and the deep side of a bend, parts before a rock, and lies still where it is dry.
/// </summary>
internal static class FlowSolver
{
    private const int MostSweeps = 240;
    private const float Overshoot = 1.75f;
    private const float Settled = 5e-5f;
    private const float LeastDepth = 0.03f;
    private const float Fastest = 3;

    /// <summary>Fills the bed's flows from its depths; the shares are what the solve works in, one a place of the grid.</summary>
    public static void Solve(RiverCourse course, WaterBed bed)
    {
        int columns = bed.Columns;
        int rows = bed.Rows;
        float[] shares = new float[columns * rows];
        float[] along = new float[columns * rows];
        float[] across = new float[columns * rows];
        float[] areas = new float[columns];
        for (int column = 0; column < columns; column++)
        {
            areas[column] = Begin(course, bed, column, shares);
        }

        Weigh(course, bed, along, across);
        for (int sweep = 0; sweep < MostSweeps; sweep++)
        {
            if (Sweep(columns, rows, shares, along, across) < Settled)
            {
                break;
            }
        }

        for (int column = 0; column < columns; column++)
        {
            Run(course, bed, column, shares, areas);
        }
    }

    // The shares of a section by itself, each place passing what its depth lets through, and the area of water it is cut to.
    private static float Begin(RiverCourse course, WaterBed bed, int column, float[] shares)
    {
        int rows = bed.Rows;
        int columns = bed.Columns;
        float area = 0;
        float passed = 0;
        for (int row = 1; row < rows; row++)
        {
            float apart = GetApart(course, column, row);
            float before = MathF.Max(bed.Depths[((row - 1) * columns) + column], 0);
            float here = MathF.Max(bed.Depths[(row * columns) + column], 0);
            float depth = (before + here) / 2;
            area += depth * apart;
            passed += Passes(depth) * apart;
            shares[(row * columns) + column] = passed;
        }

        for (int row = 1; row < rows; row++)
        {
            shares[(row * columns) + column] /= passed;
        }

        return area;
    }

    // How hard it is to pass between each place and the next along the course and across it.
    private static void Weigh(RiverCourse course, WaterBed bed, float[] along, float[] across)
    {
        int columns = bed.Columns;
        for (int row = 0; row < bed.Rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int here = (row * columns) + column;
                float apart = GetApart(course, column, Math.Max(row, 1));
                if (column < columns - 1)
                {
                    float depth = (bed.Depths[here] + bed.Depths[here + 1]) / 2;
                    along[here] = apart / (course.Step * Passes(depth));
                }

                if (row < bed.Rows - 1)
                {
                    float depth = (bed.Depths[here] + bed.Depths[here + columns]) / 2;
                    across[here] = course.Step / (GetApart(course, column, row + 1) * Passes(depth));
                }
            }
        }
    }

    private static float Sweep(int columns, int rows, float[] shares, float[] along, float[] across)
    {
        float most = 0;
        for (int row = 1; row < rows - 1; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int here = (row * columns) + column;
                float up = across[here - columns];
                float down = across[here];
                float sum = (up * shares[here - columns]) + (down * shares[here + columns]);
                float weight = up + down;
                if (column > 0)
                {
                    float before = along[here - 1];
                    sum += before * shares[here - 1];
                    weight += before;
                }

                if (column < columns - 1)
                {
                    float after = along[here];
                    sum += after * shares[here + 1];
                    weight += after;
                }

                float change = (sum / weight) - shares[here];
                shares[here] += change * Overshoot;
                most = MathF.Max(most, MathF.Abs(change));
            }
        }

        return most;
    }

    // The speeds of a section from how fast the shares change over it: as fast on the whole as the course says there.
    private static void Run(RiverCourse course, WaterBed bed, int column, float[] shares, float[] areas)
    {
        int columns = bed.Columns;
        int rows = bed.Rows;
        int reach = Math.Max(1, (int)(course.HalfWidths[column] * 2 / course.Step));
        int first = Math.Max(column - reach, 0);
        int last = Math.Min(column + reach, columns - 1);
        float area = 0;
        for (int i = first; i <= last; i++)
        {
            area += areas[i];
        }

        float speed = course.Speeds[column];
        float whole = speed * area / (last - first + 1);
        int before = Math.Max(column - 1, 0);
        int after = Math.Min(column + 1, columns - 1);
        Vector2 down = course.Downs[column];
        Vector2 right = new Vector2(-down.Y, down.X);
        for (int row = 0; row < rows; row++)
        {
            int here = (row * columns) + column;
            float depth = bed.Depths[here];
            if (depth <= 0)
            {
                continue;
            }

            int left = Math.Max(row - 1, 0);
            int next = Math.Min(row + 1, rows - 1);
            float apart = course.GetAcross(column, ToShare(next)) - course.GetAcross(column, ToShare(left));
            float deep = MathF.Max(depth, LeastDepth);
            float ahead = (shares[(next * columns) + column] - shares[(left * columns) + column]) / (MathF.Max(apart, 0.01f) * deep);
            float aside = (shares[(row * columns) + before] - shares[(row * columns) + after]) / ((after - before) * course.Step * deep);
            Vector2 flow = ((down * ahead) + (right * aside)) * whole;
            float fast = flow.Length();
            float most = MathF.Max(speed * Fastest, 0.01f);
            if (fast > most)
            {
                flow *= most / fast;
            }

            bed.Flows[here] = flow;
        }
    }

    /// <summary>The share across a section of a row of the grid: -1 the left bank, 1 the right.</summary>
    public static float ToShare(int row)
    {
        return ((float)row / (WaterBed.RiverRows - 1) * 2) - 1;
    }

    // Metres between a row and the one before it.
    private static float GetApart(RiverCourse course, int column, int row)
    {
        float apart = course.GetAcross(column, ToShare(row)) - course.GetAcross(column, ToShare(row - 1));
        return MathF.Max(apart, 0.01f);
    }

    private static float Passes(float depth)
    {
        float deep = MathF.Max(depth, LeastDepth);
        return deep * MathF.Cbrt(deep * deep);
    }
}
