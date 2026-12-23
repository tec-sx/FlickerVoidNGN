using System;
using System.Numerics;
using Straylight.Extensions.Terrain;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>Cuts the bed of a river and the basin of a lake into the Terrain, through what others may lay over it: never higher than it was.</summary>
internal static class BedCarver
{
    // The share of a river's width that is as deep as its points say; from there its bed climbs to the banks.
    private const float FlatShare = 0.55f;

    // How far inside its outline a lake's floor begins, in metres for each metre of its depth.
    private const float FloorSlope = 2.2f;

    public static void CutRiver(TerrainModifiers modifiers, WaterBody body, RiverCourse course)
    {
        int every = (course.Count + TerrainModifiers.MostPathPoints - 2) / (TerrainModifiers.MostPathPoints - 1);
        int count = ((course.Count - 1) / every) + 1;
        Vector3[] places = new Vector3[count];
        float[] halfWidths = new float[count];
        float bank = 0;
        for (int i = 0; i < count; i++)
        {
            int section = Math.Min(i * every, course.Count - 1);
            Vector3 middle = course.Middles[section];
            places[i] = new Vector3(middle.X, middle.Y - course.Depths[section], middle.Z);
            halfWidths[i] = course.HalfWidths[section] * FlatShare;
            bank += course.HalfWidths[section] * (1 - FlatShare) / count;
        }

        modifiers.SetPath(body.Entity, places, halfWidths, body.Shape.Bank + bank, TerrainModifierModeType.Lower);
    }

    public static void CutLake(TerrainModifiers modifiers, WaterBody body, WaterGrid grid)
    {
        Vector2[] outline = grid.Outline;
        float area = 0;
        float length = 0;
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i];
            Vector2 b = outline[(i + 1) % outline.Length];
            area += ((a.X * b.Y) - (b.X * a.Y)) / 2;
            length += Vector2.Distance(a, b);
        }

        float inside = MathF.Min(body.Shape.Depth * FloorSlope, MathF.Abs(area) / length);
        float side = MathF.CopySign(inside, area);
        Vector2[] floor = new Vector2[outline.Length];
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 before = outline[(i + outline.Length - 1) % outline.Length];
            Vector2 after = outline[(i + 1) % outline.Length];
            Vector2 along = Vector2.Normalize(after - before);
            floor[i] = outline[i] + (new Vector2(-along.Y, along.X) * side);
        }

        modifiers.SetArea(body.Entity, floor, body.Level - body.Shape.Depth, inside + body.Shape.Bank, TerrainModifierModeType.Lower);
    }
}
