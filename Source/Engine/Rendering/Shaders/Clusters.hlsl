// The light cluster grid of LightClusters.cs, which the light cull pass (LightCull.hlsl) fills and the shading (Shading.hlsl,
// Transparent.hlsl) reads: a cluster's box in view space and the cluster holding a pixel.

#pragma once

#include "Frame.hlsl"

static const uint TilesX = 16;

static const uint TilesY = 9;

static const uint Slices = 24;

static const uint ClusterCount = TilesX * TilesY * Slices;

// Where a slice starts in view depth, as LightClusters.GetSliceStart.
float SliceStart(uint slice, float nearPlane, float farPlane, bool logarithmic)
{
    float share = (float)slice / Slices;
    if (logarithmic)
    {
        return nearPlane * pow(farPlane / nearPlane, share);
    }

    return nearPlane + (farPlane - nearPlane) * share;
}

// The cluster's box in view space with z as depth in front of the camera, as LightClusters.GetTileBounds: a perspective tile
// widens with depth, so its box spans the tile's sides at the slice's far end.
void ClusterBox(uint cluster, float nearPlane, float farPlane, float2 extent, bool logarithmic, out float3 low, out float3 high)
{
    uint tileX = cluster % TilesX;
    uint tileY = (cluster / TilesX) % TilesY;
    uint slice = cluster / (TilesX * TilesY);
    float sliceNear = SliceStart(slice, nearPlane, farPlane, logarithmic);
    float sliceFar = SliceStart(slice + 1, nearPlane, farPlane, logarithmic);
    float left = -1 + (2.0 * tileX / TilesX);
    float right = -1 + (2.0 * (tileX + 1) / TilesX);
    float top = 1 - (2.0 * tileY / TilesY);
    float bottom = 1 - (2.0 * (tileY + 1) / TilesY);
    float2 lowSide = float2(left, bottom) * extent;
    float2 highSide = float2(right, top) * extent;
    if (logarithmic)
    {
        lowSide = min(lowSide * sliceNear, lowSide * sliceFar);
        highSide = max(highSide * sliceNear, highSide * sliceFar);
    }

    low = float3(lowSide, sliceNear);
    high = float3(highSide, sliceFar);
}

uint FindCluster(FrameData frame, float2 pixel, float3 worldPosition)
{
    uint2 tile = min(uint2(pixel * float2(TilesX, TilesY) / frame.TargetSize), uint2(TilesX - 1, TilesY - 1));
    float depth = dot(float4(worldPosition, 1), frame.DepthAxis);
    if (frame.LogarithmicSlices != 0)
    {
        depth = log(max(depth, 1e-6));
    }

    float slice = clamp(floor(depth * frame.SliceScale + frame.SliceBias), 0, Slices - 1);
    return ((uint)slice * TilesY + tile.y) * TilesX + tile.x;
}

// The bindless index of the buffer holding the clusters' ranges and lights: the light cull pass's, else the frame buffer, where
// the CPU wrote them.
uint ClusterBufferIndex(FrameData frame)
{
    if (frame.ClusterBuffer != None)
    {
        return frame.ClusterBuffer;
    }

    return frame.Buffer;
}
