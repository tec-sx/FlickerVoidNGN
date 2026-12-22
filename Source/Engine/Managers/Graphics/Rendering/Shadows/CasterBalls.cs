using System;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>Balls round shadow casters, one array a field so a shadow view's frustum culls them many at a time, each with the row it is of.</summary>
internal sealed class CasterBalls
{
    private float[] _x = new float[64];
    private float[] _y = new float[64];
    private float[] _z = new float[64];
    private float[] _radius = new float[64];
    private int[] _row = new int[64];
    private int[] _found = new int[64];
    private int _count;

    public int Count
    {
        get { return _count; }
    }

    public void Clear()
    {
        _count = 0;
    }

    public void Add(int row, float x, float y, float z, float radius)
    {
        int index = _count;
        if (index == _row.Length)
        {
            int capacity = index * 2;
            Array.Resize(ref _x, capacity);
            Array.Resize(ref _y, capacity);
            Array.Resize(ref _z, capacity);
            Array.Resize(ref _radius, capacity);
            Array.Resize(ref _row, capacity);
            _found = new int[capacity];
        }

        _x[index] = x;
        _y[index] = y;
        _z[index] = z;
        _radius[index] = radius;
        _row[index] = row;
        _count = index + 1;
    }

    /// <summary>The rows of the balls that reach into the frustum, good until the next call.</summary>
    public ReadOnlySpan<int> Cull(in Frustum frustum)
    {
        ReadOnlySpan<float> x = new ReadOnlySpan<float>(_x, 0, _count);
        ReadOnlySpan<float> y = new ReadOnlySpan<float>(_y, 0, _count);
        ReadOnlySpan<float> z = new ReadOnlySpan<float>(_z, 0, _count);
        ReadOnlySpan<float> radius = new ReadOnlySpan<float>(_radius, 0, _count);
        int found = frustum.CullSpheres(x, y, z, radius, _found);
        for (int index = 0; index < found; index++)
        {
            _found[index] = _row[_found[index]];
        }

        return new ReadOnlySpan<int>(_found, 0, found);
    }
}
