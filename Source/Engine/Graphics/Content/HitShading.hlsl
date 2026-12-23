// The light of a surface a ray hit, as the lighting pass lights it, but for the painted touches that depend on the view and the
// ambient occlusion; the lamps' is found by whoever asks.

#pragma once

#include "Frame.hlsl"
#include "Material.hlsl"
#include "Probes.hlsl"
#include "RayTracing.hlsl"

// How far rays leaving a hit surface toward the lights start off it, along its normal.
static const float HitOffset = 0.01;

// The sun's light on the surface, where a ray toward it meets nothing.
float3 SunOn(FrameData frame, Material material, float3 origin, float3 normal)
{
    float3 toSun = -normalize(frame.SunDirection);
    float3 sun = (1 - frame.Ambient) * Diffuse(material, dot(normal, toSun));
    if (all(sun <= 0) || all(frame.SunLight <= 0))
    {
        return 0;
    }

    return sun * frame.SunLight * TraceVisibility(frame, origin, toSun, 1e6);
}

// The light on a surface a ray hit along a direction: the ambient light's, the probes' and the sun's.
float3 SkyAndSunOn(FrameData frame, Material material, HitSurface surface, float3 direction)
{
    float3 origin = surface.Position + surface.Normal * HitOffset;
    float3 indoorPoint = IndoorPoint(surface.Position, surface.Normal);
    float3 light = frame.Ambient * IndoorAmbient(frame, indoorPoint);
    light += SampleProbes(frame, surface.Position, surface.Normal, -direction);
    return light + SunOn(frame, material, origin, surface.Normal);
}

// What the surface throws back of that light, and its glow.
float3 Leaving(Material material, HitSurface surface, float3 light)
{
    float3 shaded = ShadeSurface(material, surface.Albedo, light, 0, light, 0);
    return shaded + material.Emissive * material.EmissiveIntensity;
}
