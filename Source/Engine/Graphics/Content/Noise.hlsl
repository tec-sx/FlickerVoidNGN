// Smooth noise the shaders break even things up by: the fog, the puddles, the water.

#pragma once

#include "Frame.hlsl"

// A value between 0 and 1 for a corner of the noise's grid.
float NoiseCorner(int3 corner)
{
    return HashToUnit(Hash(uint(corner.x) + Hash(uint(corner.y) + Hash(uint(corner.z)))));
}

// Smooth value noise between 0 and 1 over a grid of unit cells.
float ValueNoise(float3 position)
{
    float3 cell = floor(position);
    float3 fraction = position - cell;
    float3 blend = fraction * fraction * (3 - 2 * fraction);
    int3 corner = int3(cell);
    float x00 = lerp(NoiseCorner(corner), NoiseCorner(corner + int3(1, 0, 0)), blend.x);
    float x10 = lerp(NoiseCorner(corner + int3(0, 1, 0)), NoiseCorner(corner + int3(1, 1, 0)), blend.x);
    float x01 = lerp(NoiseCorner(corner + int3(0, 0, 1)), NoiseCorner(corner + int3(1, 0, 1)), blend.x);
    float x11 = lerp(NoiseCorner(corner + int3(0, 1, 1)), NoiseCorner(corner + int3(1, 1, 1)), blend.x);
    float y0 = lerp(x00, x10, blend.y);
    float y1 = lerp(x01, x11, blend.y);
    return lerp(y0, y1, blend.z);
}
