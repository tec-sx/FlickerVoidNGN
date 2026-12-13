using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>The frame's spot lights, laid out as <see cref="PointLights"/> are, with each one's turn (it shines along its -Z) and cone.</summary>
public sealed class SpotLights
{
    public int Count;
    public float[] X = Array.Empty<float>();
    public float[] Y = Array.Empty<float>();
    public float[] Z = Array.Empty<float>();
    public float[] Range = Array.Empty<float>();
    public Quaternion[] Rotation = Array.Empty<Quaternion>();
    public Vector3[] Color = Array.Empty<Vector3>();
    public float[] Intensity = Array.Empty<float>();
    public float[] InnerConeAngle = Array.Empty<float>();
    public float[] OuterConeAngle = Array.Empty<float>();
    public float[] SourceRadius = Array.Empty<float>();
    public bool[] CastsShadows = Array.Empty<bool>();
    public TextureHandle[] Cookie = Array.Empty<TextureHandle>();

    public int Add(Vector3 position, Quaternion rotation, in SpotLight light)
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
        Rotation[row] = rotation;
        Color[row] = light.Color;
        Intensity[row] = light.Intensity;
        InnerConeAngle[row] = light.InnerConeAngle;
        OuterConeAngle[row] = light.OuterConeAngle;
        SourceRadius[row] = light.SourceRadius;
        CastsShadows[row] = light.CastsShadows;
        Cookie[row] = light.Cookie;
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
        TableArrays.Resize(ref Rotation, rows);
        TableArrays.Resize(ref Color, rows);
        TableArrays.Resize(ref Intensity, rows);
        TableArrays.Resize(ref InnerConeAngle, rows);
        TableArrays.Resize(ref OuterConeAngle, rows);
        TableArrays.Resize(ref SourceRadius, rows);
        TableArrays.Resize(ref CastsShadows, rows);
        TableArrays.Resize(ref Cookie, rows);
    }

    public void CopyFrom(SpotLights other)
    {
        int count = other.Count;
        TableArrays.Copy(other.X, ref X, count);
        TableArrays.Copy(other.Y, ref Y, count);
        TableArrays.Copy(other.Z, ref Z, count);
        TableArrays.Copy(other.Range, ref Range, count);
        TableArrays.Copy(other.Rotation, ref Rotation, count);
        TableArrays.Copy(other.Color, ref Color, count);
        TableArrays.Copy(other.Intensity, ref Intensity, count);
        TableArrays.Copy(other.InnerConeAngle, ref InnerConeAngle, count);
        TableArrays.Copy(other.OuterConeAngle, ref OuterConeAngle, count);
        TableArrays.Copy(other.SourceRadius, ref SourceRadius, count);
        TableArrays.Copy(other.CastsShadows, ref CastsShadows, count);
        TableArrays.Copy(other.Cookie, ref Cookie, count);
        Count = count;
    }
}
