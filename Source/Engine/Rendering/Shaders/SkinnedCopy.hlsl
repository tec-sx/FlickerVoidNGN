// A copy among a part's instanced skins (Meshes/GpuSkinnedCopy.cs), 112 bytes in the frame's skinned copies: where its mesh
// stands now and stood in the frame before, each as the first three columns of the matrix's four rows, then where its joints and
// scales are in the frame's joint buffers now and in the frame before, in bytes, None for none. Its vertices are posed as they are
// drawn, by the same blend the skinning compute shader runs (SkinBlend.hlsli), from the draw's skin.

#pragma once

#include "Draw.hlsl"
#include "SkinBlend.hlsli"

static const uint SkinnedCopySize = 112;

struct SkinnedCopy
{
    float4x4 World;
    float4x4 PreviousWorld;
    uint Joints;
    uint PreviousJoints;
    uint Scales;
    uint PreviousScales;
};

// A matrix of System.Numerics rows, which multiply row vectors, from the first three columns of its four rows.
float4x4 LoadPlacement(ByteAddressBuffer buffer, uint offset)
{
    return float4x4(
        float4(buffer.Load<float3>(offset), 0),
        float4(buffer.Load<float3>(offset + 12), 0),
        float4(buffer.Load<float3>(offset + 24), 0),
        float4(buffer.Load<float3>(offset + 36), 1));
}

SkinnedCopy LoadSkinnedCopy(ByteAddressBuffer copies, uint index)
{
    uint offset = index * SkinnedCopySize;
    SkinnedCopy copy;
    copy.World = LoadPlacement(copies, offset);
    copy.PreviousWorld = LoadPlacement(copies, offset + 48);
    uint4 joints = copies.Load4(offset + 96);
    copy.Joints = joints.x;
    copy.PreviousJoints = joints.y;
    copy.Scales = joints.z;
    copy.PreviousScales = joints.w;
    return copy;
}

// The draw's skin read as the skinning compute shader reads its constants, with the copy's joints and scales.
SkinInput CopySkinInput(Draw draw, uint joints, uint scales)
{
    SkinInput input;
    input.Influences = draw.SkinShape & 0xFF;
    input.Method = (draw.SkinShape >> 8) & 0xFF;
    input.MaxWeights = draw.SkinShape >> 16;
    input.JointsOffset = joints;
    input.ScalesOffset = scales;
    return input;
}

// Poses a vertex of the draw's part by the copy's joints in this frame.
void SkinCopyVertex(FrameData frame, Draw draw, SkinnedCopy copy, uint vertex, inout float3 position, inout float3 normal)
{
    ByteAddressBuffer skins = Buffers[draw.Skin];
    SkinInput input = CopySkinInput(draw, copy.Joints, copy.Scales);
    float blend = SkinMethodBlend(skins, vertex, input.Method, draw.BlendsOffset);
    SkinVertex(Buffers[frame.Joints], skins, vertex, input, blend, position, normal);
}

// Where the vertex stood in the frame before, posed by the copy's joints then; where it stands now when the copy had none.
float3 SkinCopyPreviousPosition(FrameData frame, Draw draw, SkinnedCopy copy, uint vertex, float3 bindPosition, float3 bindNormal, float3 posed)
{
    if (copy.PreviousJoints == None || frame.PreviousJoints == None)
    {
        return posed;
    }

    ByteAddressBuffer skins = Buffers[draw.Skin];
    SkinInput input = CopySkinInput(draw, copy.PreviousJoints, copy.PreviousScales);
    float blend = SkinMethodBlend(skins, vertex, input.Method, draw.BlendsOffset);
    float3 position = bindPosition;
    float3 normal = bindNormal;
    SkinVertex(Buffers[frame.PreviousJoints], skins, vertex, input, blend, position, normal);
    return position;
}
