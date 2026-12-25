using System;
using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// The frame's decals, one row across all the arrays: a box each, shining its material's picture toward its -Z onto what stands in it.
/// Culling reads the box's middle and reach and nothing else; the rest is read of the rows that passed.
/// </summary>
public sealed class DecalInstances
{
    public int Count;

    /// <summary>The middle of the box in the world.</summary>
    public float[] X = Array.Empty<float>();
    public float[] Y = Array.Empty<float>();
    public float[] Z = Array.Empty<float>();

    /// <summary>How far the box's corners lie from its middle.</summary>
    public float[] Reach = Array.Empty<float>();
    public Quaternion[] Rotation = Array.Empty<Quaternion>();

    /// <summary>The box in metres: across the picture, up it, and how deep it shines.</summary>
    public Vector3[] Size = Array.Empty<Vector3>();
    public MaterialHandle[] Material = Array.Empty<MaterialHandle>();

    /// <summary>How much of it there is, 0 to 1.</summary>
    public float[] Opacity = Array.Empty<float>();

    /// <summary>A higher order lies on top; of two alike, the one added later does, which <see cref="Added"/> counts up.</summary>
    public int[] Order = Array.Empty<int>();
    public int[] Added = Array.Empty<int>();

    /// <summary>How many times the picture repeats across the box and up it.</summary>
    public Vector2[] Tiling = Array.Empty<Vector2>();

    /// <summary>What takes the decal along: it lies only on meshes whose <see cref="MeshInstances.Carrier"/> is the same.</summary>
    public int[] Carrier = Array.Empty<int>();

    /// <summary>Whether its picture's colours are times their alpha already, as a drawing's are that others are laid over.</summary>
    public bool[] Premultiplied = Array.Empty<bool>();

    private int _added;

    /// <summary>Adds a row that shows its whole picture once, in order 0, on what stands in the world, and returns it so the caller can set the rest.</summary>
    public int Add(Vector3 position, Quaternion rotation, Vector3 size, MaterialHandle material)
    {
        int row = Count;
        if (row == X.Length)
        {
            int capacity = TableArrays.Grown(X.Length, row + 1);
            EnsureCapacity(capacity);
        }

        Count = row + 1;
        Place(row, position, rotation, size);
        Material[row] = material;
        Opacity[row] = 1;
        Order[row] = 0;
        Added[row] = _added;
        _added++;
        Tiling[row] = Vector2.One;
        Carrier[row] = 0;
        Premultiplied[row] = false;
        return row;
    }

    public void Place(int row, Vector3 position, Quaternion rotation, Vector3 size)
    {
        X[row] = position.X;
        Y[row] = position.Y;
        Z[row] = position.Z;
        Reach[row] = size.Length() / 2;
        Rotation[row] = rotation;
        Size[row] = size;
    }

    /// <summary>Removes a row, whose place the last one takes.</summary>
    public void Remove(int row)
    {
        int last = Count - 1;
        X[row] = X[last];
        Y[row] = Y[last];
        Z[row] = Z[last];
        Reach[row] = Reach[last];
        Rotation[row] = Rotation[last];
        Size[row] = Size[last];
        Material[row] = Material[last];
        Opacity[row] = Opacity[last];
        Order[row] = Order[last];
        Added[row] = Added[last];
        Tiling[row] = Tiling[last];
        Carrier[row] = Carrier[last];
        Premultiplied[row] = Premultiplied[last];
        Count = last;
    }

    /// <summary>Whether the row's numbers are finite and make a box: the renderer leaves out a row that is not whole.</summary>
    public bool IsWhole(int row)
    {
        Vector3 position = new Vector3(X[row], Y[row], Z[row]);
        Quaternion rotation = Rotation[row];
        Vector3 size = Size[row];
        bool placed = Finite.Is(position) && Finite.Is(rotation) && rotation.LengthSquared() > 0;
        bool sized = Finite.Is(size) && size.X > 0 && size.Y > 0 && size.Z > 0;
        return placed && sized && float.IsFinite(Opacity[row]) && Finite.Is(Tiling[row]);
    }

    public void Clear()
    {
        Count = 0;
    }

    public void EnsureCapacity(int rows)
    {
        TableArrays.Resize(ref X, rows);
        TableArrays.Resize(ref Y, rows);
        TableArrays.Resize(ref Z, rows);
        TableArrays.Resize(ref Reach, rows);
        TableArrays.Resize(ref Rotation, rows);
        TableArrays.Resize(ref Size, rows);
        TableArrays.Resize(ref Material, rows);
        TableArrays.Resize(ref Opacity, rows);
        TableArrays.Resize(ref Order, rows);
        TableArrays.Resize(ref Added, rows);
        TableArrays.Resize(ref Tiling, rows);
        TableArrays.Resize(ref Carrier, rows);
        TableArrays.Resize(ref Premultiplied, rows);
    }

    public void CopyFrom(DecalInstances other)
    {
        int count = other.Count;
        TableArrays.Copy(other.X, ref X, count);
        TableArrays.Copy(other.Y, ref Y, count);
        TableArrays.Copy(other.Z, ref Z, count);
        TableArrays.Copy(other.Reach, ref Reach, count);
        TableArrays.Copy(other.Rotation, ref Rotation, count);
        TableArrays.Copy(other.Size, ref Size, count);
        TableArrays.Copy(other.Material, ref Material, count);
        TableArrays.Copy(other.Opacity, ref Opacity, count);
        TableArrays.Copy(other.Order, ref Order, count);
        TableArrays.Copy(other.Added, ref Added, count);
        TableArrays.Copy(other.Tiling, ref Tiling, count);
        TableArrays.Copy(other.Carrier, ref Carrier, count);
        TableArrays.Copy(other.Premultiplied, ref Premultiplied, count);
        Count = count;
        _added = other._added;
    }
}
