using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>
/// Splits a camera's view into a grid of clusters (screen tiles by depth slices) and lists the lights that reach each one,
/// so a pixel only shades the lights of its own cluster. Slices are even for an orthographic camera and deepen with
/// distance for a perspective one, where near clusters would otherwise be far deeper than they are wide.
/// </summary>
public sealed class LightClusters
{
    public const int TilesX = 16;
    public const int TilesY = 9;
    public const int Slices = 24;
    public const int Count = TilesX * TilesY * Slices;

    private readonly ClusterRange[] _ranges = new ClusterRange[Count];
    private readonly Vector3[] _boxMin = new Vector3[Count];
    private readonly Vector3[] _boxMax = new Vector3[Count];
    private readonly int[] _counts = new int[Count];
    private uint[] _indices = new uint[256];
    private int _indexCount;
    private int[] _pairClusters = new int[256];
    private uint[] _pairLights = new uint[256];
    private int _pairCount;
    private Vector4[] _viewLights = new Vector4[64];
    private BoundingSphere[] _lastLights = new BoundingSphere[64];
    private int _lastLightCount;
    private Matrix4x4 _lastView;
    private Matrix4x4 _lastProjection;
    private CameraProjection _lastLens;
    private bool _built;
    private ClusterSlicing _slicing;

    /// <summary>How a depth turns into a slice for the last build.</summary>
    public ClusterSlicing Slicing
    {
        get { return _slicing; }
    }

    /// <summary>Each cluster's lights, indexed by (slice * TilesY + tileY) * TilesX + tileX; tile rows count from the top.</summary>
    public ReadOnlySpan<ClusterRange> Ranges
    {
        get { return _ranges; }
    }

    /// <summary>The indices of the lights given to <see cref="Build"/>, cluster after cluster.</summary>
    public ReadOnlySpan<uint> Indices
    {
        get { return new ReadOnlySpan<uint>(_indices, 0, _indexCount); }
    }

    /// <summary>
    /// Sorts the lights into the clusters of the camera's view, replacing the last build; a build with the same lens, view and
    /// lights as the last keeps it. Each light visits only the clusters of the slices and tiles its sphere can reach.
    /// </summary>
    public void Build(in CameraProjection lens, in CameraView view, ReadOnlySpan<BoundingSphere> lights)
    {
        if (IsSameAsLast(lens, view, lights))
        {
            return;
        }

        Remember(lens, view, lights);
        float near = lens.NearPlane;
        float far = lens.FarPlane;
        _slicing = ClusterSlicing.Of(lens);

        Vector2 extent = new Vector2(1 / view.Projection.M11, 1 / view.Projection.M22);
        PlaceBoxes(near, far, extent);

        if (_viewLights.Length < lights.Length)
        {
            _viewLights = new Vector4[(int)BitOperations.RoundUpToPowerOf2((uint)lights.Length)];
        }

        for (int index = 0; index < lights.Length; index++)
        {
            Vector3 center = Vector3.Transform(lights[index].Center, view.View);
            _viewLights[index] = new Vector4(center.X, center.Y, -center.Z, lights[index].Radius);
        }

        _pairCount = 0;
        for (int light = 0; light < lights.Length; light++)
        {
            AddReachedClusters(_viewLights[light], (uint)light, near, far);
        }

        Sort();
    }

    /// <summary>The slice holding a view depth (distance in front of the camera), clamped to the grid.</summary>
    public int GetSlice(float depth)
    {
        float value = depth;
        if (_slicing.Logarithmic)
        {
            float positive = MathF.Max(depth, float.Epsilon);
            value = MathF.Log(positive);
        }

        float slice = MathF.Floor((value * _slicing.Scale) + _slicing.Bias);
        return (int)Math.Clamp(slice, 0, Slices - 1);
    }

    public static int GetIndex(int tileX, int tileY, int slice)
    {
        return (((slice * TilesY) + tileY) * TilesX) + tileX;
    }

    public ReadOnlySpan<uint> GetLights(int tileX, int tileY, int slice)
    {
        int cluster = GetIndex(tileX, tileY, slice);
        ClusterRange range = _ranges[cluster];
        return new ReadOnlySpan<uint>(_indices, (int)range.Offset, (int)range.Count);
    }

    private bool IsSameAsLast(in CameraProjection lens, in CameraView view, ReadOnlySpan<BoundingSphere> lights)
    {
        if (!_built || lights.Length != _lastLightCount)
        {
            return false;
        }

        bool sameLens = lens.Kind == _lastLens.Kind && lens.NearPlane == _lastLens.NearPlane && lens.FarPlane == _lastLens.FarPlane;
        if (!sameLens || view.View != _lastView || view.Projection != _lastProjection)
        {
            return false;
        }

        for (int index = 0; index < lights.Length; index++)
        {
            BoundingSphere last = _lastLights[index];
            if (lights[index].Center != last.Center || lights[index].Radius != last.Radius)
            {
                return false;
            }
        }

        return true;
    }

    private void Remember(in CameraProjection lens, in CameraView view, ReadOnlySpan<BoundingSphere> lights)
    {
        _built = true;
        _lastLens = lens;
        _lastView = view.View;
        _lastProjection = view.Projection;
        if (_lastLights.Length < lights.Length)
        {
            _lastLights = new BoundingSphere[(int)BitOperations.RoundUpToPowerOf2((uint)lights.Length)];
        }

        lights.CopyTo(_lastLights);
        _lastLightCount = lights.Length;
    }

