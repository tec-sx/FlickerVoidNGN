// The sun's beams: the air round the focus scatters the sun's light toward the camera wherever the sun reaches it, so whatever
// casts a shadow (leaves, an eave, a window's frame) cuts shafts out of the lit air, as in haze or dust. The air is thick where
// it is sheltered, with shade on both sides of the light, and clear in the open, so light that comes through a gap or a
// window shows as a shaft while a sunlit street or a room the sun floods stays clear, however far the view reaches across
// it (the fog and haze already thicken distance). MarchMain walks each view ray through that air at half the frame's size, a thread a texel:
// from where the ray enters the air (its top lies Pass.Height above Pass.Base, the focus's height, and it thins toward the
// top) to the scene's depth, it asks the sun's shadow map at each step whether the sun reaches the point and how sheltered
// the point is, and adds up the lit air, each texel starting its steps at its own offset of a 4 by 4 pattern. BlendMain lays
// the result on the lit scene, a thread a pixel: it averages the 4 by 4 texels round the pixel, which evens the pattern out,
// weighing each by how near its depth is to the pixel's so beams keep the edges of what stands in front of them, and adds the
// sun's light times the mood's beam colour and intensity for the lit air seen.

#include "Shading.hlsl"

struct LightBeamConstants
{
    // The beams' light, as a share of the sun's.
    float3 Color;
    // How high above the base the air reaches, and the base's height: the focus's.
    float Height;
    float Base;
    uint Frame;
    // The half size texture MarchMain writes: the length of lit air along the ray, and the distance to the scene.
    uint Shafts;
    uint Output;
};

[[vk::push_constant]] ConstantBuffer<LightBeamConstants> Pass : register(b0, space0);

static const uint Steps = 24;
// The longest stretch of air a ray is walked through, so its steps stay short.
static const float MaxLength = 64;
// How much of the beams' light a unit of lit air scatters; the rest builds up toward all of it over longer stretches.
static const float Thickness = 0.5;
// How far to each side of a point, across the sun's light, shade is looked for.
static const float ShelterReach = 2;
// The sun's height, as its direction's fall, from which the second way across the light begins to count and counts in full.
static const float SteepStart = 0.7;
static const float SteepEnd = 0.95;
// Lit air counts from nothing at the first distance from the camera to in full at the second: a beam is seen from outside it,
// and a camera standing in one would otherwise see all else through a veil.
static const float NearStart = 1.5;
static const float NearEnd = 6;
// The distance written where a ray meets nothing.
static const float Nowhere = 10000;
// How fast a texel's weight falls with the difference between its distance and the pixel's, per world unit.
static const float DepthSharpness = 2;
// The least and the most the angle between the view and the sun changes the beams' light by.
static const float LeastPhase = 0.5;
static const float MostPhase = 2;

