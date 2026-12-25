// What stands over the water and shows in it. Where the frame traces rays (WATER_RAYS) that is what a ray from the water meets, on the
// screen or off it; else it is what the screen shows along the ray, and nothing past the picture's edge.

#pragma once

#include "Shading.hlsl"
#include "Water.hlsl"

#ifdef WATER_RAYS
#include "HitShading.hlsl"
#endif

// How far a surface the screen shows may lie from a place, in depth, and still be the surface there.
static const float SamePlace = 0.3;

// Whether the screen shows the scene behind the water just at a place, and its light there.
bool ShowsAt(FrameData frame, WaterFrame water, float3 place, out float2 pixel, out float3 color)
{
    float4 clip = mul(float4(place, 1), frame.ViewProjection);
    pixel = ClipToPixel(frame, clip);
    color = 0;
    if (clip.w <= 0 || any(pixel < 0) || any(pixel >= frame.TargetSize))
    {
        return false;
    }

    int3 texel = int3(pixel, 0);
    float depth = Textures[water.DepthBehind].Load(texel).r;
    float3 seen = WorldAtPixel(frame, pixel, depth);
    if (depth >= 1 || distance(seen, place) > SamePlace)
    {
        return false;
    }

    color = Textures[frame.Behind].Load(texel).rgb;
    return true;
}

#ifdef WATER_RAYS

static const float MirrorReach = 300;

// How far along its way a ray from the water starts.
static const float RayLift = 0.02;

// The light of the lamps on a surface the screen does not show, by the cluster nearest to it on the screen.
float3 LampsNear(FrameData frame, float2 pixel, Material material, HitSurface surface)
{
    float3 light = 0;
    ByteAddressBuffer buffer = Buffers[ClusterBufferIndex(frame)];
    uint cluster = FindCluster(frame, pixel, surface.Position);
    uint2 range = buffer.Load<uint2>(frame.ClustersOffset + cluster * 8);
    for (uint index = 0; index < range.y; index++)
    {
        Light lamp = LoadLight(frame, buffer.Load<uint>(frame.IndicesOffset + (range.x + index) * 4));
        float3 direction;
        float3 incoming = IncomingLight(frame, lamp, surface.Position, surface.Normal, 0, false, direction);
        light += incoming * Diffuse(material, dot(surface.Normal, direction));
    }

    return light;
}

// The light of what stands along a direction from a place on the water, how much of what is seen there it fills and how far it is.
float4 SeenAlong(FrameData frame, WaterFrame water, float3 position, float3 direction, out float reach)
{
    float3 origin = position + direction * RayLift;
    RayHit hit = TraceClosest(frame, origin, direction, MirrorReach);
    reach = hit.Distance;
    if (!hit.Hit)
    {
        return 0;
    }

    float2 pixel;
    float3 color;
    if (ShowsAt(frame, water, origin + direction * hit.Distance, pixel, color))
    {
        return float4(color, 1);
    }

    HitSurface surface = LoadHitSurface(frame, hit, origin, direction);
    if (dot(surface.Normal, direction) > 0)
    {
        surface.Normal = -surface.Normal;
    }

    pixel = clamp(pixel, 0, frame.TargetSize - 1);
    Material material = LoadMaterial(frame, surface.Material);
    float3 light = SkyAndSunOn(frame, material, surface, direction) + LampsNear(frame, pixel, material, surface);
    color = Leaving(material, surface, light);
    if (frame.FogVolume != None)
    {
        float4 fog = SampleFog(frame, pixel, max(dot(float4(surface.Position, 1), frame.DepthAxis), 0));
        color = color * fog.a + fog.rgb;
    }

    return float4(color, 1);
}

#else

static const float MirrorReach = 60;
static const uint MarchSteps = 24;
static const uint MarchHalvings = 5;

// Over how much of the picture's height the mirror gives way to the sky before the picture ends.
static const float EdgeFade = 0.08;

float4 SeenAlong(FrameData frame, WaterFrame water, float3 position, float3 direction, out float reach)
{
    reach = MirrorReach;
    // A straight line is one on the screen too, the depth buffer's depth along it.
    float4 first = mul(float4(position, 1), frame.ViewProjection);
    float4 last = mul(float4(position + direction * MirrorReach, 1), frame.ViewProjection);
    if (last.w < 0.05)
    {
        last = lerp(first, last, (first.w - 0.05) / (first.w - last.w));
    }

    float3 from = float3(ClipToPixel(frame, first), first.z / first.w);
    float3 way = float3(ClipToPixel(frame, last), last.z / last.w) - from;
    float2 edge = float2(way.x > 0 ? frame.TargetSize.x : 0, way.y > 0 ? frame.TargetSize.y : 0);
    float2 shares = (edge - from.xy) / select(abs(way.xy) > 1e-3, way.xy, 1e-3);
    float end = saturate(min(shares.x, shares.y));
    Texture2D depths = Textures[water.DepthBehind];
    int2 lastTexel = int2(frame.TargetSize) - 1;
    float before = 0;
    for (uint number = 1; number <= MarchSteps; number++)
    {
        // Small steps near the water, where its bank meets it.
        float share = float(number) / MarchSteps;
        float at = end * share * share;
        float3 there = from + way * at;
        if (there.z <= depths.Load(int3(min(int2(there.xy), lastTexel), 0)).r)
        {
            before = at;
            continue;
        }

        float near = before;
        float far = at;
        for (uint halving = 0; halving < MarchHalvings; halving++)
        {
            float middle = (near + far) / 2;
            there = from + way * middle;
            bool behind = there.z > depths.Load(int3(min(int2(there.xy), lastTexel), 0)).r;
            near = behind ? near : middle;
            far = behind ? middle : far;
        }

        there = from + way * far;
        float3 place = WorldAtPixel(frame, there.xy, there.z);
        float2 pixel;
        float3 color;
        if (ShowsAt(frame, water, place, pixel, color))
        {
            reach = distance(place, position);
            float2 border = min(pixel, frame.TargetSize - pixel);
            return float4(color, saturate(min(border.x, border.y) / (EdgeFade * frame.TargetSize.y)));
        }

        before = at;
    }

    return 0;
}

#endif

// The light that comes from along a direction to a place on the water where nothing stands in its way.
float3 OpenAlong(FrameData frame, WaterFrame water, float3 position, float3 direction, float3 ambient)
{
    if (IsIndoors(frame, position))
    {
        return ambient;
    }

    return SkyAlong(frame, water.Sky, WaterSky(water), water.Grade, direction);
}