    private void PlaceBoxes(float near, float far, Vector2 extent)
    {
        for (int slice = 0; slice < Slices; slice++)
        {
            float sliceNear = GetSliceStart(slice, near, far);
            float sliceFar = GetSliceStart(slice + 1, near, far);
            for (int tileY = 0; tileY < TilesY; tileY++)
            {
                for (int tileX = 0; tileX < TilesX; tileX++)
                {
                    int cluster = GetIndex(tileX, tileY, slice);
                    GetTileBounds(tileX, tileY, sliceNear, sliceFar, extent, out _boxMin[cluster], out _boxMax[cluster]);
                }
            }
        }
    }

    // A box's sides along x hold for its whole column and along y for its whole row, so a slice's tiles are first narrowed on each
    // axis alone, and only the boxes left get the sphere test.
    private void AddReachedClusters(Vector4 sphere, uint light, float near, float far)
    {
        Vector3 center = new Vector3(sphere.X, sphere.Y, sphere.Z);
        float radius = sphere.W;
        if (center.Z + radius < near || center.Z - radius > far)
        {
            return;
        }

        int firstSlice = GetSlice(center.Z - radius);
        int lastSlice = GetSlice(center.Z + radius);
        float radiusSquared = radius * radius;
        for (int slice = firstSlice; slice <= lastSlice; slice++)
        {
            int row = GetIndex(0, 0, slice);
            int firstX = TilesX;
            int lastX = -1;
            for (int tileX = 0; tileX < TilesX; tileX++)
            {
                if (center.X + radius >= _boxMin[row + tileX].X && center.X - radius <= _boxMax[row + tileX].X)
                {
                    firstX = Math.Min(firstX, tileX);
                    lastX = tileX;
                }
            }

            for (int tileY = 0; tileY < TilesY && firstX <= lastX; tileY++)
            {
                int start = GetIndex(0, tileY, slice);
                if (center.Y + radius < _boxMin[start].Y || center.Y - radius > _boxMax[start].Y)
                {
                    continue;
                }

                for (int tileX = firstX; tileX <= lastX; tileX++)
                {
                    int cluster = start + tileX;
                    Vector3 closest = Vector3.Clamp(center, _boxMin[cluster], _boxMax[cluster]);
                    if (Vector3.DistanceSquared(closest, center) <= radiusSquared)
                    {
                        AddPair(cluster, light);
                    }
                }
            }
        }
    }

    private void AddPair(int cluster, uint light)
    {
        if (_pairCount == _pairClusters.Length)
        {
            int size = _pairClusters.Length * 2;
            Array.Resize(ref _pairClusters, size);
            Array.Resize(ref _pairLights, size);
        }

        _pairClusters[_pairCount] = cluster;
        _pairLights[_pairCount] = light;
        _pairCount++;
    }

    // Counting sort by cluster; the pairs come light after light, so each cluster keeps its lights in order.
    private void Sort()
    {
        Array.Clear(_counts);
        for (int pair = 0; pair < _pairCount; pair++)
        {
            _counts[_pairClusters[pair]]++;
        }

        uint offset = 0;
        for (int cluster = 0; cluster < Count; cluster++)
        {
            uint count = (uint)_counts[cluster];
            _ranges[cluster] = new ClusterRange(offset, count);
            _counts[cluster] = (int)offset;
            offset += count;
        }

        if (_indices.Length < (int)offset)
        {
            _indices = new uint[BitOperations.RoundUpToPowerOf2(offset)];
        }

        _indexCount = (int)offset;
        for (int pair = 0; pair < _pairCount; pair++)
        {
            int cluster = _pairClusters[pair];
            _indices[_counts[cluster]] = _pairLights[pair];
            _counts[cluster]++;
        }
    }

    private float GetSliceStart(int slice, float near, float far)
    {
        float share = (float)slice / Slices;
        if (_slicing.Logarithmic)
        {
            return near * MathF.Pow(far / near, share);
        }

        return near + ((far - near) * share);
    }

    // The tile's box in view space, with z as depth in front of the camera. A perspective tile widens with depth, so its
    // box spans the tile's sides at the slice's far end.
    private void GetTileBounds(int tileX, int tileY, float sliceNear, float sliceFar, Vector2 extent, out Vector3 min, out Vector3 max)
    {
        float left = -1 + (2f * tileX / TilesX);
        float right = -1 + (2f * (tileX + 1) / TilesX);
        float top = 1 - (2f * tileY / TilesY);
        float bottom = 1 - (2f * (tileY + 1) / TilesY);
        Vector2 low = new Vector2(left, bottom) * extent;
        Vector2 high = new Vector2(right, top) * extent;
        if (_slicing.Logarithmic)
        {
            Vector2 lowNear = low * sliceNear;
            Vector2 lowFar = low * sliceFar;
            Vector2 highNear = high * sliceNear;
            Vector2 highFar = high * sliceFar;
            low = Vector2.Min(lowNear, lowFar);
            high = Vector2.Max(highNear, highFar);
        }

        min = new Vector3(low, sliceNear);
        max = new Vector3(high, sliceFar);
    }
}
