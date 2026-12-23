using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Making;

namespace Straylight.Extensions.Vehicles.Lamps;

/// <summary>How the lamps of every vehicle light the world: warm beams ahead, red and orange pools behind and beside.</summary>
internal static class LampLights
{
    // A spot shines along its -Z and a vehicle's nose is +Z; the beams dip this many degrees.
    private const float Dip = 4;

    private static readonly Vector3 Warm = new Vector3(1, 0.86f, 0.62f);
    private static readonly Vector3 Red = new Vector3(1, 0.06f, 0.03f);
    private static readonly Vector3 Orange = new Vector3(1, 0.45f, 0.06f);

    /// <summary>How a light that shines ahead is turned on its vehicle.</summary>
    public static readonly Quaternion Ahead = FindAhead();

    /// <summary>A head lamp's beam; a driver's throws shadows, as few lights may.</summary>
    public static SpotLight GetBeam(bool castsShadows)
    {
        SpotLight beam = SpotLight.Default();
        beam.Color = Warm;
        beam.Intensity = 40;
        beam.Range = 26;
        beam.InnerConeAngle = 10;
        beam.OuterConeAngle = 30;
        beam.SourceRadius = 0.08f;
        beam.CastsShadows = castsShadows;
        return beam;
    }

    public static PointLight GetGlow(VehicleLampType lamp, LampGlowType glow)
    {
        PointLight light = PointLight.Default();
        light.Color = Orange;
        light.Intensity = 1.2f;
        light.Range = 3;
        if (lamp == VehicleLampType.Tail)
        {
            light.Color = Red;
            light.Intensity = 0.7f;
            if (glow == LampGlowType.Bright)
            {
                light.Intensity = 2.4f;
                light.Range = 4.5f;
            }
        }

        return light;
    }

    private static Quaternion FindAhead()
    {
        Quaternion around = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
        Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -float.DegreesToRadians(Dip));
        return around * down;
    }
}
