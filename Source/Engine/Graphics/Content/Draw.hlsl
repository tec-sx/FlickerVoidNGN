// A draw's record among the frame buffer's draws (GpuDraw.cs), read by the draw's number, the layout of the two vertex streams
// draws pull from the buffers meshes share (positions, float3 each; attributes, a float3 normal and a float2 uv each), and the
// painting a draw shows.

#pragma once

#include "Frame.hlsl"
#include "Material.hlsl"

// MeshFlags.InstancedSkin: the draw is a part's instanced skins, its copies posed in the vertex shader (SkinnedCopy.hlsl).
static const uint FlagInstancedSkin = 32;

// MeshFlags.MetricUv: the mesh's uv counts metres along its surface.
static const uint FlagMetricUv = 16;

// A draw's record: where its mesh stands this frame and the frame before, its looks, its outline's color, the buffer its vertices
// lie in and the bytes its positions, those of the frame before and its attributes start at, its MeshFlags, the buffer of its
// indices, for a batch's part its copies' smallest and largest size as two halves, the centre of its box with how wholly it takes
// that depth for the depth tone, and for a part's instanced skins its skin beside its vertices (where it starts, its influences,
// method and most weights packed, and where a mixed part's blends start), its first copy and where its morph moves start; then the
// first of its part's vertices in the mesh, which its skin's vertices count from, and the first of its part's indices in their
// buffer, which a ray's hit triangle counts from; and how a batch's copies sway (SwayProfile.cs), with where each vertex's share of
// it starts beside the vertices (VertexSway.cs), 0 for a mesh without.
struct SwayProfile
{
    float Bend;
    float Branch;
    float Flutter;
    float Touch;
    float Height;
    float FadeTo;
    float Facing;
    uint Vertices;
};

struct Draw
{
    float4x4 World;
    float4x4 PreviousWorld;
    float4 BaseColor;
    float4 OutlineColor;
    uint Vertices;
    uint Positions;
    uint PreviousPositions;
    uint Attributes;
    uint Texture;
    uint Sampler;
    uint Material;
    uint Flags;
    uint Indices;
    uint Scales;
    float3 Center;
    float Wholeness;
    uint Skin;
    uint SkinShape;
    uint BlendsOffset;
    uint FirstCopy;
    uint Morphs;
    uint FirstVertex;
    uint FirstIndex;
    SwayProfile Sway;
    // What takes the mesh along (MeshInstances.Carrier): only decals of the same lie on it; None for what takes no decals.
    uint Carrier;
    // The coat with paint on it, by its place among the frame's (Coat.hlsl), None for none.
    uint Coat;
};

static const uint DrawSize = 272;

static const uint PositionStride = 12;

static const uint AttributeStride = 20;

static const uint AttributeNormal = 0;

static const uint AttributeUv = 12;

// The draw's record; its matrices are the rows of System.Numerics matrices, which multiply row vectors.
Draw LoadDraw(FrameData frame, uint index)
{
    ByteAddressBuffer buffer = Buffers[frame.Buffer];
    uint offset = frame.DrawsOffset + index * DrawSize;
    Draw draw;
    draw.World = float4x4(buffer.Load<float4>(offset), buffer.Load<float4>(offset + 16), buffer.Load<float4>(offset + 32), buffer.Load<float4>(offset + 48));
    draw.PreviousWorld = float4x4(buffer.Load<float4>(offset + 64), buffer.Load<float4>(offset + 80), buffer.Load<float4>(offset + 96), buffer.Load<float4>(offset + 112));
    draw.BaseColor = buffer.Load<float4>(offset + 128);
    draw.OutlineColor = buffer.Load<float4>(offset + 144);
    draw.Vertices = buffer.Load<uint>(offset + 160);
    draw.Positions = buffer.Load<uint>(offset + 164);
    draw.PreviousPositions = buffer.Load<uint>(offset + 168);
    draw.Attributes = buffer.Load<uint>(offset + 172);
    draw.Texture = buffer.Load<uint>(offset + 176);
    draw.Sampler = frame.MaterialSampler;
    draw.Material = buffer.Load<uint>(offset + 180);
    draw.Flags = buffer.Load<uint>(offset + 184);
    draw.Indices = buffer.Load<uint>(offset + 188);
    draw.Scales = buffer.Load<uint>(offset + 192);
    draw.Center = buffer.Load<float3>(offset + 196);
    draw.Wholeness = buffer.Load<float>(offset + 208);
    uint4 skin = buffer.Load4(offset + 212);
    draw.Skin = skin.x;
    draw.SkinShape = skin.y;
    draw.BlendsOffset = skin.z;
    draw.FirstCopy = skin.w;
    draw.Morphs = buffer.Load<uint>(offset + 228);
    draw.FirstVertex = buffer.Load<uint>(offset + 232);
    draw.FirstIndex = buffer.Load<uint>(offset + 236);
    uint4 sway = buffer.Load4(offset + 240);
    draw.Sway.Bend = f16tof32(sway.x);
    draw.Sway.Branch = f16tof32(sway.x >> 16);
    draw.Sway.Flutter = f16tof32(sway.y);
    draw.Sway.Touch = f16tof32(sway.y >> 16);
    draw.Sway.Height = f16tof32(sway.z);
    draw.Sway.FadeTo = f16tof32(sway.z >> 16);
    draw.Sway.Facing = f16tof32(sway.w);
    draw.Sway.Vertices = buffer.Load<uint>(offset + 256);
    draw.Carrier = buffer.Load<uint>(offset + 260);
    draw.Coat = buffer.Load<uint>(offset + 264);
    return draw;
}

// The texture the draw is painted with, its material's in place of its own, and the uv to read it at, repeated by the
// material's scale.
uint PaintTexture(Draw draw, Material material, inout float2 uv)
{
    if (material.Texture != None)
    {
        uv *= material.TextureScale;
        return material.Texture;
    }

    return draw.Texture;
}
