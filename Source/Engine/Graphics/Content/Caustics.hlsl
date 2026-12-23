// The net of light a rippled surface throws on what lies under it: where the ripples gather the light it is as much brighter as the
// patch it falls on is smaller (the rule of Evan Wallace's WebGL Water, worked out here from eight waves' curvature instead of drawn).

#pragma once

#include "Waves.hlsl"

// The eight ripples: the way each runs, scaled by how many radians it turns a metre. Their curvature is the same, their lengths from
// 1.9 to 0.37 metres, and no two run alike, so the net never repeats to the eye.
static const float4 CausticX[2] = { float4(3.31, -1.62, -4.87, 5.02), float4(-9.35, 2.06, 11.9, -8.21) };
static const float4 CausticZ[2] = { float4(0.42, 3.88, -2.51, 4.61), float4(1.48, -10.9, 5.33, 14.8) };
static const float CausticCurve = 1.15;

// Light bent by water leaves its way by a quarter of the surface's tilt, a metre a metre down.
static const float WaterBend = 0.25;

// How bright the light is at a place so far under the surface it came through, 1 on the whole, and `ruffle` is how high the ripples
// stand.
float CausticAt(float2 place, float depth, float ruffle, float time)
{
    float reach = WaterBend * min(depth, 2.2) * ruffle;
    // Bent a little over some metres, so the net runs nowhere straight.
    place += 0.35 * sin(place.yx * float2(0.83, 1.07) + float2(0.31, 0.27) * time);
    float2 moved = 0;
    [unroll]
    for (uint first = 0; first < 2; first++)
    {
        float4 number = sqrt(CausticX[first] * CausticX[first] + CausticZ[first] * CausticZ[first]);
        float4 turn = CausticX[first] * place.x + CausticZ[first] * place.y - 1.55 * sqrt(number) * time;
        float4 tilt = CausticCurve / number * cos(turn) / number;
        moved += float2(dot(tilt, CausticX[first]), dot(tilt, CausticZ[first]));
    }

    // Where on the surface the light that lands here came through, near enough.
    float2 through = place + moved * reach;
    float3 curve = 0;
    [unroll]
    for (uint second = 0; second < 2; second++)
    {
        float4 squares = CausticX[second] * CausticX[second] + CausticZ[second] * CausticZ[second];
        float4 turn = CausticX[second] * through.x + CausticZ[second] * through.y - 1.55 * sqrt(sqrt(squares)) * time;
        float4 bend = -CausticCurve / squares * sin(turn);
        curve += float3(dot(bend, CausticX[second] * CausticX[second]), dot(bend, CausticZ[second] * CausticZ[second]), dot(bend, CausticX[second] * CausticZ[second]));
    }

    curve *= reach;
    float area = (1 + curve.x) * (1 + curve.y) - curve.z * curve.z;
    return 1 / max(abs(area), 0.18);
}
