using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Graphics.Coats;

namespace Straylight.Framework.Graphics.Tests.Coats;

/// <summary>A coat, the surface it is painted on in metres of its own space, and a brush at full strength, a metre wide and soft to its middle.</summary>
internal sealed class CoatBrushTestsBuilder
{
    public const int Layer = 1;

    /// <summary>So long that a dab at full strength lays all there can be.</summary>
    public const float Long = 5;

    public readonly Coat Coat = new Coat();
    public readonly CoatSurface Surface = new CoatSurface();
    public readonly CoatBrush Brush = new CoatBrush();
    public Matrix4x4 World = Matrix4x4.Identity;
    public float Radius = 0.5f;
    public float Falloff = 1;
    public float Strength = 1;

    private uint _number;

    /// <summary>A flat piece about its middle, so far across and up, that faces where the two turn to by the right hand.</summary>
    public void AddFlat(Vector3 middle, Vector3 across, Vector3 up)
    {
        Vector3 normal = Vector3.Normalize(Vector3.Cross(across, up));
        Vector3[] positions = new Vector3[] { middle - across - up, middle + across - up, middle + across + up, middle - across + up };
        Vector3[] normals = new Vector3[] { normal, normal, normal, normal };
        Add(positions, normals, new uint[] { 0, 2, 1, 0, 3, 2 });
    }

    /// <summary>A box about its middle.</summary>
    public void AddBox(Vector3 middle, Vector3 size)
    {
        Vector3 half = size / 2;
        for (int axis = 0; axis < 3; axis++)
        {
            Vector3 normal = Vector3.Zero;
            normal[axis] = 1;
            Vector3 across = Vector3.Zero;
            across[(axis + 1) % 3] = half[(axis + 1) % 3];
            Vector3 up = Vector3.Zero;
            up[(axis + 2) % 3] = half[(axis + 2) % 3];
            AddFlat(middle + (normal * half[axis]), across, up);
            AddFlat(middle - (normal * half[axis]), up, across);
        }
    }

    /// <summary>A round column that stands on the origin, its normals turning evenly.</summary>
    public void AddColumn(float radius, float height)
    {
        const int Faces = 24;
        Vector3[] positions = new Vector3[(Faces + 1) * 2];
        Vector3[] normals = new Vector3[positions.Length];
        uint[] indices = new uint[Faces * 6];
        for (int face = 0; face <= Faces; face++)
        {
            Vector3 normal = Around(face * MathF.Tau / Faces);
            positions[face * 2] = normal * radius;
            positions[(face * 2) + 1] = (normal * radius) + (Vector3.UnitY * height);
            normals[face * 2] = normal;
            normals[(face * 2) + 1] = normal;
            if (face < Faces)
            {
                uint first = (uint)(face * 2);
                uint[] square = new uint[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 };
                square.CopyTo(indices, face * 6);
            }
        }

        Add(positions, normals, indices);
    }

