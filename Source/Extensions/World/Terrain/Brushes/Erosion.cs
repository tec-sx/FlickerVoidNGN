using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Extensions.Terrain.Brushes;

/// <summary>
/// Drops of rain that run down the ground and carry it along: fast ones on slopes dig, slow ones lay down what they hold (Sebastian
/// Lague's Hydraulic Erosion, 2019, after Hans Theobald Beyer, 2015). They do less the less the brush weighs, so its rim leaves no
/// mark, and one that runs out from under it takes its load with it.
/// </summary>
internal ref struct Erosion
{
    // Drops a second on each cell under the middle of a brush at full strength, and the most in one stamp.
    private const float DropsRate = 2;
    private const int MostDrops = 4096;

    private const float Inertia = 0.05f;
    private const float Capacity = 4;
    private const float LeastCapacity = 0.01f;
    private const float DigShare = 0.3f;
    private const float LayShare = 0.3f;
    private const float DryShare = 0.01f;
    private const float Gravity = 4;
    private const int Steps = 30;

    // The numbers above are for heights of 0 to 1 over a map of so many cells a side.
    private const float MapSide = 128;

    // A drop digs so many cells about it, most in the middle.
    private const int Reach = 3;
    private const int Side = (2 * Reach) + 1;
    private static readonly float[] DigWeights = MakeWeights();

    private readonly Span<float> _heights;
    private readonly int _samplesX;
    private readonly int _samplesZ;
    private readonly Vector2 _middle;
    private readonly float _radius;
    private readonly float _falloff;
    private readonly float _scale;

    private Erosion(TerrainGrid grid, in BrushStamp stamp)
    {
        _heights = grid.BaseHeights;
        _samplesX = grid.SamplesX;
        _samplesZ = grid.SamplesZ;
        _middle = (stamp.Centre - new Vector2(grid.Origin.X, grid.Origin.Z)) / grid.Cell;
        _radius = stamp.Radius / grid.Cell;
        _falloff = stamp.Falloff;
        _scale = grid.Cell * MapSide;
    }

    /// <summary>Lets the stamp's drops fall, more in its middle, and run.</summary>
    public static void Rain(TerrainGrid grid, in BrushStamp stamp)
    {
        Erosion erosion = new Erosion(grid, in stamp);
        float across = 2 * erosion._radius;
        float wanted = DropsRate * stamp.Strength * stamp.Seconds * across * across;
        float chance = GroundNoise.GetShare(-1, 0, stamp.Number);
        int drops = (int)MathF.Min(wanted + chance, MostDrops);
        for (int i = 0; i < drops; i++)
        {
            float shareX = GroundNoise.GetShare(i, 1, stamp.Number);
            float shareZ = GroundNoise.GetShare(i, 2, stamp.Number);
            Vector2 away = new Vector2(shareX - 0.5f, shareZ - 0.5f) * across;
            Vector2 place = erosion._middle + away;
            chance = GroundNoise.GetShare(i, 3, stamp.Number);
            if (chance < erosion.Weigh(place))
            {
                erosion.Run(place);
            }
        }
    }

    private static float[] MakeWeights()
    {
        float[] weights = new float[Side * Side];
        float sum = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            Vector2 away = new Vector2((i % Side) - Reach, (i / Side) - Reach);
            weights[i] = MathF.Max(1 - (away.Length() / Reach), 0);
            sum += weights[i];
        }

        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] /= sum;
        }

        return weights;
    }

    private void Run(Vector2 place)
    {
        Vector2 way = Vector2.Zero;
        float speed = 1;
        float water = 1;
        float load = 0;
        float weight = Weigh(place);
        for (int step = 0; step < Steps && weight > 0; step++)
        {
            Vector2 slope;
            float height = Read(place, out slope);
            way = (way * Inertia) - (slope * (1 - Inertia));
            if (way == Vector2.Zero)
            {
                break;
            }

            way = Vector2.Normalize(way);
            Vector2 next = place + way;
            float nextWeight = Weigh(next);
            if (nextWeight == 0)
            {
                return;
            }

            float rise = Read(next, out slope) - height;
            float most = MathF.Max(-rise * speed * water * Capacity, LeastCapacity);
            if (rise > 0)
            {
                // Uphill it fills the pit it ran into, no higher than the way out.
                float laid = MathF.Min(rise, load) * weight;
                load -= laid;
                Lay(place, laid);
            }
            else if (load > most)
            {
                float laid = (load - most) * LayShare * weight;
                load -= laid;
                Lay(place, laid);
            }
            else
            {
                // No deeper than the next place, or it would leave a pit behind it.
                float dug = MathF.Min((most - load) * DigShare, -rise) * weight;
                load += Spread(place, -dug);
            }

            speed = MathF.Sqrt(MathF.Max((speed * speed) - (rise * Gravity), 0));
            water *= 1 - DryShare;
            place = next;
            weight = nextWeight;
        }

        Spread(place, load * weight);
    }

    // The height at a place between the samples and how it rises to the east and to the south, in the map's measure.
    private readonly float Read(Vector2 place, out Vector2 slope)
    {
        int west = (int)place.X;
        int north = (int)place.Y;
        float shareX = place.X - west;
        float shareZ = place.Y - north;
        int first = (north * _samplesX) + west;
        float a = _heights[first];
        float b = _heights[first + 1];
        float c = _heights[first + _samplesX];
        float d = _heights[first + _samplesX + 1];
        slope.X = (((b - a) * (1 - shareZ)) + ((d - c) * shareZ)) / _scale;
        slope.Y = (((c - a) * (1 - shareX)) + ((d - b) * shareX)) / _scale;
        float near = a + ((b - a) * shareX);
        float far = c + ((d - c) * shareX);
        return (near + ((far - near) * shareZ)) / _scale;
    }

    // Lays ground on the four samples about a place, so small pits fill.
    private void Lay(Vector2 place, float amount)
    {
        int west = (int)place.X;
        int north = (int)place.Y;
        float shareX = place.X - west;
        float shareZ = place.Y - north;
        Add(west, north, amount * (1 - shareX) * (1 - shareZ));
        Add(west + 1, north, amount * shareX * (1 - shareZ));
        Add(west, north + 1, amount * (1 - shareX) * shareZ);
        Add(west + 1, north + 1, amount * shareX * shareZ);
    }

    // Lays or digs ground on the samples round a place; how much was dug.
    private float Spread(Vector2 place, float amount)
    {
        int west = (int)place.X - Reach;
        int north = (int)place.Y - Reach;
        float dug = 0;
        for (int i = 0; i < DigWeights.Length; i++)
        {
            float part = amount * DigWeights[i];
            if (part != 0 && Add(west + (i % Side), north + (i / Side), part))
            {
                dug -= part;
            }
        }

        return dug;
    }

    private bool Add(int x, int z, float amount)
    {
        Vector2 sample = new Vector2(x, z);
        if (x < 0 || x >= _samplesX || z < 0 || z >= _samplesZ || Vector2.DistanceSquared(sample, _middle) >= _radius * _radius)
        {
            return false;
        }

        ref float height = ref _heights[(z * _samplesX) + x];
        height = Math.Clamp(height + (amount * _scale), TerrainGrid.LowestHeight, TerrainGrid.HighestHeight);
        return true;
    }

    // How much the brush weighs at a place; nothing off the ground.
    private readonly float Weigh(Vector2 place)
    {
        if (place.X < 0 || place.X >= _samplesX - 1 || place.Y < 0 || place.Y >= _samplesZ - 1)
        {
            return 0;
        }

        float distance = Vector2.Distance(place, _middle);
        return Falloff.GetWeight(distance, _radius, _falloff);
    }
}
