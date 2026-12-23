// The sky's light along a direction, shared by the pass that paints the sky (Sky.hlsl) and the water that mirrors it: the mood's
// gradient, painted by the scene's mask, and over it the sun's and the moon's discs, glow and corona.

#pragma once

#include "Frame.hlsl"
#include "Grade.hlsl"
#include "Haze.hlsl"

// What the sky is painted with and on: its mask and the canvas, or None, the sampler both are read with, which repeats, and what
// tints the canvas.
struct SkyPicture
{
    uint Mask;
    uint Canvas;
    uint WrapSampler;
    float3 CanvasTint;
};

// Mirrors GpuSky.
struct SkyData
{
    float3 Zenith;
    float HorizonSoftness;
    float3 Horizon;
    float SunDiscCosine;
    float3 Ground;
    float SunDiscIntensity;
    float3 TowardSun;
    float SunGlow;
    float3 SunColor;
    float SunGlowRadians;
    float3 TowardMoon;
    float MoonDiscCosine;
    float3 MoonColor;
    float MoonDiscIntensity;
    float MoonCorona;
    float MoonDiscRadians;
    float StarIntensity;
    float SkyTanHalfView;
    float3 StarPole;
    float MaskStrength;
    float3 BandColor;
    float NorthRadians;
};

// How much darker the ground is straight down than at the horizon.
static const float GroundFalloff = 0.14;

// The width of a disc's soft rim, as a share of its radius.
static const float DiscRim = 0.15;

// The painted mask's channels along a direction (position in the gradient, band, glow held back, stars), or the plain sky's
// when the scene paints none: around by compass from north at both edges, up from the horizon at the bottom to the zenith at
// the top, held at the horizon's row below it.
float4 SampleMask(SkyData sky, SkyPicture picture, float3 direction)
{
    float elevation = direction.y;
    float plain = smoothstep(0, 0.6, max(elevation, 0));
    if (picture.Mask == None)
    {
        return float4(plain, 0, 0, 1);
    }

    float3 north = float3(sin(sky.NorthRadians), 0, -cos(sky.NorthRadians));
    float3 east = float3(cos(sky.NorthRadians), 0, sin(sky.NorthRadians));
    float around = atan2(dot(direction, east), dot(direction, north)) / (2 * 3.14159265);
    around -= floor(around);
    Texture2D mask = Textures[picture.Mask];
    uint width;
    uint height;
    uint levels;
    mask.GetDimensions(0, width, height, levels);
    float up = asin(clamp(elevation, 0, 1)) / (0.5 * 3.14159265);
    float halfTexel = 0.5 / height;
    float v = clamp(1 - up, halfTexel, 1 - halfTexel);
    float4 painted = mask.SampleLevel(Samplers[picture.WrapSampler], float2(around, v), 0);
    float4 unpainted = float4(plain, 0, 0, 1);
    return lerp(unpainted, painted, sky.MaskStrength);
}

// How much of the sky, rather than the ground, shows at an elevation.
float SkyShare(SkyData sky, float elevation)
{
    float softness = max(sky.HorizonSoftness, 1e-4);
    return smoothstep(-softness, softness, elevation);
}

// The gradient's colour on the screen, linear, at a position in it and with a share of the band laid over the sky.
float3 Gradient(SkyData sky, float elevation, float4 mask)
{
    float3 above = lerp(sky.Horizon, sky.Zenith, saturate(mask.r));
    above = lerp(above, sky.BandColor, saturate(mask.g));
    float3 below = lerp(sky.Ground, sky.Ground * GroundFalloff, smoothstep(0, 0.4, max(-elevation, 0)));
    return lerp(below, above, SkyShare(sky, elevation));
}

// What a sky's colour is multiplied by where it is painted: over a canvas its average brightness (as Post.hlsl weighs it), so a dark
// sky stays dark; 1 without one.
float CanvasLight(SkyPicture picture)
{
    if (picture.Canvas == None)
    {
        return 1;
    }

    Texture2D canvas = Textures[picture.Canvas];
    uint width;
    uint height;
    uint levels;
    canvas.GetDimensions(0, width, height, levels);
    float3 averageCanvas = canvas.SampleLevel(Samplers[picture.WrapSampler], 0.5, levels - 1).rgb * picture.CanvasTint;
    return max(dot(averageCanvas, ToLuminance), 1e-3);
}

// 1 inside a disc of the cosine of its radius, falling to 0 over a soft rim.
float Disc(float cosine, float discCosine)
{
    float radius = acos(clamp(discCosine, -1, 1));
    float angle = acos(clamp(cosine, -1, 1));
    return 1 - smoothstep(radius * (1 - DiscRim), radius, angle);
}

// The sun's disc and glow, as light; the mask's blue holds the glow back.
float3 SunLight(SkyData sky, float3 direction, float heldBack)
{
    float cosine = dot(direction, sky.TowardSun);
    float disc = Disc(cosine, sky.SunDiscCosine) * sky.SunDiscIntensity;
    float angle = acos(clamp(cosine, -1, 1));
    float reach = saturate(1 - angle / max(sky.SunGlowRadians, 1e-4));
    float glow = sky.SunGlow * reach * reach * (1 - saturate(heldBack));
    return sky.SunColor * (disc + glow);
}

// The moon's disc, lit where its face turns toward the sun as a ball is, and its corona, as bright as its lit share.
float3 MoonLight(SkyData sky, float3 direction)
{
    float3 centre = sky.TowardMoon;
    float cosine = dot(direction, centre);
    float lit = (1 - dot(sky.TowardSun, centre)) * 0.5;
    float3 light = 0;
    float disc = Disc(cosine, sky.MoonDiscCosine);
    if (disc > 0 && cosine > 0)
    {
        float radius = max(sin(sky.MoonDiscRadians), 1e-5);
        float3 across = (direction - centre * cosine) / radius;
        float facing = sqrt(saturate(1 - dot(across, across)));
        float3 normal = across - centre * facing;
        float shade = saturate(dot(normal, sky.TowardSun));
        light += sky.MoonColor * (disc * shade * sky.MoonDiscIntensity);
    }

    float angle = acos(clamp(cosine, -1, 1));
    float reach = saturate(1 - angle / max(sky.MoonDiscRadians * 6, 1e-4));
    light += sky.MoonColor * (sky.MoonCorona * lit * reach * reach);
    return light;
}

// The light of the sky's gradient seen along a direction, turned back through the grade, with the haze over it.
float3 GradientLight(FrameData frame, SkyData sky, SkyPicture picture, Grading grade, float3 direction, float3 gradient)
{
    float3 screen = gradient * CanvasLight(picture);
    return lerp(Ungrade(grade, screen), Ungrade(grade, frame.HazeColor), SkyHazeAmount(frame, direction.y));
}

// All the sky's light along a direction but its stars'.
float3 SkyAlong(FrameData frame, SkyData sky, SkyPicture picture, Grading grade, float3 direction)
{
    float4 mask = SampleMask(sky, picture, direction);
    float3 gradient = Gradient(sky, direction.y, mask);
    float3 light = GradientLight(frame, sky, picture, grade, direction, gradient);
    float3 bodies = SunLight(sky, direction, mask.b) + MoonLight(sky, direction);
    return light + bodies * SkyShare(sky, direction.y);
}
