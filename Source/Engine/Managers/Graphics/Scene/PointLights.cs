using System;
using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>The frame's point lights, one row across all the arrays: position and range first, for culling and for sorting lights into clusters.</summary>
public sealed class PointLights
{
    public int Count;
    public float[] X = Array.Empty<float>();
    public float[] Y = Array.Empty<float>();
    public float[] Z = Array.Empty<float>();
    public float[] Range = Array.Empty<float>();
    public Vector3[] Color = Array.Empty<Vector3>();
    public float[] Intensity = Array.Empty<float>();
    public float[] SourceRadius = Array.Empty<float>();
    public bool[] CastsShadows = Array.Empty<bool>();

    public int Add(Vector3 position, in PointLight light)
    {
        int row = Count;
        if (row == X.Length)
        {
            int capacity = TableArrays.Grown(X.Length, row + 1);
            EnsureCapacity(capacity);
        }

        X[row] = position.X;
        Y[row] = position.Y;
        Z[row] = position.Z;
        Range[row] = light.Range;
        Color[row] = light.Color;
        Intensity[row] = light.Intensity;
        SourceRadius[row] = light.SourceRadius;
        CastsShadows[row] = light.CastsShadows;
        Count = row + 1;
        return row;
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
        TableArrays.Resize(ref Range, rows);
        TableArrays.Resize(ref Color, rows);
        TableArrays.Resize(ref Intensity, rows);
        TableArrays.Resize(ref SourceRadius, rows);
        TableArrays.Resize(ref CastsShadows, rows);
    }

    public void CopyFrom(PointLights other)
    {
        int count = other.Count;
        TableArrays.Copy(other.X, ref X, count);
        TableArrays.Copy(other.Y, ref Y, count);
        TableArrays.Copy(other.Z, ref Z, count);
        TableArrays.Copy(other.Range, ref Range, count);
        TableArrays.Copy(other.Color, ref Color, count);
        TableArrays.Copy(other.Intensity, ref Intensity, count);
        TableArrays.Copy(other.SourceRadius, ref SourceRadius, count);
        TableArrays.Copy(other.CastsShadows, ref CastsShadows, count);
        Count = count;
    }
}
