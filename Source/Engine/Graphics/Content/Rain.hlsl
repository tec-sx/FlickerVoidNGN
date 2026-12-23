// The rings rain drops make on puddles (Lighting.hlsl) and water (WaterSurface.hlsl).

#pragma once

#include "Frame.hlsl"

// Rain drops ring outward over wet ground: one ring at a time in each cell of this size, each living a fraction of a second.
static const float RippleCell = 0.5;
static const float RippleRate = 1.6;
static const float RippleRadius = 0.15;
static const float RippleWidth = 0.02;

// How the rain's rings tilt the normal of wet ground or water at a point: the rings of its own cell and the cells round it, those
// that rain has started, each widening and fading over its life.
float2 RippleTilt(float2 ground, float rain, float time)
{
    float2 tilt = 0;
    int2 home = int2(floor(ground / RippleCell));
    for (int y = -1; y <= 1; y++)
    {
        for (int x = -1; x <= 1; x++)
        {
            int2 cell = home + int2(x, y);
            uint hash = Hash(uint(cell.x) * 73856093u ^ uint(cell.y) * 19349663u);
            float2 offset = float2(HashToUnit(hash), HashToUnit(Hash(hash)));
            float phase = HashToUnit(Hash(hash + 1u));
            float cycle = time * RippleRate + phase;
            uint drop = uint(floor(cycle));
            float chance = HashToUnit(Hash(hash ^ drop));
            if (chance > rain)
            {
                continue;
            }

            float life = cycle - floor(cycle);
            float2 center = (float2(cell) + 0.1 + 0.8 * offset) * RippleCell;
            float2 away = ground - center;
            float reach = length(away);
            float ring = (reach - life * RippleRadius) / RippleWidth;
            float strength = exp(-ring * ring) * (1 - life);
            tilt += away / max(reach, 1e-4) * strength;
        }
    }

    return tilt;
}
