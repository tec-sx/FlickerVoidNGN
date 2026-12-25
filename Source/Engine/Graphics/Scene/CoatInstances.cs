using System;
using System.Numerics;

using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// The frame's coats, one row across all the arrays: the paint of a thing, where the thing stands and the materials of its layers.
/// A coat lies on the meshes that name its row (<see cref="MeshInstances.Coat"/>).
/// </summary>
public sealed class CoatInstances
{
    public int Count;
    public Coat[] Coat = Array.Empty<Coat>();

    /// <summary>Where the thing's own space, which the coat is kept in, lies in the world.</summary>
    public Matrix4x4[] World = Array.Empty<Matrix4x4>();

    /// <summary>The materials of all rows, <see cref="Scene.Coat.MostLayers"/> a row, the one of layer 1 first; a layer of none is not drawn.</summary>
    public MaterialHandle[] Materials = Array.Empty<MaterialHandle>();

    public int Add(Coat coat, in Matrix4x4 world, ReadOnlySpan<MaterialHandle> layers)
    {
        int row = Count;
        if (row == Coat.Length)
        {
            int capacity = TableArrays.Grown(Coat.Length, row + 1);
            EnsureCapacity(capacity);
        }

        Count = row + 1;
        Coat[row] = coat;
        World[row] = world;
        SetLayers(row, layers);
        return row;
    }

    /// <summary>The materials of the row's layers, the first of layer 1; those past <see cref="Scene.Coat.MostLayers"/> are left out.</summary>
    public void SetLayers(int row, ReadOnlySpan<MaterialHandle> layers)
    {
        Span<MaterialHandle> own = GetLayers(row);
        own.Clear();
        int count = Math.Min(layers.Length, own.Length);
        ReadOnlySpan<MaterialHandle> taken = layers.Slice(0, count);
        taken.CopyTo(own);
    }

    public Span<MaterialHandle> GetLayers(int row)
    {
        return new Span<MaterialHandle>(Materials, row * Scene.Coat.MostLayers, Scene.Coat.MostLayers);
    }

    /// <summary>Removes a row, whose place the last one takes: the meshes that named the last one's name it here from then on.</summary>
    public void Remove(int row)
    {
        int last = Count - 1;
        Span<MaterialHandle> layers = GetLayers(last);
        Span<MaterialHandle> gone = GetLayers(row);
        layers.CopyTo(gone);
        Coat[row] = Coat[last];
        World[row] = World[last];
        Coat[last] = null!;
        Count = last;
    }

    /// <summary>Whether the row's numbers place its coat: the renderer leaves out a row that is not whole.</summary>
    public bool IsWhole(int row)
    {
        Coat coat = Coat[row];
        Vector3 scale = coat.Scale;
        bool sized = Finite.Is(coat.Cell) && coat.Cell > 0 && Finite.Is(scale) && scale.X > 0 && scale.Y > 0 && scale.Z > 0;
        Matrix4x4 back;
        return sized && Matrix4x4.Invert(World[row], out back) && Finite.Is(back);
    }

    public void Clear()
    {
        Array.Clear(Coat, 0, Count);
        Count = 0;
    }

    public void EnsureCapacity(int rows)
    {
        TableArrays.Resize(ref Coat, rows);
        TableArrays.Resize(ref World, rows);
        TableArrays.Resize(ref Materials, rows * Scene.Coat.MostLayers);
    }

    public void CopyFrom(CoatInstances other)
    {
        int count = other.Count;
        TableArrays.Copy(other.Coat, ref Coat, count);
        TableArrays.Copy(other.World, ref World, count);
        TableArrays.Copy(other.Materials, ref Materials, count * Scene.Coat.MostLayers);
        Count = count;
    }
}
