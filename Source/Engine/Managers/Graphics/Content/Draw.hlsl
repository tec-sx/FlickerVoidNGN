// A draw's record among the frame buffer's draws (GpuDraw.cs), read by the draw's number, the layout of the two vertex streams
// draws pull from bindless buffers (positions, float3 each; attributes, a float3 normal and a float2 uv each), and the painting
// a draw shows.

#pragma once

#include "Frame.hlsl"
#include "Material.hlsl"

// MeshFlags.InstancedSkin: the draw is a part's instanced skins, its copies posed in the vertex shader (SkinnedCopy.hlsl).
static const uint FlagInstancedSkin = 32;

// A draw's record: where its mesh stands this frame and the frame before, its vertices then and now, its looks, its outline's
// color, its MeshFlags, its indices, for a batch's part its copies' smallest and largest size as two halves, the centre of
// its box with how wholly it takes that depth for the depth tone, and for a part's instanced skins its skin (the buffer, its
// influences, method and most weights packed, and where a mixed part's blends start), its first copy and where its morph moves
// start in the skin; then its attributes stream, the first of its part's vertices in the mesh's streams, which its skin's
// vertices count from, and the first of its part's indices, which a ray's hit triangle counts from.
struct Draw
{
    float4x4 World;
    float4x4 PreviousWorld;
    float4 BaseColor;
    float4 OutlineColor;
    uint Vertices;
    uint PreviousVertices;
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
    uint Attributes;
    uint FirstVertex;
    uint FirstIndex;
};

static const uint DrawSize = 240;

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
    draw.PreviousVertices = buffer.Load<uint>(offset + 164);
    draw.Texture = buffer.Load<uint>(offset + 168);
    draw.Sampler = buffer.Load<uint>(offset + 172);
    draw.Material = buffer.Load<uint>(offset + 176);
    draw.Flags = buffer.Load<uint>(offset + 180);
    draw.Indices = buffer.Load<uint>(offset + 184);
    draw.Scales = buffer.Load<uint>(offset + 188);
    draw.Center = buffer.Load<float3>(offset + 192);
    draw.Wholeness = buffer.Load<float>(offset + 204);
    uint4 skin = buffer.Load4(offset + 208);
    draw.Skin = skin.x;
    draw.SkinShape = skin.y;
    draw.BlendsOffset = skin.z;
    draw.FirstCopy = skin.w;
    draw.Morphs = buffer.Load<uint>(offset + 224);
    draw.Attributes = buffer.Load<uint>(offset + 228);
    draw.FirstVertex = buffer.Load<uint>(offset + 232);
    draw.FirstIndex = buffer.Load<uint>(offset + 236);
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
