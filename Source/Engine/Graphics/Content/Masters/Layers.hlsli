// What the engine's masters share: a painted layer laid over a surface and a tint varying by place.

#pragma once

#include "Noise.hlsl"

// Brightens or darkens the color a little from place to place, with no edge between the places, by up to a quarter at full variation.
float3 VaryTint(float3 color, float3 position, float variation, float size)
{
    if (variation <= 0)
    {
        return color;
    }

    float3 place = position / max(size, 0.01);
    float shade = 0.65 * ValueNoise(place) + 0.35 * ValueNoise(place * 2.7 + 5.3);
    return color * (1 + (shade * 2 - 1) * variation * 0.25);
}

// Lays a layer of the tint, times its painting where it has one (its alpha is where it lies), over the surface's color by the
// amount.
float3 LayOver(Surface surface, uint painting, float3 tint, float scale, float amount, SamplerState sampler)
{
    float3 layer = tint;
    if (painting != None)
    {
        float4 painted = ReadBeside(Textures[NonUniformResourceIndex(painting)], sampler, surface, scale);
        layer *= painted.rgb;
        amount *= painted.a;
    }

    return lerp(surface.Albedo.rgb, layer, saturate(amount));
}