// Offsets of a 4 by 4 ordered pattern, in sixteenths.
static const float Pattern[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

// The view ray through a pixel: where it starts on the near plane, which way it goes and how far the far plane lies.
float3 ViewRay(FrameData frame, float2 pixel, out float3 direction, out float reach)
{
    float3 nearPoint = WorldAtPixel(frame, pixel, 0);
    float3 farPoint = WorldAtPixel(frame, pixel, 1);
    reach = length(farPoint - nearPoint);
    direction = (farPoint - nearPoint) / reach;
    return nearPoint;
}

// How thick the air is at a height: whole at the base and below, thinning to nothing at its top.
float AirAt(float height)
{
    float thin = saturate(1 - (height - Pass.Base) / Pass.Height);
    return thin * thin;
}

// 1 where the sun reaches the point, 0 where its shadow map holds something nearer the sun, and the given value outside the map.
float SunAt(FrameData frame, Shadow shadow, float3 position, float outside)
{
    float4 clip = mul(float4(position, 1), shadow.WorldToAtlas);
    float3 atlas = clip.xyz / clip.w;
    bool insideTile = all(atlas.xy >= shadow.Rect.xy) && all(atlas.xy <= shadow.Rect.zw);
    if (!insideTile || atlas.z > 1)
    {
        return outside;
    }

    return ShadowTap(frame, atlas.xy, atlas.z - DepthBias);
}

// The share of shade on one side of a point, at half the reach and at all of it, a point past the shadow map counting as lit.
float ShadeBeside(FrameData frame, Shadow shadow, float3 position, float3 offset)
{
    float lit = SunAt(frame, shadow, position + offset * 0.5, 1) + SunAt(frame, shadow, position + offset, 1);
    return 1 - lit / 2;
}

// How sheltered a sunlit point is, from 0 in the open to 1: a beam is light with shade on both sides of it, so it is the
// lesser of the shade to the left and to the right, across the sun's light and level with the point. Beside the straight
// edge of an open shadow, under an eave or in a room the sun floods through a wide front there is shade on one side at
// most, and that is the open; in a gap between leaves, under a broken roof or behind a window there is shade on both. The
// other way across the light counts too, the more the steeper the sun, so a slit between two roofs under a high sun shows
// its curtain of light; under a low sun that way runs into the ground, which is shade but no shelter.
float ShelterAt(FrameData frame, Shadow shadow, float3 position, float3 across, float3 along, float steep, float turn)
{
    float reach = ShelterReach * (0.75 + 0.5 * turn);
    float left = ShadeBeside(frame, shadow, position, -across * reach);
    float right = ShadeBeside(frame, shadow, position, across * reach);
    float shade = min(left, right);
    if (steep > 0)
    {
        float before = ShadeBeside(frame, shadow, position, -along * reach);
        float after = ShadeBeside(frame, shadow, position, along * reach);
        shade = max(shade, min(before, after) * steep);
    }

    return smoothstep(0.25, 0.75, shade);
}

[numthreads(8, 8, 1)]
void MarchMain(uint3 id : SV_DispatchThreadID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    RWTexture2D<float4> shafts = RWTextures[Pass.Shafts];
    uint2 size = (uint2(frame.TargetSize) + 1) / 2;
    if (any(id.xy >= size))
    {
        return;
    }

    uint2 texel = min(id.xy * 2, uint2(frame.TargetSize) - 1);
    float2 pixel = float2(texel) + 0.5;
    float3 direction;
    float reach;
    float3 origin = ViewRay(frame, pixel, direction, reach);
    float depth = Textures[frame.Depth].Load(int3(texel, 0)).r;
    float sceneDistance = Nowhere;
    float end = reach;
    if (depth < 1)
    {
        sceneDistance = length(WorldAtPixel(frame, pixel, depth) - origin);
        end = sceneDistance;
    }

    // The ray is in the air only below its top.
    float start = 0;
    float top = Pass.Base + Pass.Height;
    if (abs(direction.y) > 1e-5)
    {
        float atTop = (top - origin.y) / direction.y;
        if (direction.y < 0)
        {
            start = max(start, atTop);
        }
        else
        {
            end = min(end, atTop);
        }
    }
    else if (origin.y >= top)
    {
        end = start;
    }

    end = min(end, start + MaxLength);
    if (end <= start || frame.SunShadow == None)
    {
        shafts[id.xy] = float4(0, sceneDistance, 0, 0);
        return;
    }

    Shadow shadow = LoadShadow(frame, frame.SunShadow);
    float stride = (end - start) / Steps;
    float offset = (Pattern[(id.y & 3) * 4 + (id.x & 3)] + 0.5) / 16;
    float3 toSun = -normalize(frame.SunDirection);
    float3 side = abs(toSun.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0);
    float3 across = normalize(cross(toSun, side));
    float3 along = cross(toSun, across);
    float steep = smoothstep(SteepStart, SteepEnd, abs(toSun.y));
    float lit = 0;
    for (uint step = 0; step < Steps; step++)
    {
        float distance = start + (step + offset) * stride;
        float3 position = origin + direction * distance;
        float air = AirAt(position.y) * smoothstep(NearStart, NearEnd, distance);
        if (air <= 0)
        {
            continue;
        }

        // Air past the shadow map, beyond the shadow distance, is not known to be lit, so it holds no beam.
        float sun = SunAt(frame, shadow, position, 0);
        if (sun <= 0)
        {
            continue;
        }

        float shelter = ShelterAt(frame, shadow, position, across, along, steep, offset);
        lit += air * sun * shelter;
    }

    shafts[id.xy] = float4(lit * stride, sceneDistance, 0, 0);
}

[numthreads(8, 8, 1)]
void BlendMain(uint3 id : SV_DispatchThreadID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    if (any(id.xy >= uint2(frame.TargetSize)))
    {
        return;
    }

    float2 pixel = float2(id.xy) + 0.5;
    float3 direction;
    float reach;
    float3 origin = ViewRay(frame, pixel, direction, reach);
    float depth = Textures[frame.Depth].Load(int3(id.xy, 0)).r;
    float sceneDistance = Nowhere;
    if (depth < 1)
    {
        sceneDistance = length(WorldAtPixel(frame, pixel, depth) - origin);
    }

    Texture2D shafts = Textures[Pass.Shafts];
    int2 size = (int2(frame.TargetSize) + 1) / 2;
    int2 first = (int2(id.xy) + 1) / 2 - 2;
    float lit = 0;
    float weights = 0;
    for (int y = 0; y < 4; y++)
    {
        for (int x = 0; x < 4; x++)
        {
            int2 texel = first + int2(x, y);
            if (any(texel < 0) || any(texel >= size))
            {
                continue;
            }

            float2 shaft = shafts.Load(int3(texel, 0)).rg;
            float weight = max(exp(-abs(shaft.g - sceneDistance) * DepthSharpness), 1e-4);
            lit += shaft.r * weight;
            weights += weight;
        }
    }

    if (weights <= 0 || lit <= 0)
    {
        return;
    }

    float seen = 1 - exp(-lit / weights * Thickness);
    float3 sunDirection = normalize(frame.SunDirection);
    float phase = clamp(Phase(dot(sunDirection, -direction), frame.FogAnisotropy), LeastPhase, MostPhase);
    float3 light = Pass.Color * (1 - frame.Ambient) * frame.SunLight * phase * seen;
    RWTexture2D<float4> output = RWTextures[Pass.Output];
    float4 color = output[id.xy];
    output[id.xy] = float4(color.rgb + light, color.a);
}
