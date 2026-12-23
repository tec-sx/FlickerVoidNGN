using System;
using System.Numerics;
using System.Runtime.Intrinsics;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Extensions.Water.Waves;

/// <summary>
/// The surface of a lake or the sea, the same sums Waves.hlsl draws it by: waves that draw the water together under their crests
/// (Gerstner's), as high as the wind and the depth let them stand.
/// </summary>
public static class WaveFunction
{
    /// <summary>A time as the waves take it: turned round after their period.</summary>
    public static float ToWaveTime(double time)
    {
        return (float)(time % WaterWaves.Period);
    }

    /// <summary>The share of the waves' height a wind of so many metres a second raises.</summary>
    public static float WindShare(float calm, float fullWind, float wind)
    {
        float blown = Math.Clamp(wind / fullWind, 0, 1);
        return calm + ((1 - calm) * blown);
    }

    /// <summary>The share of the waves' height that stands over the depth: none at the waterline, whole from the damping depth.</summary>
    public static float DepthShare(float depth, float dampDepth)
    {
        float deep = Math.Clamp(depth / dampDepth, 0, 1);
        return deep * deep * (3 - (2 * deep));
    }

    /// <summary>
    /// Where the water that rests at the place (x and z) is moved to at the time (<see cref="ToWaveTime"/>). Waves shorter than twice
    /// <paramref name="leastLength"/> are left out, as something that long does not feel them.
    /// </summary>
    public static WavePoint Move(in WaterWaves waves, float share, Vector2 rest, float time, float leastLength)
    {
        Vector256<float> angle = (waves.Number * ((waves.DirectionX * rest.X) + (waves.DirectionZ * rest.Y))) - (waves.Frequency * time) + waves.Phase;
        Vector256<float> sine = Vector256.Sin(angle);
        Vector256<float> cosine = Vector256.Cos(angle);
        Vector256<float> shortest = Vector256.Create(MathF.PI / MathF.Max(leastLength, 1e-3f));
        Vector256<float> felt = Vector256.LessThanOrEqual(waves.Number, shortest);
        Vector256<float> amplitude = (waves.Amplitude * waves.Geometric * share) & felt;
        Vector256<float> drawn = waves.Steepness * amplitude;
        Vector256<float> slope = waves.Number * amplitude * sine;
        Vector256<float> gathered = waves.Number * drawn * cosine;
        Vector256<float> acrossX = waves.DirectionX * drawn * sine;
        Vector256<float> acrossZ = waves.DirectionZ * drawn * sine;
        float gatheredX = Vector256.Sum(gathered * waves.DirectionX * waves.DirectionX);
        float gatheredZ = Vector256.Sum(gathered * waves.DirectionZ * waves.DirectionZ);
        float gatheredBoth = Vector256.Sum(gathered * waves.DirectionX * waves.DirectionZ);
        float height = Vector256.Sum(amplitude * cosine);
        WavePoint point = new WavePoint();
        point.Offset = new Vector3(-Vector256.Sum(acrossX), height, -Vector256.Sum(acrossZ));
        point.Area = ((1 - gatheredX) * (1 - gatheredZ)) - (gatheredBoth * gatheredBoth);
        float slopeX = Vector256.Sum(slope * waves.DirectionX);
        float slopeZ = Vector256.Sum(slope * waves.DirectionZ);
        Vector3 normal = new Vector3(slopeX, 1 - Vector256.Sum(gathered), slopeZ);
        point.Normal = Vector3.Normalize(normal);
        return point;
    }

    /// <summary>
    /// The surface over the place (x and z), whatever water the waves moved there: its height over the level is the offset's. Three
    /// steps undo the sideways moves, each leaving less than the steepness of the way still to go.
    /// </summary>
    public static WavePoint Over(in WaterWaves waves, float share, Vector2 place, float time, float leastLength)
    {
        WavePoint point = Move(waves, share, place, time, leastLength);
        for (int step = 0; step < 3; step++)
        {
            Vector2 moved = new Vector2(point.Offset.X, point.Offset.Z);
            point = Move(waves, share, place - moved, time, leastLength);
        }

        return point;
    }
}
