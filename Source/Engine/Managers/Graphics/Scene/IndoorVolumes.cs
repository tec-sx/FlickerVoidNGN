using System;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>
/// The frame's indoor volumes, one row across all the arrays: a room's or a storey's box in world space, the share of the mood's
/// ambient light that reaches inside it (so a closed room is dark but for what its windows, doors and lamps let in), and how far
/// it greys and darkens the world outside while it is the scene's cutaway. Their walls and roofs keep casting shadows while cut
/// away from the view.
/// </summary>
public sealed class IndoorVolumes
{
    public int Count;
    public Vector3[] Min = Array.Empty<Vector3>();
    public Vector3[] Max = Array.Empty<Vector3>();
    public float[] Ambient = Array.Empty<float>();
    public float[] OutsideMuted = Array.Empty<float>();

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
        Count = row + 1;
        return row;
    }

    /// <summary>Whether the row's numbers are all finite: the renderer leaves out a row that is not whole.</summary>
    public bool IsWhole(int row)
    {
        Vector2 shares = new Vector2(Ambient[row], OutsideMuted[row]);
        return Finite.Is(Min[row]) && Finite.Is(Max[row]) && Finite.Is(shares);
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
    }

    public void CopyFrom(IndoorVolumes other)
    {
        int count = other.Count;
        TableArrays.Copy(other.Min, ref Min, count);
        TableArrays.Copy(other.Max, ref Max, count);
        TableArrays.Copy(other.Ambient, ref Ambient, count);
        TableArrays.Copy(other.OutsideMuted, ref OutsideMuted, count);
        Count = count;
    }
}
