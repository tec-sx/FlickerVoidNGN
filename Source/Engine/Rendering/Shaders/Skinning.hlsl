// Poses a skinned mesh part: each thread takes one bind-pose vertex (float3 position, float3 normal, float2 uv) and its skin,
// moves it by the part's morphs as the pose weighs them, blends the transforms of its joints from the frame's joint buffer
// (SkinBlend.hlsli), and writes the posed vertex, which every later pass draws like a rigid one.

#include "SkinBlend.hlsli"

ByteAddressBuffer Buffers[] : register(t0, space2);
RWByteAddressBuffer RWBuffers[] : register(u0, space2);

struct SkinningConstants
{
    uint Source;
    uint Skin;
    uint Joints;
    uint JointsOffset;
    uint ScalesOffset;
    uint Output;
    uint VertexCount;
    uint Influences;
    uint MaxWeights;
    uint Method;
    uint BlendsOffset;
    uint MorphsOffset;
    uint MorphWeightsOffset;
};

[[vk::push_constant]] ConstantBuffer<SkinningConstants> Skinning : register(b0, space0);

static const uint VertexStride = 32;

[numthreads(64, 1, 1)]
void ComputeMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Skinning.VertexCount)
    {
        return;
    }

    ByteAddressBuffer source = Buffers[Skinning.Source];
    ByteAddressBuffer skins = Buffers[Skinning.Skin];
    ByteAddressBuffer joints = Buffers[Skinning.Joints];
    uint offset = id.x * VertexStride;
    float3 position = source.Load<float3>(offset);
    float3 normal = source.Load<float3>(offset + 12);
    float2 uv = source.Load<float2>(offset + 24);

    SkinMorph(skins, joints, id.x, Skinning.MorphsOffset, Skinning.MorphWeightsOffset, position, normal);
    float blend = SkinMethodBlend(skins, id.x, Skinning.Method, Skinning.BlendsOffset);

    SkinInput input;
    input.Influences = Skinning.Influences;
    input.MaxWeights = Skinning.MaxWeights;
    input.Method = Skinning.Method;
    input.JointsOffset = Skinning.JointsOffset;
    input.ScalesOffset = Skinning.ScalesOffset;
    SkinVertex(joints, skins, id.x, input, blend, position, normal);

    RWByteAddressBuffer output = RWBuffers[Skinning.Output];
    output.Store<float3>(offset, position);
    output.Store<float3>(offset + 12, normal);
    output.Store<float2>(offset + 24, uv);
}
