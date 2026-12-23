using System;
using System.Numerics;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>
/// The foam of a river: whipped up where it falls, where it runs fast over shallows and round what stands in it, and carried down with
/// the water from there until it has dissolved.
/// </summary>
internal static class RiverFoam
{
    private const float Inner = 0.85f;
    private const float FallFrom = 0.25f;
    private const float MostRapid = 0.7f;

    /// <summary>Fills the bed's foams from its depths and flows; foam lasts so many seconds.</summary>
    public static void Lay(RiverCourse course, WaterBed bed, float life)
    {
        int columns = bed.Columns;
        int rows = bed.Rows;
        for (int column = 0; column < columns; column++)
        {
            float fall = Math.Clamp((-course.Climbs[column] - FallFrom) * 2, 0, 1);
            float foot = 0;
            if (column > 0)
            {
                foot = Math.Clamp((-course.Climbs[column - 1] - FallFrom) * 2, 0, 1);
            }

            for (int row = 0; row < rows; row++)
            {
                int here = (row * columns) + column;
                float depth = bed.Depths[here];
                if (depth <= 0)
                {
                    continue;
                }

                Vector2 flow = bed.Flows[here];
                float speed = flow.Length();
                // White water hangs down a fall in strands.
                float strand = (0.5f * Noise(row * 0.9f, column * course.Step * 0.12f)) + (0.5f * Noise(row * 0.33f, 7 + (column * course.Step * 0.05f)));
                float foam = fall * float.Lerp(0.35f, 0.85f, strand);
                foam = MathF.Max(foam, MathF.Min((foot - fall) * 1.6f, 0.9f));
                // Rapids break here and there, not all over.
                float torn = Math.Clamp((Noise(row * 0.24f, 31 + (column * course.Step * 0.45f)) - 0.35f) * 2.5f, 0, 1);
                float rapid = Math.Clamp((speed - 2) / 3, 0, 1) * Math.Clamp(1.4f - (depth / 0.5f), 0, 1) * torn;
                foam = MathF.Max(foam, rapid * MostRapid);
                if (MathF.Abs(FlowSolver.ToShare(row)) < Inner)
                {
                    foam = MathF.Max(foam, Standing(bed, column, row) * Math.Clamp(speed / 0.8f, 0, 1));
                }

                if (column > 0)
                {
                    foam = MathF.Max(foam, Carry(course, bed, column, row, speed, life));
                }

                bed.Foams[here] = MathF.Min(foam, 1);
            }
        }
    }

    // What stands out of the water a step or two below piles it up; a step or two above, it leaves a wake.
    private static float Standing(WaterBed bed, int column, int row)
    {
        int first = row * bed.Columns;
        for (int away = 1; away <= 2; away++)
        {
            if (column >= away && bed.Depths[first + column - away] <= 0)
            {
                return 0.8f;
            }

            if (column + away < bed.Columns && bed.Depths[first + column + away] <= 0)
            {
                return 0.55f;
            }
        }

        return 0;
    }

    // The foam of the section above that the water here brought along, spread a little and dissolved a little.
    private static float Carry(RiverCourse course, WaterBed bed, int column, int row, float speed, float life)
    {
        Vector2 down = course.Downs[column];
        Vector2 flow = bed.Flows[(row * bed.Columns) + column];
        float ahead = MathF.Max(Vector2.Dot(flow, down), 0.05f);
        float aside = (flow.Y * down.X) - (flow.X * down.Y);
        float apart = course.HalfWidths[column] * 2 / (bed.Rows - 1);
        float shift = Math.Clamp(aside / ahead * course.Step / apart, -2, 2);
        float from = Math.Clamp(row - shift, 0, bed.Rows - 1);
        int near = Math.Min((int)from, bed.Rows - 2);
        float share = from - near;
        float brought = float.Lerp(At(bed, column - 1, near), At(bed, column - 1, near + 1), share);
        float beside = (At(bed, column - 1, near - 1) + At(bed, column - 1, near + 2)) / 2;
        float spread = Math.Clamp(course.Step * 0.12f, 0, 0.2f);
        float seconds = course.Step / MathF.Max(speed, 0.2f);
        return float.Lerp(brought, beside, spread) * MathF.Exp(-seconds / life);
    }

    private static float At(WaterBed bed, int column, int row)
    {
        int held = Math.Clamp(row, 0, bed.Rows - 1);
        return bed.Foams[(held * bed.Columns) + column];
    }

    // Smooth noise, 0 to 1, on a plane.
    private static float Noise(float x, float y)
    {
        float wholeX = MathF.Floor(x);
        float wholeY = MathF.Floor(y);
        float shareX = x - wholeX;
        float shareY = y - wholeY;
        shareX = shareX * shareX * (3 - (2 * shareX));
        shareY = shareY * shareY * (3 - (2 * shareY));
        float near = float.Lerp(Chance(wholeX, wholeY), Chance(wholeX + 1, wholeY), shareX);
        float far = float.Lerp(Chance(wholeX, wholeY + 1), Chance(wholeX + 1, wholeY + 1), shareX);
        return float.Lerp(near, far, shareY);
    }

    private static float Chance(float x, float y)
    {
        uint hash = ((uint)(int)x * 73856093u) ^ ((uint)(int)y * 19349663u);
        hash = (hash ^ (hash >> 13)) * 1274126177u;
        return (hash >> 8) / 16777216f;
    }
}
