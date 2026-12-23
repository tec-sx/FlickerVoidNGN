// How far plants are pushed aside (TouchPass.cs), a picture of the ground from above whose texels stand for fixed squares of the world,
// 64 metres apart each way. Red and green: the push along x and z, from -1 to 1.

#include "Frame.hlsl"

struct TouchConstants
{
    float2 WindowMin;
    float2 WindowMinBefore;
    uint Touches;
    uint Count;
    uint Before;
    uint Output;
    float Seconds;
    float3 Padding;
};

[[vk::push_constant]] ConstantBuffer<TouchConstants> Pass : register(b0, space0);

static const int Size = 256;
static const float WindowSize = 64;

// How much of its push a plant loses a second, and how far past what touches it one is still moved, in the toucher's radii.
static const float Rise = 0.35;
static const float Reach = 1.7;

[numthreads(8, 8, 1)]
void TouchMain(uint2 texel : SV_DispatchThreadID)
{
    float across = WindowSize / Size;
    int2 first = int2(round(Pass.WindowMin / across));
    int2 square = first + ((int2(texel) - first) & (Size - 1));
    float2 place = (square + 0.5) * across;

    float2 push = 0;
    float2 before = place - Pass.WindowMinBefore;
    if (all(before > 0) && all(before < WindowSize))
    {
        push = Textures[Pass.Before].Load(int3(texel, 0)).rg;
        float strength = length(push);
        push *= strength > 1e-3 ? max(strength - Rise * Pass.Seconds, 0) / strength : 0;
    }

    // Pressed away from the middle of what touches them and along its way; the strongest touch counts.
    for (uint index = 0; index < Pass.Count; index++)
    {
        float4 ball = Buffers[Pass.Touches].Load<float4>(index * 32);
        float3 velocity = Buffers[Pass.Touches].Load<float3>(index * 32 + 16);
        float2 gap = place - ball.xz;
        float reach = max(ball.w * Reach, across);
        float far = length(gap) / reach;
        if (far >= 1)
        {
            continue;
        }

        float2 away = gap / max(length(gap), 0.05);
        float2 along = velocity.xz / max(length(velocity.xz), 0.5);
        float2 pressed = away + 0.8 * along;
        pressed *= smoothstep(1, 0.45, far) / max(length(pressed), 1e-3);
        push = dot(pressed, pressed) > dot(push, push) ? pressed : push;
    }

    RWTextures[Pass.Output][texel] = float4(push, 0, 0);
}
