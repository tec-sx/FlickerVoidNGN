// Poses a skinned mesh part: each thread takes one bind-pose vertex from the mesh's two streams (its float3 position, and its
// float3 normal and float2 uv) at the part's first vertex and on, and its skin, counted from the part's first vertex; moves it by
// the part's morphs as the pose weighs them, blends the transforms of its joints from the frame's joint buffer (SkinBlend.hlsli),
// and writes the posed vertex into the posed streams at the same place, which every later pass draws like a rigid one.

#include "SkinBlend.hlsli"

ByteAddressBuffer Buffers[] : register(t0, space2);
RWByteAddressBuffer RWBuffers[] : register(u0, space2);

struct SkinningConstants
{
    uint Source;
    uint SourcePositions;
    uint SourceAttributes;
    uint Skin;
    uint Joints;
    uint JointsOffset;
    uint ScalesOffset;
    uint Output;
    uint OutputPositions;
    uint OutputAttributes;
    uint VertexCount;
    uint Influences;
    uint MaxWeights;
    uint Method;
    uint BlendsOffset;
    uint MorphsOffset;
    uint MorphWeightsOffset;
    uint FirstVertex;
};

[[vk::push_constant]] ConstantBuffer<SkinningConstants> Skinning : register(b0, space0);

static const uint PositionStride = 12;

static const uint AttributeStride = 20;

[numthreads(64, 1, 1)]
void ComputeMain(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= Skinning.VertexCount)
    {
        return;
    }

    ByteAddressBuffer source = Buffers[Skinning.Source];
    ByteAddressBuffer joints = Buffers[Skinning.Joints];
    uint vertex = Skinning.FirstVertex + id.x;
    uint offset = vertex * PositionStride;
    uint attributeOffset = vertex * AttributeStride;
    float3 position = source.Load<float3>(Skinning.SourcePositions + offset);
    float3 normal = source.Load<float3>(Skinning.SourceAttributes + attributeOffset);
    float2 uv = source.Load<float2>(Skinning.SourceAttributes + attributeOffset + 12);

    SkinMorph(source, joints, id.x, Skinning.MorphsOffset, Skinning.MorphWeightsOffset, position, normal);
    float blend = SkinMethodBlend(source, id.x, Skinning.Method, Skinning.BlendsOffset);

    SkinInput input;
    input.Start = Skinning.Skin;
    input.Influences = Skinning.Influences;
    input.MaxWeights = Skinning.MaxWeights;
    input.Method = Skinning.Method;
    input.JointsOffset = Skinning.JointsOffset;
    input.ScalesOffset = Skinning.ScalesOffset;
    SkinVertex(joints, source, id.x, input, blend, position, normal);

    RWByteAddressBuffer output = RWBuffers[Skinning.Output];
    output.Store<float3>(Skinning.OutputPositions + offset, position);
    output.Store<float3>(Skinning.OutputAttributes + attributeOffset, normal);
    output.Store<float2>(Skinning.OutputAttributes + attributeOffset + 12, uv);
}
