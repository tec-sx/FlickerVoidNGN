using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Core.Tests.Architect;

/// <summary>Storeys of outside walls round given points, corners numbered from 1 and walls from 11 in the points' order.</summary>
internal static class PlanEditsTestsBuilder
{
    public const int FirstWall = 11;

    /// <summary>A trapezoid 6 m wide at the bottom and 4 m at the top, 4 m deep: its side walls lean in.</summary>
    public static PlanStorey Trapezoid()
    {
        Vector2[] points = new Vector2[] { new Vector2(0, 0), new Vector2(6, 0), new Vector2(5, 4), new Vector2(1, 4) };
        PlanStorey storey = Outline(points);
        return storey;
    }

    /// <summary>A 6 by 4 m rectangle.</summary>
    public static PlanStorey Rectangle()
    {
        Vector2[] points = new Vector2[] { new Vector2(0, 0), new Vector2(6, 0), new Vector2(6, 4), new Vector2(0, 4) };
        PlanStorey storey = Outline(points);
        return storey;
    }

    /// <summary>A storey whose side walls meet 12 m above the bottom: the top wall shrinks as it is pushed out.</summary>
    public static PlanStorey Narrowing()
    {
        Vector2[] points = new Vector2[] { new Vector2(0, 0), new Vector2(6, 0), new Vector2(4, 4), new Vector2(2, 4) };
        PlanStorey storey = Outline(points);
        return storey;
    }

    public static PlanStorey Outline(Vector2[] points)
    {
        PlanStorey storey = new PlanStorey();
        for (int i = 0; i < points.Length; i++)
        {
            storey.Corners.Add(new PlanCorner(i + 1, points[i].X, points[i].Y));
        }

        for (int i = 0; i < points.Length; i++)
        {
            int next = ((i + 1) % points.Length) + 1;
            storey.Walls.Add(new PlanWall(FirstWall + i, i + 1, next, true));
        }

        return storey;
    }

    /// <summary>A storey of the points as corners numbered from 1 and of walls from 11 joining the pairs of corners listed in turn.</summary>
    public static PlanStorey Lines(Vector2[] points, int[] pairs)
    {
        PlanStorey storey = new PlanStorey();
        for (int i = 0; i < points.Length; i++)
        {
            storey.Corners.Add(new PlanCorner(i + 1, points[i].X, points[i].Y));
        }

        for (int i = 0; i < pairs.Length / 2; i++)
        {
            storey.Walls.Add(new PlanWall(FirstWall + i, pairs[2 * i], pairs[(2 * i) + 1], true));
        }

        return storey;
    }

    /// <summary>A door through the wall nearest the point, centred on it.</summary>
    public static PlanOpening AddDoorAt(PlanStorey storey, Vector2 point)
    {
        float along;
        PlanWall wall = PlanEdits.FindWall(storey, point, 0.1f, out along)!;
        int id = PlanEdits.NextId(storey);
        PlanOpening opening = new PlanOpening(id, wall.Id, along);
        opening.Door = new PlanDoor();
        storey.Openings.Add(opening);
        return opening;
    }

    /// <summary>Where the opening's middle stands, rounded to millimetres.</summary>
    public static Vector2 OpeningPoint(PlanStorey storey, PlanOpening opening)
    {
        PlanWall wall = storey.FindWall(opening.Wall)!;
        Vector2 from = PointOf(storey, wall.From);
        Vector2 to = PointOf(storey, wall.To);
        Vector2 way = Vector2.Normalize(to - from);
        Vector2 point = from + (way * opening.Along);
        Vector2 rounded = new Vector2(MathF.Round(point.X, 3), MathF.Round(point.Y, 3));
        return rounded;
    }

    /// <summary>The stretches of Z, lowest first, that the walls standing on the line X = <paramref name="x"/> cover, one per wall.</summary>
    public static List<Vector2> SpansAtX(PlanStorey storey, float x)
    {
        List<Vector2> spans = new List<Vector2>();
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            Vector2 from = PointOf(storey, wall.From);
            Vector2 to = PointOf(storey, wall.To);
            if (MathF.Abs(from.X - x) > 0.01f || MathF.Abs(to.X - x) > 0.01f)
            {
                continue;
            }

            Vector2 span = new Vector2(MathF.Min(from.Y, to.Y), MathF.Max(from.Y, to.Y));
            int at = 0;
            while (at < spans.Count && spans[at].X < span.X)
            {
                at++;
            }

            spans.Insert(at, span);
        }

        return spans;
    }

    public static Vector2 PointOf(PlanStorey storey, int corner)
    {
        PlanCorner found = storey.FindCorner(corner)!;
        Vector2 point = new Vector2(found.X, found.Z);
        return point;
    }

    public static bool HasNumbers(PlanStorey storey)
    {
        for (int i = 0; i < storey.Corners.Count; i++)
        {
            PlanCorner corner = storey.Corners[i];
            if (!float.IsFinite(corner.X) || !float.IsFinite(corner.Z))
            {
                return false;
            }
        }

        return true;
    }

    public static float Distance(Vector2 one, Vector2 other)
    {
        float distance = Vector2.Distance(one, other);
        return MathF.Round(distance, 3);
    }
}
