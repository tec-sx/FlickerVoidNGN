// A decal's row in the frame buffer (GpuDecal.cs), and where DecalPass.cs lists the decals that reach each light cluster: every
// cluster's range (its first place in the lists and how many it has), then the lists, each a span of MaxClusterDecals, topmost first.

#pragma once

#include "Clusters.hlsl"

struct Decal
{
    // They turn a place in the world into the decal's box, whose inside is -0.5 to 0.5 along each: across its picture, up it, and
    // toward where it shines from.
    float4 X;
    float4 Y;
    float4 Z;
    uint Material;
    float Opacity;
    uint Carrier;
    float2 Tiling;
    // Whether its picture's colours are times their alpha.
    bool Premultiplied;
};

static const uint DecalSize = 64;

static const uint PremultipliedBit = 1u << 31;

static const uint MaxClusterDecals = 32;

static const uint DecalListsOffset = ClusterCount * 8;

Decal LoadDecal(ByteAddressBuffer frame, uint decalsOffset, uint index)
{
    uint at = decalsOffset + index * DecalSize;
    Decal decal;
    decal.X = frame.Load<float4>(at);
    decal.Y = frame.Load<float4>(at + 16);
    decal.Z = frame.Load<float4>(at + 32);
    uint4 rest = frame.Load4(at + 48);
    decal.Material = rest.x & ~PremultipliedBit;
    decal.Premultiplied = (rest.x & PremultipliedBit) != 0;
    decal.Opacity = asfloat(rest.y);
    decal.Carrier = rest.z;
    decal.Tiling = float2(f16tof32(rest.w), f16tof32(rest.w >> 16));
    return decal;
}

// A place in the world as the decal's box has it.
float3 ToDecal(Decal decal, float3 position)
{
    float4 place = float4(position, 1);
    return float3(dot(place, decal.X), dot(place, decal.Y), dot(place, decal.Z));
}
