using System;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>The frame's fog volumes, one row across all the arrays: where each stands (the centre of its box), its turn and its fog.</summary>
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

    /// <summary>Whether the row's numbers are all finite and its turn has a length: the renderer leaves out a row that is not whole.</summary>
    public bool IsWhole(int row)
    {
        Quaternion rotation = Rotation[row];
        ref readonly FogVolume volume = ref Volume[row];
        Vector4 thickness = new Vector4(volume.Density, volume.EdgeSoftness, volume.HeightFalloff, volume.Noise);
        Vector2 drift = new Vector2(volume.NoiseScale, volume.WindSpeed);
        bool placed = Finite.Is(Position[row]) && Finite.Is(rotation) && rotation.LengthSquared() > 0;
        bool filled = Finite.Is(volume.Size) && Finite.Is(volume.Color) && Finite.Is(thickness) && Finite.Is(drift);
        return placed && filled;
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
