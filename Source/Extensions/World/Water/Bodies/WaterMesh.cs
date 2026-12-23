using System;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>
/// The surface of a body of water as triangles, its heights over the body's level: a sheet over a lake's wet cells, a ribbon along a
/// river's course, or the sea's rings of cells that follow the view.
/// </summary>
internal sealed class WaterMesh
{
    // A river's cells across are no wider than this, and there are so many at least and at most.
    private const float RiverCell = 0.6f;
    private const int LeastAcross = 8;
    private const int MostAcross = 32;

    // Over its last metres a river lies this much over what it runs into, where its end is torn thin.
    private const float MouthLength = 5;
    private const float MouthLift = 0.04f;

    // A lake's surface goes on so far under its bank: the renderer wets the ground over it.
    private const float ShoreReach = 1.6f;

    // Half the cells along a side of a ring of the sea, how many rings of twice the cells of the one before there are, and how far the
    // last one's skirt reaches.
    private const int RingHalf = 64;
    private const int Rings = 6;
    private const float Skirt = 30000;

    public Vector3[] Positions = Array.Empty<Vector3>();
    public VertexAttributes[] Attributes = Array.Empty<VertexAttributes>();
    public uint[] Indices = Array.Empty<uint>();

    /// <summary>The cells of the grid that are wet and those of the bank round them, which hides the edge and is wetted by what lies under it.</summary>
    public static WaterMesh OfLake(WaterGrid grid, WaterBed bed)
    {
        int columns = grid.Columns;
        int rows = grid.Rows;
        int reach = Math.Max((int)MathF.Ceiling(ShoreReach / grid.Cell), 1);
        int[] numbers = new int[(columns + 1) * (rows + 1)];
        Array.Fill(numbers, -1);
        int cells = 0;
        int vertices = 0;
        bool[] shown = new bool[columns * rows];
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                if (!IsNearWater(bed, reach, column, row))
                {
                    continue;
                }

                shown[(row * columns) + column] = true;
                cells++;
                int first = (row * (columns + 1)) + column;
                Number(numbers, first, ref vertices);
                Number(numbers, first + 1, ref vertices);
                Number(numbers, first + columns + 1, ref vertices);
                Number(numbers, first + columns + 2, ref vertices);
            }
        }

        WaterMesh mesh = new WaterMesh();
        mesh.Positions = new Vector3[vertices];
        mesh.Attributes = new VertexAttributes[vertices];
        mesh.Indices = new uint[cells * 6];
        for (int i = 0; i < numbers.Length; i++)
        {
            if (numbers[i] >= 0)
            {
                float x = grid.X + (i % (columns + 1) * grid.Cell);
                float z = grid.Z + (i / (columns + 1) * grid.Cell);
                mesh.Positions[numbers[i]] = new Vector3(x, 0, z);
            }
        }

        int at = 0;
        for (int cell = 0; cell < shown.Length; cell++)
        {
            if (!shown[cell])
            {
                continue;
            }

            int first = (cell / columns * (columns + 1)) + (cell % columns);
            uint a = (uint)numbers[first];
            uint b = (uint)numbers[first + 1];
            uint c = (uint)numbers[first + columns + 1];
            uint d = (uint)numbers[first + columns + 2];
            AddSquare(mesh.Indices, ref at, a, b, d, c);
        }

        return mesh;
    }

    /// <summary>A ribbon over the sections of the course, a little wider than its water.</summary>
    public static WaterMesh OfRiver(RiverCourse course, float level)
    {
        float widest = 0;
        for (int i = 0; i < course.Count; i++)
        {
            widest = MathF.Max(widest, course.HalfWidths[i]);
        }

        int cells = Math.Clamp((int)MathF.Ceiling(widest * 2 * RiverCourse.Overlap / RiverCell), LeastAcross, MostAcross);
        int line = cells + 1;
        WaterMesh mesh = new WaterMesh();
        mesh.Positions = new Vector3[course.Count * line];
        mesh.Attributes = new VertexAttributes[course.Count * line];
        mesh.Indices = new uint[(course.Count - 1) * cells * 6];
        int at = 0;
        for (int section = 0; section < course.Count; section++)
        {
            float left = (course.Count - 1 - section) * course.Step;
            float lift = MouthLift * Math.Clamp(1 - (left / MouthLength), 0, 1);
            for (int i = 0; i < line; i++)
            {
                float share = ((float)i / cells * 2 * RiverCourse.Overlap) - RiverCourse.Overlap;
                Vector3 place = course.GetPlace(section, share);
                int vertex = (section * line) + i;
                mesh.Positions[vertex] = new Vector3(place.X, place.Y - level + lift, place.Z);
                Vector3 along = new Vector3(section * course.Step, share, course.Speeds[section]);
                Vector2 across = new Vector2(course.GetAcross(section, share), course.Climbs[section]);
                mesh.Attributes[vertex] = new VertexAttributes(along, across);
                if (section < course.Count - 1 && i < cells)
                {
                    uint a = (uint)vertex;
                    uint c = (uint)(vertex + line);
                    AddSquare(mesh.Indices, ref at, a, c, c + 1, a + 1);
                }
            }
        }

        return mesh;
    }

    /// <summary>A square of cells of the size given, rings of cells twice as large each round it, and a skirt to the horizon.</summary>
    public static WaterMesh OfSea(float cell)
    {
        int line = (RingHalf * 2) + 1;
        int ringCells = RingHalf * 2 * RingHalf * 2;
        int held = RingHalf * RingHalf;
        WaterMesh mesh = new WaterMesh();
        mesh.Positions = new Vector3[(Rings * line * line) + 8];
        mesh.Attributes = new VertexAttributes[mesh.Positions.Length];
        mesh.Indices = new uint[((ringCells * Rings) - (held * (Rings - 1)) + 4) * 6];
        int at = 0;
        float size = cell;
        for (int ring = 0; ring < Rings; ring++)
        {
            int first = ring * line * line;
            for (int row = 0; row < line; row++)
            {
                for (int column = 0; column < line; column++)
                {
                    // The odd vertices of a ring's edge lie on their even neighbours, so the coarser ring round it leaves no gap.
                    int x = column - RingHalf;
                    int z = row - RingHalf;
                    if (ring < Rings - 1 && Math.Abs(x) == RingHalf)
                    {
                        z = z / 2 * 2;
                    }

                    if (ring < Rings - 1 && Math.Abs(row - RingHalf) == RingHalf)
                    {
                        x = x / 2 * 2;
                    }

                    mesh.Positions[first + (row * line) + column] = new Vector3(x * size, 0, z * size);
                    bool filled = ring > 0 && column >= RingHalf / 2 && column < RingHalf * 3 / 2 && row >= RingHalf / 2 && row < RingHalf * 3 / 2;
                    if (column < line - 1 && row < line - 1 && !filled)
                    {
                        uint a = (uint)(first + (row * line) + column);
                        uint c = a + (uint)line;
                        AddSquare(mesh.Indices, ref at, a, a + 1, c + 1, c);
                    }
                }
            }

            size *= 2;
        }

        AddSkirt(mesh, Rings * line * line, RingHalf * size / 2, ref at);
        return mesh;
    }

    private static void AddSkirt(WaterMesh mesh, int first, float near, ref int at)
    {
        ReadOnlySpan<Vector3> corners = stackalloc Vector3[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) };
        for (int i = 0; i < 4; i++)
        {
            mesh.Positions[first + i] = corners[i] * near;
            mesh.Positions[first + 4 + i] = corners[i] * Skirt;
            uint a = (uint)(first + i);
            uint b = (uint)(first + ((i + 1) % 4));
            AddSquare(mesh.Indices, ref at, a + 4, b + 4, b, a);
        }
    }

    private static bool IsNearWater(WaterBed bed, int reach, int column, int row)
    {
        int firstRow = Math.Max(row - reach, 0);
        int lastRow = Math.Min(row + reach, bed.Rows - 1);
        int first = Math.Max(column - reach, 0);
        int last = Math.Min(column + reach, bed.Columns - 1);
        for (int z = firstRow; z <= lastRow; z++)
        {
            ReadOnlySpan<float> depths = bed.Depths.AsSpan((z * bed.Columns) + first, last - first + 1);
            for (int i = 0; i < depths.Length; i++)
            {
                if (depths[i] > 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void Number(int[] numbers, int corner, ref int count)
    {
        if (numbers[corner] < 0)
        {
            numbers[corner] = count;
            count++;
        }
    }

    private static void AddSquare(uint[] indices, ref int at, uint a, uint b, uint c, uint d)
    {
        indices[at] = a;
        indices[at + 1] = b;
        indices[at + 2] = c;
        indices[at + 3] = a;
        indices[at + 4] = c;
        indices[at + 5] = d;
        at += 6;
    }
}
