using System;
using System.Numerics;
using Straylight.Engine.Threads;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>
/// Works out a body of water off the main thread from the heights of its bed: how deep it is, how it runs, its foam, its surface and the
/// picture of all that the shaders read. It is given everything it reads and is used again by its body once its work was taken.
/// </summary>
internal sealed class WaterBakeJob : BackgroundJob
{
    /// <summary>A river's course, or none for a lake and the sea, which have a grid.</summary>
    public RiverCourse? Course;
    public WaterGrid? Grid;

    /// <summary>The bed's heights at the places of <see cref="ReadPlaces"/>.</summary>
    public float[] Heights = Array.Empty<float>();

    public float Level;

    /// <summary>How deep the water is where no ground was found.</summary>
    public float GroundlessDepth;

    /// <summary>The seconds foam lasts.</summary>
    public float FoamLife;

    /// <summary>The rivers that run into a lake or the sea.</summary>
    public RiverMouth[] Mouths = Array.Empty<RiverMouth>();

    /// <summary>Whether its body took what it made.</summary>
    public bool IsTaken;

    public WaterBed? Bed;

    /// <summary>The surface; none for the sea, whose mesh knows no bed.</summary>
    public WaterMesh? Mesh;

    /// <summary>Four halves a place of the grid: the flow on x and on z, the foam, the depth.</summary>
    public Half[] Texels = Array.Empty<Half>();

    /// <summary>The places whose bed the job wants, on the surface: a grid's cells or a river's sections, row by row.</summary>
    public Vector3[] ReadPlaces()
    {
        if (Course is not null)
        {
            Vector3[] over = new Vector3[Course.Count * WaterBed.RiverRows];
            for (int row = 0; row < WaterBed.RiverRows; row++)
            {
                float share = FlowSolver.ToShare(row);
                for (int section = 0; section < Course.Count; section++)
                {
                    over[(row * Course.Count) + section] = Course.GetPlace(section, share);
                }
            }

            return over;
        }

        WaterGrid grid = Grid!;
        Vector3[] places = new Vector3[grid.Columns * grid.Rows];
        for (int i = 0; i < places.Length; i++)
        {
            Vector2 middle = grid.GetMiddle(i % grid.Columns, i / grid.Columns);
            places[i] = new Vector3(middle.X, Level, middle.Y);
        }

        return places;
    }

    protected override void Execute()
    {
        if (Course is not null)
        {
            BakeRiver(Course);
        }
        else
        {
            BakeStill(Grid!);
        }

        WaterBed bed = Bed!;
        Half[] texels = new Half[bed.Depths.Length * 4];
        for (int i = 0; i < bed.Depths.Length; i++)
        {
            texels[i * 4] = (Half)bed.Flows[i].X;
            texels[(i * 4) + 1] = (Half)bed.Flows[i].Y;
            texels[(i * 4) + 2] = (Half)bed.Foams[i];
            texels[(i * 4) + 3] = (Half)bed.Depths[i];
        }

        Texels = texels;
    }

    private void BakeRiver(RiverCourse course)
    {
        WaterBed bed = new WaterBed(course.Count, WaterBed.RiverRows);
        for (int row = 0; row < bed.Rows; row++)
        {
            for (int section = 0; section < bed.Columns; section++)
            {
                int here = (row * bed.Columns) + section;
                float depth = course.Middles[section].Y - Heights[here];
                if (float.IsNaN(depth))
                {
                    // No ground at all: a bed as deep as its points say, to a waterline at its banks.
                    float share = FlowSolver.ToShare(row);
                    depth = course.Depths[section] * (1 - (share * share));
                }

                bed.Depths[here] = Math.Clamp(depth, -2, WaterBed.Deep);
            }
        }

        FlowSolver.Solve(course, bed);
        RiverFoam.Lay(course, bed, FoamLife);
        Bed = bed;
        Mesh = WaterMesh.OfRiver(course, Level);
    }

