using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// The balls that touch the world this frame, one row across all the arrays, filled each frame by whoever moves them: feet, wheels, a
/// hull's corners, a stone that falls in. Plants bend from them and water ripples round them.
/// </summary>
public sealed class TouchPoints
{
    public int Count;
    public Vector3[] Position = Array.Empty<Vector3>();
    public float[] Radius = Array.Empty<float>();

    /// <summary>How fast each moves, in metres a second.</summary>
    public Vector3[] Velocity = Array.Empty<Vector3>();

    public void Add(Vector3 position, float radius, Vector3 velocity)
    {
        int row = Count;
        if (row == Position.Length)
        {
            int capacity = TableArrays.Grown(Position.Length, row + 1);
            EnsureCapacity(capacity);
        }

        Position[row] = position;
        Radius[row] = radius;
        Velocity[row] = velocity;
        Count = row + 1;
    }

    /// <summary>Whether the row's numbers are all finite: the renderer leaves out a row that is not whole.</summary>
    public bool IsWhole(int row)
    {
        return Finite.Is(Position[row]) && Finite.Is(Velocity[row]) && float.IsFinite(Radius[row]);
    }

    public void Clear()
    {
        Count = 0;
    }

    public void EnsureCapacity(int rows)
    {
        TableArrays.Resize(ref Position, rows);
        TableArrays.Resize(ref Radius, rows);
        TableArrays.Resize(ref Velocity, rows);
    }

    public void CopyFrom(TouchPoints other)
    {
        int count = other.Count;
        TableArrays.Copy(other.Position, ref Position, count);
        TableArrays.Copy(other.Radius, ref Radius, count);
        TableArrays.Copy(other.Velocity, ref Velocity, count);
        Count = count;
    }
}
