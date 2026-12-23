// Scatters a painting over a plane in hexagons, each showing another part of it, so its repeat is never seen: Mikkelsen's
// "Practical Real-Time Hex-Tiling" (2022), ported from his hextile-demo (hextiling.h, MIT, Copyright (c) 2022 mmikk).
// The hexagons are not turned, as a painting's strokes keep their direction, and a hexagon's part comes from its whole numbers, so
// it holds far from the origin.

#pragma once

// The three hexagons round a place: where each reads the painting from, and its share of the place.
struct HexTiles
{
    float2 Offsets[3];
    float3 Weights;
};

// Two numbers from 0 to 1 for a hexagon.
float2 HexHash(int2 cell)
{
    uint2 mixed = uint2(cell) * 1664525u + 1013904223u;
    mixed.x += mixed.y * 1664525u;
    mixed.y += mixed.x * 1664525u;
    mixed ^= mixed >> 16;
    mixed.x += mixed.y * 1664525u;
    mixed.y += mixed.x * 1664525u;
    mixed ^= mixed >> 16;
    return float2(mixed) * (1.0 / 4294967296.0);
}

HexTiles FindHexTiles(float2 place)
{
    // The plane skewed into a grid of triangles, a corner of each the middle of a hexagon.
    const float2x2 toSkewed = float2x2(1.0, -0.57735027, 0.0, 1.15470054);
    float2 skewed = mul(toSkewed, place * 2 * sqrt(3.0));
    int2 base = int2(floor(skewed));
    float3 inside = float3(frac(skewed), 0);
    inside.z = 1 - inside.x - inside.y;
    float upper = step(0, -inside.z);
    float turn = 2 * upper - 1;
    int corner = int(upper);

    HexTiles tiles;
    tiles.Offsets[0] = HexHash(base + int2(corner, corner));
    tiles.Offsets[1] = HexHash(base + int2(corner, 1 - corner));
    tiles.Offsets[2] = HexHash(base + int2(1 - corner, corner));
    float3 weights = float3(-inside.z * turn, upper - inside.y * turn, upper - inside.x * turn);
    weights = pow(saturate(weights), 7);
    tiles.Weights = weights / (weights.x + weights.y + weights.z);
    return tiles;
}
