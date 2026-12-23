using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>How the grid of a lake or the sea lies over the world: its least corner, its cells and which of them the outline holds.</summary>
internal sealed class WaterGrid
{
    // Ground round a lake that the grid knows too, for whoever asks how far the shore is.
    private const float Margin = 4;
    private const int MostLakeCells = 256;
    private const int SeaCells = 512;
    private const float LeastCell = 0.4f;
    private const float MostCell = 4;

    public readonly float X;
    public readonly float Z;
    public readonly float Cell;
    public readonly int Columns;
    public readonly int Rows;

    /// <summary>The lake's corners in the world, none for the sea.</summary>
    public readonly Vector2[] Outline;

    // How far past its outline a lake may stand, where its basin is dug past it.
    private readonly float _grown;

    private WaterGrid(float x, float z, float cell, int columns, int rows, Vector2[] outline, float grown)
    {
        _grown = grown;
        X = x;
        Z = z;
        Cell = cell;
        Columns = columns;
        Rows = rows;
        Outline = outline;
    }

    public static WaterGrid OfLake(ReadOnlySpan<Vector2> outline, float grown, in Matrix4x4 place)
    {
        Vector2[] corners = new Vector2[outline.Length];
        Vector2 low = new Vector2(float.MaxValue);
        Vector2 high = new Vector2(float.MinValue);
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 corner = Vector3.Transform(new Vector3(outline[i].X, 0, outline[i].Y), place);
            corners[i] = new Vector2(corner.X, corner.Z);
            low = Vector2.Min(low, corners[i]);
            high = Vector2.Max(high, corners[i]);
        }

        low -= new Vector2(Margin + grown);
        high += new Vector2(Margin + grown);
        Vector2 size = high - low;
        float cell = Math.Clamp(MathF.Max(size.X, size.Y) / MostLakeCells, LeastCell, MostCell);
        int columns = Math.Max((int)MathF.Ceiling(size.X / cell), 2);
        int rows = Math.Max((int)MathF.Ceiling(size.Y / cell), 2);
        return new WaterGrid(low.X, low.Y, cell, columns, rows, corners, grown);
    }

    public static WaterGrid OfSea(float side, Vector3 middle)
    {
        return new WaterGrid(middle.X - (side / 2), middle.Z - (side / 2), side / SeaCells, SeaCells, SeaCells, Array.Empty<Vector2>(), 0);
    }

    /// <summary>The box round it, at a height, with room above and below for its waves.</summary>
    public Bounds GetBox(float level, float reach)
    {
        Vector3 low = new Vector3(X, level - reach, Z);
        Vector3 high = new Vector3(X + (Columns * Cell), level + reach, Z + (Rows * Cell));
        return new Bounds(low, high);
    }

    public Vector2 GetMiddle(int column, int row)
    {
        return new Vector2(X + ((column + 0.5f) * Cell), Z + ((row + 0.5f) * Cell));
    }

    /// <summary>Where a place lies on the grid, counted from the middle of its first cell; false outside it.</summary>
    public bool Find(float x, float z, out float column, out float row)
    {
        column = ((x - X) / Cell) - 0.5f;
        row = ((z - Z) / Cell) - 0.5f;
        return column >= -0.5f && row >= -0.5f && column <= Columns - 0.5f && row <= Rows - 0.5f;
    }

    /// <summary>Whether the outline holds the place, by how often a line from it crosses the outline; the sea holds every one.</summary>
    public bool Holds(Vector2 place)
    {
        bool inside = Outline.Length == 0;
        float nearest = float.MaxValue;
        int previous = Outline.Length - 1;
        for (int i = 0; i < Outline.Length; i++)
        {
            Vector2 a = Outline[i];
            Vector2 b = Outline[previous];
            if ((a.Y > place.Y) != (b.Y > place.Y) && place.X < ((b.X - a.X) * (place.Y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                inside = !inside;
            }

            Vector2 side = b - a;
            float along = Math.Clamp(Vector2.Dot(place - a, side) / MathF.Max(side.LengthSquared(), 1e-6f), 0, 1);
            nearest = MathF.Min(nearest, Vector2.DistanceSquared(place, a + (side * along)));

            previous = i;
        }

        return inside || nearest < _grown * _grown;
    }
}
