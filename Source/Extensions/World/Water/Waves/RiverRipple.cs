using System;
using System.Runtime.Intrinsics;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Extensions.Water.Waves;

/// <summary>A river's own small waves, which run down it: the same sum Waves.hlsl draws them by.</summary>
public static class RiverRipple
{
    /// <summary>The highest a river's ripples stand, in metres.</summary>
    public const float MostHeight = 0.15f;

    /// <summary>
    /// How far over the course the water stands at a distance along it and a share across it, -1 the left bank and 1 the right, where it
    /// runs at the speed: nothing at the banks, more the faster it runs.
    /// </summary>
    public static float Height(in WaterWaves waves, float ripple, float along, float across, float speed, float time)
    {
        Vector256<float> angle = (waves.Number * along) - (waves.Frequency * time) + waves.Phase;
        float sum = Vector256.Sum(waves.Amplitude * Vector256.Sin(angle));
        float height = MathF.Min(ripple * speed * speed, MostHeight);
        return height * MathF.Max(1 - (across * across), 0) * sum;
    }
}
