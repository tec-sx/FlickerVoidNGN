using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;

namespace Straylight.Engine.Managers.Graphics.Rendering.Sky;

/// <summary>The sky's colours, sun, moon and stars as Sky.hlsl reads them (SkyData), 160 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuSky
{
    public const int Size = 160;

    public Vector3 Zenith;
    public float HorizonSoftness;
    public Vector3 Horizon;
    public float SunDiscCosine;
    public Vector3 Ground;
    public float SunDiscIntensity;
    public Vector3 TowardSun;
    public float SunGlow;
    public Vector3 SunColor;
    public float SunGlowRadians;
    public Vector3 TowardMoon;
    public float MoonDiscCosine;
    public Vector3 MoonColor;
    public float MoonDiscIntensity;
    public float MoonCorona;
    public float MoonDiscRadians;
    public float StarIntensity;
    public float SkyTanHalfView;
    public Vector3 StarPole;
    public float MaskStrength;
    public Vector3 BandColor;
    public float NorthRadians;

    /// <summary>The sky of a mood, painted by a mask whose north lies that many degrees round, or plain.</summary>
    public static GpuSky From(LightingMood mood, float north)
    {
        float sunRadius = float.DegreesToRadians(mood.SunDiscSize / 2);
        float moonRadius = float.DegreesToRadians(mood.MoonDiscSize / 2);
        float halfView = float.DegreesToRadians(mood.SkyFieldOfView / 2);
        GpuSky sky = new GpuSky();
        sky.Zenith = mood.SkyZenith;
        sky.HorizonSoftness = mood.HorizonSoftness;
        sky.Horizon = mood.SkyHorizon;
        sky.SunDiscCosine = MathF.Cos(sunRadius);
        sky.Ground = mood.SkyGround;
        sky.SunDiscIntensity = mood.SunDiscIntensity;
        sky.TowardSun = -Normalized(mood.SunDirection);
        sky.SunGlow = mood.SunGlow;
        sky.SunColor = mood.SunColor;
        sky.SunGlowRadians = float.DegreesToRadians(mood.SunGlowSize);
        sky.TowardMoon = -Normalized(mood.MoonDirection);
        sky.MoonDiscCosine = MathF.Cos(moonRadius);
        sky.MoonColor = mood.MoonColor;
        sky.MoonDiscIntensity = mood.MoonDiscIntensity;
        sky.MoonCorona = mood.MoonCorona;
        sky.MoonDiscRadians = moonRadius;
        sky.StarIntensity = mood.StarIntensity;
        sky.SkyTanHalfView = MathF.Tan(halfView);
        sky.StarPole = Normalized(mood.StarPole);
        sky.MaskStrength = mood.SkyMaskStrength;
        sky.BandColor = mood.SkyBandColor;
        sky.NorthRadians = float.DegreesToRadians(north);
        return sky;
    }

    private static Vector3 Normalized(Vector3 direction)
    {
        if (direction.LengthSquared() <= 0)
        {
            return -Vector3.UnitY;
        }

        return Vector3.Normalize(direction);
    }
}
