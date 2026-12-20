using System;
using System.Numerics;

using Straylight.Extensions.Gameplay.Architect.Plans;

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
