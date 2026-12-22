using System.Numerics;
using System.Runtime.CompilerServices;

namespace Straylight.Engine.Services.Mathematics;

/// <summary>A box along the axes, from its smallest to its largest corner, such as what a mesh or a body takes up.</summary>
public readonly struct Bounds
{
    /// <summary>A box holding nothing, which grows to whatever it includes first.</summary>
    public static readonly Bounds Empty = new Bounds(new Vector3(float.MaxValue), new Vector3(float.MinValue));

    public readonly Vector3 Min;
    public readonly Vector3 Max;

    public Bounds(Vector3 min, Vector3 max)
    {
        Min = min;
        Max = max;
    }

    public bool IsEmpty
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return Min.X > Max.X || Min.Y > Max.Y || Min.Z > Max.Z;
        }
    }

    public Vector3 Center
    {
        get
        {
            return (Min + Max) * 0.5f;
        }
    }

    /// <summary>Half the box's size along each axis.</summary>
    public Vector3 Extents
    {
        get
        {
            return (Max - Min) * 0.5f;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Bounds Include(Vector3 point)
    {
        Vector3 min = Vector3.Min(Min, point);
        Vector3 max = Vector3.Max(Max, point);
        return new Bounds(min, max);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Bounds Include(in Bounds other)
    {
        Vector3 min = Vector3.Min(Min, other.Min);
        Vector3 max = Vector3.Max(Max, other.Max);
        return new Bounds(min, max);
    }

    /// <summary>Whether the boxes overlap or touch; an empty box meets nothing.</summary>
    public bool Intersects(in Bounds other)
    {
        if (IsEmpty || other.IsEmpty)
        {
            return false;
        }

        return Min.X <= other.Max.X && Max.X >= other.Min.X
            && Min.Y <= other.Max.Y && Max.Y >= other.Min.Y
            && Min.Z <= other.Max.Z && Max.Z >= other.Min.Z;
    }

    /// <summary>The box around this one after a matrix moves, turns and scales it, such as a model's bounds placed in the world.</summary>
    public Bounds Transform(in Matrix4x4 matrix)
    {
        if (IsEmpty)
        {
            return this;
        }

        Vector3 center = Vector3.Transform(Center, matrix);
        Vector3 extents = Extents;
        Vector3 right = new Vector3(matrix.M11, matrix.M12, matrix.M13);
        Vector3 up = new Vector3(matrix.M21, matrix.M22, matrix.M23);
        Vector3 forward = new Vector3(matrix.M31, matrix.M32, matrix.M33);
        Vector3 placed = (Vector3.Abs(right) * extents.X) + (Vector3.Abs(up) * extents.Y) + (Vector3.Abs(forward) * extents.Z);
        return new Bounds(center - placed, center + placed);
    }
}
