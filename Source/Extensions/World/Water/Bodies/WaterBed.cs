using System;
using System.Numerics;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>
/// What is known of a body's water on a grid: how deep it is, how it runs and how much foam lies on it. A lake's and the sea's grid lies
/// over the world's x and z; a river's has a column a section of its course and its rows across it, from the left bank to the right. It
/// never changes once baked, so any thread may read it.
/// </summary>
internal sealed class WaterBed
{
    /// <summary>The rows of a river's grid.</summary>
    public const int RiverRows = 33;

    /// <summary>How far over the level the ground is still wetted: the surface reaches as far under it.</summary>
    public const float Damp = 0.4f;

    /// <summary>How deep water is where nothing is known of its bed.</summary>
    public const float Deep = 60;

    public readonly int Columns;
    public readonly int Rows;

    /// <summary>Metres, below 0 on dry ground.</summary>
    public readonly float[] Depths;

    /// <summary>Metres a second on x and z.</summary>
    public readonly Vector2[] Flows;

    /// <summary>0 to 1.</summary>
    public readonly float[] Foams;

    /// <summary>The metres to the waterline, below 0 in the water; empty for a river.</summary>
    public float[] Shores = Array.Empty<float>();

    public WaterBed(int columns, int rows)
    {
        Columns = columns;
        Rows = rows;
        Depths = new float[columns * rows];
        Flows = new Vector2[columns * rows];
        Foams = new float[columns * rows];
    }

    /// <summary>The depth and the flow between the four places round one, held to the grid.</summary>
    public void Sample(float column, float row, out float depth, out Vector2 flow)
    {
        int x;
        int z;
        float shareX;
        float shareZ;
        Split(column, Columns, out x, out shareX);
        Split(row, Rows, out z, out shareZ);
        int first = (z * Columns) + x;
        int second = first + Columns;
        depth = Blend(Depths, first, second, shareX, shareZ);
        Vector2 near = Vector2.Lerp(Flows[first], Flows[first + 1], shareX);
        Vector2 far = Vector2.Lerp(Flows[second], Flows[second + 1], shareX);
        flow = Vector2.Lerp(near, far, shareZ);
    }

    public float SampleShore(float column, float row)
    {
        int x;
        int z;
        float shareX;
        float shareZ;
        Split(column, Columns, out x, out shareX);
        Split(row, Rows, out z, out shareZ);
        int first = (z * Columns) + x;
        return Blend(Shores, first, first + Columns, shareX, shareZ);
    }

    private static float Blend(float[] values, int first, int second, float shareX, float shareZ)
    {
        float near = float.Lerp(values[first], values[first + 1], shareX);
        float far = float.Lerp(values[second], values[second + 1], shareX);
        return float.Lerp(near, far, shareZ);
    }

    private static void Split(float place, int count, out int whole, out float share)
    {
        float held = Math.Clamp(place, 0, count - 1);
        whole = Math.Min((int)held, count - 2);
        share = held - whole;
    }
}
