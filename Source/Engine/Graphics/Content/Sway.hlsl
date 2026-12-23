// How a batch's copies move (SwayProfile.cs) in the frame's one wind: the trunk leans and swings about its lean, keeping its
// length, branches swing by their own weight and moment, cards turn part of the way to the camera and flutter, and what is touched
// leans away. The wind and the trunk's lean are the same sums as Wind.cs, for what the processor moves.
// The two tiers, the kept length and the smoothed triangle waves are Crysis's (Sousa 2007, GPU Gems 3, chapter 16).

#pragma once

#include "Draw.hlsl"
#include "Instance.hlsl"

static const float Tau = 6.28318530718;

// A card's half side at a weight of 1 (VertexSway.MostHalf).
static const float MostHalf = 2;

// How far a card's corners lean its normal outward, so a clump is lit as a small mass on the large one.
static const float Puff = 0.55;

struct SwayedVertex
{
    float3 Position;
    float3 Previous;
    float3 Normal;
};

// The wind's speed at a place once the air has gone so far: fronts 32 metres apart going downwind with ripples of 8 over them.
float WindSpeedAt(FrameData frame, float2 place, float travel)
{
    float along = dot(place, frame.WindAlong) - travel;
    float across = place.y * frame.WindAlong.x - place.x * frame.WindAlong.y;
    float front = sin(along * Tau / 32 + 1.3 * sin(across * Tau / 64));
    float ripple = sin(along * Tau / 8 + 2.1 + 0.9 * sin(across * Tau / 16));
    float gust = saturate(0.5 + 0.35 * front + 0.15 * ripple);
    return frame.WindSpeed * (1 - frame.WindGust + 2 * frame.WindGust * gust);
}

// A copy's own moment in the swing, from its wind phase and where it stands.
float SwayPhase(Instance copy)
{
    return Tau * (copy.WindPhase / 256.0 + frac(dot(copy.Position.xz, float2(0.13, 0.17))));
}

// How far what is fully pressed leans, as a share of its height: it lies at some 25 degrees over the ground.
static const float Pressed = 2.2;

// How many times a second something so high swings: a tree of 9 metres 0.3, a tuft of half a metre 1.3.
float SwayRate(float height)
{
    return 0.9 / sqrt(max(height, 0.05));
}

// How far the top leans along the wind and across it, as a share of the height.
float2 SwayLean(float bend, float height, float speed, float phase, float time)
{
    float lean = bend * saturate(speed / 30);
    float turn = Tau * SwayRate(height) * time;
    return float2(lean * (1 + 0.35 * sin(turn + phase)), 0.15 * lean * sin(turn * 0.83 + 1.7 * phase));
}

// A triangle wave from -1 to 1, its corners smoothed.
float SmoothTriangle(float x)
{
    float t = abs(frac(x + 0.5) * 2 - 1);
    return t * t * (3 - 2 * t) * 2 - 1;
}

// Where the vertex goes from its rest at a time and an air's travel.
float3 SwayedAt(FrameData frame, SwayProfile sway, float3 rest, float3 normal, float2 corner, Instance copy, float scale, float4 weights, float2 push, float time, float travel)
{
    float height = sway.Height * scale;
    float speed = WindSpeedAt(frame, copy.Position.xz, travel);
    float calm = saturate(speed / 1.5);
    float2 along = frame.WindAlong;
    float2 across = float2(-along.y, along.x);
    float phase = SwayPhase(copy);
    float3 arm = rest - copy.Position;
    float reach = length(arm);
    float share = saturate(arm.y / max(height, 0.01));

    float2 lean = SwayLean(sway.Bend, height, speed, phase, time);
    arm.xz += (along * lean.x + across * lean.y) * height * share * share;
    arm.xz += push * sway.Touch * Pressed * height * share;
    arm = normalize(arm + float3(0, 1e-5, 0)) * reach;

    float branch = Tau * weights.g;
    float turn = Tau * 2.2 * SwayRate(height) * time;
    float amount = sway.Branch * weights.r * calm * (0.15 + 0.85 * saturate(speed / 20));
    arm.y += amount * 0.6 * sin(turn + branch + phase);
    arm.xz += along * amount * 0.4 * sin(turn * 0.71 + 1.9 * branch + phase);
    arm.xz += across * amount * 0.3 * sin(turn * 1.31 + 2.7 * branch + phase);

    if (weights.b > 0)
    {
        float beat = time * (1.2 + 0.25 * speed) + branch + corner.x * 1.3 + corner.y * 2.1 + phase;
        float wave = SmoothTriangle(beat * 1.975 / Tau) + SmoothTriangle(beat * 0.793 / Tau);
        arm += normal * (sway.Flutter * calm * (0.3 + 0.7 * saturate(speed / 12)) * 0.5 * wave);
    }

    return copy.Position + arm;
}

// What touches push the grass by at a place, from -1 to 1 each way.
float2 TouchAt(FrameData frame, float2 place)
{
    if (frame.TouchMap == None)
    {
        return 0;
    }

    float2 uv = (place - frame.TouchRect.xy) * frame.TouchRect.zw;
    if (any(uv <= 0) || any(uv >= 1))
    {
        return 0;
    }

    return Textures[frame.TouchMap].SampleLevel(Samplers[frame.MaterialSampler], place * frame.TouchRect.zw, 0).rg;
}

// A vertex of a copy moved now and the frame before; a card (a vertex with a half side) is first turned toward the camera about its
// middle, its corner told by its uv in an atlas of two tiles by two.
SwayedVertex SwayVertex(FrameData frame, SwayProfile sway, float3 rest, float3 normal, float2 uv, Instance copy, float scale, float4 weights)
{
    normal = normalize(normal);
    float2 corner = 0;
    if (weights.b > 0)
    {
        corner = sign(frac(uv * 2) - 0.5) * float2(1, -1);
        float extent = weights.b * MostHalf * scale;
        float3 side = abs(normal.y) > 0.999 ? float3(1, 0, 0) : normalize(cross(float3(0, 1, 0), normal));
        float3 up = cross(normal, side);
        float3 middle = rest - (corner.x * side + corner.y * up) * extent;
        float3 back = ToCamera(frame, middle);
        float3 right = normalize(cross(float3(0, 1, 0), back) + float3(1e-5, 0, 0));
        float3 over = cross(back, right);

        // A card on the far side turns by its mirror, so it never folds edge on, and its front is always the camera's.
        if (sway.Facing > 0)
        {
            side = normalize(lerp(dot(side, right) < 0 ? -side : side, right, sway.Facing));
            up = normalize(lerp(dot(up, over) < 0 ? -up : up, over, sway.Facing));
        }

        rest = middle + (corner.x * side + corner.y * up) * extent;
        normal = normalize(normal + (corner.x * side + corner.y * up) * Puff);
    }

    float2 push = TouchAt(frame, copy.Position.xz);
    SwayedVertex swayed;
    swayed.Position = SwayedAt(frame, sway, rest, normal, corner, copy, scale, weights, push, frame.WindTime, frame.WindTravel);
    swayed.Previous = SwayedAt(frame, sway, rest, normal, corner, copy, scale, weights, push, frame.PreviousWindTime, frame.PreviousWindTravel);
    swayed.Normal = normal;
    return swayed;
}