    private void BakeStill(WaterGrid grid)
    {
        WaterBed bed = new WaterBed(grid.Columns, grid.Rows);
        for (int row = 0; row < bed.Rows; row++)
        {
            for (int column = 0; column < bed.Columns; column++)
            {
                int here = (row * bed.Columns) + column;
                float depth = Level - Heights[here];
                if (float.IsNaN(depth))
                {
                    depth = GroundlessDepth;
                }

                Vector2 middle = grid.GetMiddle(column, row);
                if (!grid.Holds(middle))
                {
                    depth = MathF.Min(depth, -WaterBed.Damp);
                }

                bed.Depths[here] = Math.Clamp(depth, -2, WaterBed.Deep);
                for (int i = 0; i < Mouths.Length && depth > 0; i++)
                {
                    RunOut(in Mouths[i], middle, bed, here);
                }
            }
        }

        bed.Shores = MeasureShores(bed, grid.Cell);
        Bed = bed;
        if (grid.Outline.Length > 0)
        {
            Mesh = WaterMesh.OfLake(grid, bed);
        }
    }

    // A jet that spreads and slows as it goes, its foam torn off it on the way.
    private void RunOut(in RiverMouth mouth, Vector2 place, WaterBed bed, int here)
    {
        Vector2 from = place - mouth.Place;
        float along = Vector2.Dot(from, mouth.Down);
        float aside = (from.Y * mouth.Down.X) - (from.X * mouth.Down.Y);
        float behind = MathF.Max(-along, 0);
        along = MathF.Max(along, 0);
        float wide = mouth.HalfWidth + (along * 0.22f);
        float side = aside / wide;
        float share = MathF.Exp(-(side * side) - (behind * behind)) * MathF.Sqrt(mouth.HalfWidth / wide);
        if (share < 0.01f)
        {
            return;
        }

        float speed = mouth.Speed * share * MathF.Exp(-along / (mouth.HalfWidth * 12));
        Vector2 outward = Vector2.Normalize(mouth.Down + (new Vector2(-mouth.Down.Y, mouth.Down.X) * side * 0.22f));
        bed.Flows[here] += outward * speed;
        float foam = mouth.Foam * MathF.Exp(-(side * side)) * MathF.Exp(-along / MathF.Max(mouth.Speed * FoamLife * 0.7f, 1)) * MathF.Exp(-behind);
        bed.Foams[here] = MathF.Max(bed.Foams[here], foam);
    }

    // Metres to the waterline, by a walk over the grid down and one back up that hand each cell's nearest on (a chamfer of 3 and 4).
    private static float[] MeasureShores(WaterBed bed, float cell)
    {
        int columns = bed.Columns;
        float[] away = new float[bed.Depths.Length];
        for (int i = 0; i < away.Length; i++)
        {
            bool wet = bed.Depths[i] > 0;
            bool edge = (i % columns < columns - 1 && bed.Depths[i + 1] > 0 != wet) || (i % columns > 0 && bed.Depths[i - 1] > 0 != wet);
            edge = edge || (i + columns < away.Length && bed.Depths[i + columns] > 0 != wet) || (i >= columns && bed.Depths[i - columns] > 0 != wet);
            away[i] = edge ? cell / 2 : 1e6f;
        }

        for (int i = 0; i < away.Length; i++)
        {
            HandOn(away, columns, i, -1, cell);
        }

        for (int i = away.Length - 1; i >= 0; i--)
        {
            HandOn(away, columns, i, 1, cell);
        }

        for (int i = 0; i < away.Length; i++)
        {
            if (bed.Depths[i] > 0)
            {
                away[i] = -away[i];
            }
        }

        return away;
    }

    private static void HandOn(float[] away, int columns, int here, int step, float cell)
    {
        int column = here % columns;
        int beside = column + step;
        int row = here + (step * columns);
        bool inside = beside >= 0 && beside < columns;
        float best = away[here];
        if (inside)
        {
            best = MathF.Min(best, away[here + step] + cell);
        }

        if (row >= 0 && row < away.Length)
        {
            best = MathF.Min(best, away[row] + cell);
            if (inside)
            {
                best = MathF.Min(best, away[row + step] + (cell * 4 / 3));
            }

            int other = column - step;
            if (other >= 0 && other < columns)
            {
                best = MathF.Min(best, away[row - step] + (cell * 4 / 3));
            }
        }

        away[here] = best;
    }
}
