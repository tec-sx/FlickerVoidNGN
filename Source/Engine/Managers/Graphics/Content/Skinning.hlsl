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
    uint SourceAttributes;
    uint OutputAttributes;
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
    ByteAddressBuffer sourceAttributes = Buffers[Skinning.SourceAttributes];
    ByteAddressBuffer skins = Buffers[Skinning.Skin];
    ByteAddressBuffer joints = Buffers[Skinning.Joints];
    uint vertex = Skinning.FirstVertex + id.x;
    uint offset = vertex * PositionStride;
    uint attributeOffset = vertex * AttributeStride;
    float3 position = source.Load<float3>(offset);
    float3 normal = sourceAttributes.Load<float3>(attributeOffset);
    float2 uv = sourceAttributes.Load<float2>(attributeOffset + 12);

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
    RWByteAddressBuffer outputAttributes = RWBuffers[Skinning.OutputAttributes];
    output.Store<float3>(offset, position);
    outputAttributes.Store<float3>(attributeOffset, normal);
    outputAttributes.Store<float2>(attributeOffset + 12, uv);
}
