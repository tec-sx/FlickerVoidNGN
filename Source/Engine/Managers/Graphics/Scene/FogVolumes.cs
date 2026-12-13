using System;
using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>The frame's fog volumes, one row across all the arrays: where each stands (the bottom of its box), its turn and its fog.</summary>
public sealed class FogVolumes
{
    public int Count;
    public Vector3[] Position = Array.Empty<Vector3>();
    public Quaternion[] Rotation = Array.Empty<Quaternion>();
    public FogVolume[] Volume = Array.Empty<FogVolume>();

    public int Add(Vector3 position, Quaternion rotation, in FogVolume volume)
    {
        int row = Count;
        if (row == Position.Length)
        {
            int capacity = TableArrays.Grown(Position.Length, row + 1);
            EnsureCapacity(capacity);
        }

        Position[row] = position;
        Rotation[row] = rotation;
        Volume[row] = volume;
        Count = row + 1;
        return row;
    }

    public void Clear()
    {
        Count = 0;
    }

    public void EnsureCapacity(int rows)
    {
        TableArrays.Resize(ref Position, rows);
        TableArrays.Resize(ref Rotation, rows);
        TableArrays.Resize(ref Volume, rows);
    }

    public void CopyFrom(FogVolumes other)
    {
        int count = other.Count;
        TableArrays.Copy(other.Position, ref Position, count);
        TableArrays.Copy(other.Rotation, ref Rotation, count);
        TableArrays.Copy(other.Volume, ref Volume, count);
        Count = count;
    }
}
