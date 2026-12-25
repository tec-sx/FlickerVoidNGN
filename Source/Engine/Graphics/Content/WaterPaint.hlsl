// Paints the ripples and the foam of water whose look names no paintings of its own, once, a tile that repeats: in red and green how
// far each ripple tilts the surface across and along the way it runs, in blue the square of that tilt, whose coarser levels tell how
// much of it they lost, and in alpha the foam, which shows where its paint is above 1 less how much foam there is.

#include "Water.hlsl"

[[vk::push_constant]] ConstantBuffer<WaterConstants> Pass : register(b0, space0);

// How much the ripples tilt the surface on the whole.
static const float Tilt = 0.25;

float4 CellNoise(int2 cell, int2 cells, uint seed)
{
    uint2 wrapped = uint2((cell % cells + cells) % cells);
    uint hash = Hash(wrapped.x + Hash(wrapped.y + Hash(seed)));
    float4 noise;
    noise.x = HashToUnit(hash);
    hash = Hash(hash);
    noise.y = HashToUnit(hash);
    hash = Hash(hash);
    noise.z = HashToUnit(hash);
    hash = Hash(hash);
    noise.w = HashToUnit(hash);
    return noise;
}

// The water's height as a brush lays it: long shallow hollows across the way the ripples run, one over the other, so that where two
// meet a sharp crest is left between them.
float Hollows(float2 uv, int2 cells, uint seed)
{
    float2 place = uv * cells;
    int2 home = int2(floor(place));
    float deepest = 0;
    for (int y = -2; y <= 2; y++)
    {
        for (int x = -2; x <= 2; x++)
        {
            int2 cell = home + int2(x, y);
            float4 noise = CellNoise(cell, cells, seed);
            float2 away = place - (float2(cell) + 0.15 + 0.7 * noise.xy);
            float turn = (noise.z - 0.5) * 0.9;
            float2 local = float2(away.x + away.y * turn, away.y - away.x * turn * 0.5);
            local.y += (noise.w - 0.5) * 0.7 * local.x * local.x;
            float2 size = float2(1.35, 0.85) * (0.75 + 0.5 * noise.w);
            local /= size;
            float reach = saturate(1 - dot(local, local));
            float depth = reach * (0.55 + 0.45 * noise.z);
            // Rounded where two hollows cross, by a brush's width.
            float mix = saturate(0.5 + (depth - deepest) / 0.12);
            deepest = lerp(deepest, depth, mix) + 0.03 * mix * (1 - mix);
        }
    }

    return -deepest;
}

float RippleHeight(float2 uv)
{
    return Hollows(uv, int2(5, 8), 11) + 0.4 * Hollows(uv + 0.37, int2(11, 17), 23) + 0.12 * Hollows(uv + 0.71, int2(29, 41), 37);
}

// How near a place is to the border between two of the cells scattered over the tile: 1 on it, less toward the cells' middles.
float Lace(float2 uv, int2 cells, uint seed)
{
    float2 place = uv * cells;
    int2 home = int2(floor(place));
    float nearest = 9;
    float second = 9;
    for (int y = -2; y <= 2; y++)
    {
        for (int x = -2; x <= 2; x++)
        {
            int2 cell = home + int2(x, y);
            float4 noise = CellNoise(cell, cells, seed);
            float2 away = place - (float2(cell) + noise.xy);
            float reach = length(away) + 0.25 * noise.z;
            second = min(second, max(reach, nearest));
            nearest = min(nearest, reach);
        }
    }

    return 1 - saturate((second - nearest) * 1.15);
}

float Blots(float2 uv, int2 cells, uint seed)
{
    float2 place = uv * cells;
    float2 cell = floor(place);
    float2 share = place - cell;
    share = share * share * (3 - 2 * share);
    int2 corner = int2(cell);
    float top = lerp(CellNoise(corner, cells, seed).x, CellNoise(corner + int2(1, 0), cells, seed).x, share.x);
    float bottom = lerp(CellNoise(corner + int2(0, 1), cells, seed).x, CellNoise(corner + int2(1, 1), cells, seed).x, share.x);
    return lerp(top, bottom, share.y);
}

float Foam(float2 uv)
{
    float2 warp = float2(Blots(uv, int2(7, 7), 41), Blots(uv, int2(7, 7), 43)) - 0.5;
    float2 fine = float2(Blots(uv, int2(31, 31), 47), Blots(uv, int2(31, 31), 53)) - 0.5;
    float2 bent = uv + warp * 0.10 + fine * 0.018;
    float broad = Lace(bent, int2(6, 6), 61);
    float small = Lace(bent + warp * 0.05, int2(17, 17), 67);
    float blot = 0.6 * Blots(uv, int2(5, 5), 71) + 0.4 * Blots(uv, int2(13, 13), 73);
    float foam = 0.5 * broad * broad + 0.28 * small + 0.5 * (blot - 0.5) + 0.16;
    float bristle = Blots(uv, int2(23, 97), 79) - 0.5;
    return saturate(foam + 0.1 * bristle);
}

[numthreads(8, 8, 1)]
void ComputeMain(uint3 id : SV_DispatchThreadID)
{
    RWTexture2D<float4> output = RWTextures[Pass.Output];
    float size;
    output.GetDimensions(size, size);
    float2 uv = (float2(id.xy) + 0.5) / size;
    float step = 1 / size;
    float height = RippleHeight(uv);
    float2 slope = float2(RippleHeight(uv + float2(step, 0)), RippleHeight(uv + float2(0, step))) - height;
    // A tile's side is taken for 1, over which the hollows are some hundredths deep.
    float2 tilt = -slope * size * Tilt / 6.5;
    output[id.xy] = float4(tilt, dot(tilt, tilt), Foam(uv));
}
