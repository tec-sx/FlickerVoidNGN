// Works Waves.hlsl out at the places a test asks for, a thread a place, for the processor's own answers to be held against.

#include "../../../../../Source/Engine/Graphics/Content/Waves.hlsl"

ByteAddressBuffer Buffers[] : register(t0, space2);
RWByteAddressBuffer RWBuffers[] : register(u0, space2);

struct ProbeConstants
{
    uint Input;
    uint Output;
};

[[vk::push_constant]] ConstantBuffer<ProbeConstants> Pass : register(b0, space0);

[numthreads(1, 1, 1)]
void ComputeMain(uint3 id : SV_DispatchThreadID)
{
    ByteAddressBuffer input = Buffers[Pass.Input];
    Waves waves = LoadWaves(input, 0);
    // Where the water rests on x and z, the time and the share; then a river's distance, share across, speed and ripple.
    float4 rest = input.Load<float4>(256 + id.x * 32);
    float4 river = input.Load<float4>(272 + id.x * 32);
    WaveShares shares = MovingShares(waves, rest.w, 0);
    WavePoint moved = MoveWaves(waves, shares, rest.xy, rest.z);
    float ripple = RiverRipple(waves, river.w, river.x, river.y, river.z, rest.z);
    RWBuffers[Pass.Output].Store<float4>(id.x * 32, float4(moved.Offset, moved.Area));
    RWBuffers[Pass.Output].Store<float4>(id.x * 32 + 16, float4(normalize(moved.Normal), ripple));
}
