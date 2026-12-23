using System;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// The frame's indoor volumes, one row across all the arrays: a room's or a storey's box in world space, the share of the mood's
/// ambient light that reaches inside it (so a closed room is dark but for what its windows, doors and lamps let in), how far it greys
/// and darkens the world outside while one looks into it (<see cref="Cutaway"/>), and the sine of its box's turn about the up axis, at
/// most an eighth of a turn either way: its corners are those of the world turned back by it.
/// </summary>
public sealed class IndoorVolumes
{
    public int Count;
    public Vector3[] Min = Array.Empty<Vector3>();
    public Vector3[] Max = Array.Empty<Vector3>();
    public float[] Ambient = Array.Empty<float>();
    public float[] OutsideMuted = Array.Empty<float>();
    public float[] Turn = Array.Empty<float>();

    public int Add(Vector3 min, Vector3 max, float ambient, float outsideMuted)
    {
        int row = Count;
        if (row == Min.Length)
        {
            int capacity = TableArrays.Grown(Min.Length, row + 1);
            EnsureCapacity(capacity);
        }

        Min[row] = min;
        Max[row] = max;
        Ambient[row] = ambient;
        OutsideMuted[row] = outsideMuted;
        Turn[row] = 0;
        Count = row + 1;
        return row;
    }

    /// <summary>Whether the row's numbers are all finite: the renderer leaves out a row that is not whole.</summary>
    public bool IsWhole(int row)
    {
        Vector3 shares = new Vector3(Ambient[row], OutsideMuted[row], Turn[row]);
        return Finite.Is(Min[row]) && Finite.Is(Max[row]) && Finite.Is(shares);
    }

    /// <summary>The point as the row's box is told in: turned back about the world's up axis.</summary>
    public Vector3 ToBox(int row, Vector3 point)
    {
        return ToBox(Turn[row], point);
    }

    /// <summary>The point turned back about the world's up axis by the angle of the sine.</summary>
    public static Vector3 ToBox(float sine, Vector3 point)
    {
        float cosine = MathF.Sqrt(1 - (sine * sine));
        return new Vector3((cosine * point.X) - (sine * point.Z), point.Y, (sine * point.X) + (cosine * point.Z));
    }

    public void Clear()
    {
        Count = 0;
    }

    public void EnsureCapacity(int rows)
    {
        TableArrays.Resize(ref Min, rows);
        TableArrays.Resize(ref Max, rows);
        TableArrays.Resize(ref Ambient, rows);
        TableArrays.Resize(ref OutsideMuted, rows);
        TableArrays.Resize(ref Turn, rows);
    }

    public void CopyFrom(IndoorVolumes other)
    {
        int count = other.Count;
        TableArrays.Copy(other.Min, ref Min, count);
        TableArrays.Copy(other.Max, ref Max, count);
        TableArrays.Copy(other.Ambient, ref Ambient, count);
        TableArrays.Copy(other.OutsideMuted, ref OutsideMuted, count);
        TableArrays.Copy(other.Turn, ref Turn, count);
        Count = count;
    }
}