    public static Vector3 Around(float angle)
    {
        return new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle));
    }

    public void Add(Vector3[] positions, Vector3[] normals, uint[] indices)
    {
        VertexAttributes[] attributes = new VertexAttributes[normals.Length];
        for (int vertex = 0; vertex < normals.Length; vertex++)
        {
            attributes[vertex].Normal = normals[vertex];
        }

        // As an editor does it: from the mesh to the world, and from there to the cells.
        Matrix4x4 toCells = World * Coat.GetWorldToCells(in World);
        Surface.Add(positions, attributes, indices, in toCells);
    }

    public int Lay(Vector3 place, Vector3 normal, float seconds, int layer = Layer)
    {
        CoatStamp stamp = MakeStamp(place, normal, seconds);
        return Brush.Paint(Coat, Surface, in stamp, layer);
    }

    public void TakeAway(Vector3 place, Vector3 normal, float seconds)
    {
        CoatStamp stamp = MakeStamp(place, normal, seconds);
        stamp.IsInverted = true;
        Brush.Paint(Coat, Surface, in stamp, Layer);
    }

    public void Smooth(Vector3 place, Vector3 normal, float seconds)
    {
        CoatStamp stamp = MakeStamp(place, normal, seconds);
        Brush.Smooth(Coat, Surface, in stamp, Layer);
    }

    /// <summary>Paints, wipes or smooths, by a number from 0 to 2.</summary>
    public int Use(int brush, Vector3 place, Vector3 normal, float seconds, int layer)
    {
        CoatStamp stamp = MakeStamp(place, normal, seconds);
        stamp.IsInverted = brush == 1;
        if (brush < 2)
        {
            return Brush.Paint(Coat, Surface, in stamp, layer);
        }

        Brush.Smooth(Coat, Surface, in stamp, layer);
        return 0;
    }

    /// <summary>
    /// Whether the corners bricks share have the same of every layer in each of them, and none of it where the surface runs on into a
    /// brick that isn't there or hasn't the layer.
    /// </summary>
    public void CheckBorders()
    {
        HashSet<uint> surface = new HashSet<uint>();
        for (int side = 0; side < Coat.Sides; side++)
        {
            CoatStamp all = MakeStamp(Vector3.Zero, Vector3.Zero, 1);
            all.Radius = 1000;
            all.Normal[side / 2] = side % 2 == 0 ? 1 : -1;
            foreach (uint key in Surface.FindBricks(in all))
            {
                surface.Add(key);
            }
        }

        for (int brick = 0; brick < Coat.Count; brick++)
        {
            int side;
            int across;
            int up;
            int deep;
            Coat.ReadKey(Coat.GetKey(brick), out side, out across, out up, out deep);
            surface.Should().Contain(Coat.GetKey(brick));
            for (int beside = 0; beside < 27; beside++)
            {
                int x = (beside % 3) - 1;
                int y = (beside / 3 % 3) - 1;
                int z = (beside / 9) - 1;
                uint key = Coat.KeyOf(side, across + x, up + y, deep + z);
                for (int layer = 1; layer <= 3; layer++)
                {
                    if (Coat.FindChannel(brick, layer) >= 0 && surface.Contains(key))
                    {
                        CheckBorder(brick, key, x, y, z, layer);
                    }
                }
            }
        }
    }

    private void CheckBorder(int brick, uint key, int x, int y, int z, int layer)
    {
        int other = Coat.Find(key);
        int channel = Coat.FindChannel(brick, layer);
        int otherChannel = other < 0 ? -1 : Coat.FindChannel(other, layer);
        for (int corner = 0; corner < Coat.BrickCorners; corner++)
        {
            int otherX = (corner % 9) - (x * 8);
            int otherY = (corner / 9 % 9) - (y * 8);
            int otherZ = (corner / 81) - (z * 2);
            if (otherX < 0 || otherX > 8 || otherY < 0 || otherY > 8 || otherZ < 0 || otherZ > 2)
            {
                continue;
            }

            int own = Coat.GetSamples(brick)[(corner * Coat.BrickLayers) + channel];
            int otherCorner = (((otherZ * 9) + otherY) * 9) + otherX;
            int beside = otherChannel < 0 ? 0 : Coat.GetSamples(other)[(otherCorner * Coat.BrickLayers) + otherChannel];
            beside.Should().Be(own, "the corner {0}, {1}, {2} is in both", corner % 9, corner / 9 % 9, corner / 81);
        }
    }

    /// <summary>How much of a layer shows at a place of a surface that faces so, from 0 to 1, read as the shader reads it: from the lowest corner of its cell to the highest along the axis with the largest share first.</summary>
    public float Read(Vector3 place, Vector3 normal, int layer = Layer)
    {
        Vector3 size = Vector3.Abs(normal);
        int axis = size.X >= size.Y && size.X >= size.Z ? 0 : (size.Y >= size.Z ? 1 : 2);
        int side = (axis * 2) + (normal[axis] < 0 ? 1 : 0);
        Vector3 cells = Coat.Turn(side, Coat.ToCells(place));
        Vector3 cell = new Vector3(MathF.Floor(cells.X), MathF.Floor(cells.Y), MathF.Floor(cells.Z));
        int across = (int)cell.X >> 3;
        int up = (int)cell.Y >> 3;
        int deep = (int)cell.Z >> 1;
        int brick = Coat.Find(Coat.KeyOf(side, across, up, deep));
        int channel = brick < 0 ? -1 : Coat.FindChannel(brick, layer);
        if (channel < 0)
        {
            return 0;
        }

        Vector3 inside = cells - cell;
        int[] steps = new int[] { 1, 9, 81 };
        int[] order = new int[] { 0, 1, 2 };
        Array.Sort(order, (one, other) => inside[other].CompareTo(inside[one]));
        int corner = (int)cell.X - (across * 8) + (((int)cell.Y - (up * 8)) * 9) + (((int)cell.Z - (deep * 2)) * 81);
        float before = Coat.GetSamples(brick)[(corner * Coat.BrickLayers) + channel];
        float amount = before;
        foreach (int along in order)
        {
            corner += steps[along];
            float next = Coat.GetSamples(brick)[(corner * Coat.BrickLayers) + channel];
            amount += (next - before) * inside[along];
            before = next;
        }

        return amount / 255;
    }

    /// <summary>The most the paint changes from one place to the next along a line of places a centimetre apart.</summary>
    public float FindSteepest(Func<float, Vector3> place, Func<float, Vector3> normal, float length)
    {
        float steepest = 0;
        float before = Read(place(0), normal(0));
        for (float along = 0.01f; along <= length; along += 0.01f)
        {
            float here = Read(place(along), normal(along));
            steepest = MathF.Max(steepest, MathF.Abs(here - before));
            before = here;
        }

        return steepest;
    }

    private CoatStamp MakeStamp(Vector3 place, Vector3 normal, float seconds)
    {
        CoatStamp stamp = new CoatStamp();
        stamp.Centre = Coat.ToCells(place);
        stamp.Normal = normal;
        stamp.Radius = Radius / Coat.Cell;
        stamp.Strength = Strength;
        stamp.Falloff = Falloff;
        stamp.Seconds = seconds;
        stamp.Number = _number;
        _number++;
        return stamp;
    }
}
