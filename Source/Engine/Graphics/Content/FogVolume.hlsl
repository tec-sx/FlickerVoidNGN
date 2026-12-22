// The fog volume as the passes that read it see it: its froxels, the depth of each slice and the fog in front of a point. The
// lighting and transparent passes take it in front of surfaces (Shading.hlsl), the sky takes it over the fog's whole range.

#pragma once

#include "Frame.hlsl"

// The fog volume: a grid of froxels, FogGrid.x by FogGrid.y across the render target and FogGrid.z slices deep along the view, from
// the near plane to the fog's range, each holding a float4 (FogVolumePass.cs).
static const uint3 FogGrid = uint3(160, 90, 64);

// The view depth at the boundary of a slice (0 is the near plane, FogGrid.z the range): logarithmic in a perspective view, even in
// an orthographic one.
float FogSliceDepth(FrameData frame, float slice)
{
    float near = max(frame.NearPlane, 1e-3);
    float range = max(frame.FogRange, near * 1.01);
    float along = slice / FogGrid.z;
    if (frame.LogarithmicSlices != 0)
    {
        return near * pow(range / near, along);
    }

    return lerp(near, range, along);
}

// The slice boundary a view depth lies at, the inverse of FogSliceDepth, clamped to the volume.
float FogSliceAt(FrameData frame, float depth)
{
    float near = max(frame.NearPlane, 1e-3);
    float range = max(frame.FogRange, near * 1.01);
    float along;
    if (frame.LogarithmicSlices != 0)
    {
        along = log(max(depth, near) / near) / log(range / near);
    }
    else
    {
        along = (depth - near) / (range - near);
    }

    return saturate(along) * FogGrid.z;
}

// The world position at a view depth along a pixel's ray, and the direction of the ray.
float3 FogPosition(FrameData frame, float2 pixel, float depth, out float3 direction)
{
    float3 nearPoint = WorldAtPixel(frame, pixel, 0);
    float3 farPoint = WorldAtPixel(frame, pixel, 1);
    direction = normalize(farPoint - nearPoint);
    float nearDepth = dot(float4(nearPoint, 1), frame.DepthAxis);
    float along = (depth - nearDepth) / dot(direction, frame.DepthAxis.xyz);
    return nearPoint + direction * along;
}

float4 LoadFogCell(ByteAddressBuffer volume, int3 cell)
{
    int3 clamped = clamp(cell, 0, int3(FogGrid) - 1);
    uint index = (clamped.z * FogGrid.y + clamped.y) * FogGrid.x + clamped.x;
    return volume.Load<float4>(index * 16);
}

// The volume at a place given in froxel coordinates, a froxel's centre at its index, trilinear.
float4 SampleFogCells(ByteAddressBuffer volume, float3 place)
{
    float3 base = floor(place);
    float3 fraction = place - base;
    int3 cell = int3(base);
    float4 near0 = lerp(LoadFogCell(volume, cell), LoadFogCell(volume, cell + int3(1, 0, 0)), fraction.x);
    float4 near1 = lerp(LoadFogCell(volume, cell + int3(0, 1, 0)), LoadFogCell(volume, cell + int3(1, 1, 0)), fraction.x);
    float4 far0 = lerp(LoadFogCell(volume, cell + int3(0, 0, 1)), LoadFogCell(volume, cell + int3(1, 0, 1)), fraction.x);
    float4 far1 = lerp(LoadFogCell(volume, cell + int3(0, 1, 1)), LoadFogCell(volume, cell + int3(1, 1, 1)), fraction.x);
    return lerp(lerp(near0, near1, fraction.y), lerp(far0, far1, fraction.y), fraction.z);
}

// The integrated volume at a boundary between slices (0 the near plane), where the pixel falls across the grid.
float4 FogBoundary(ByteAddressBuffer volume, float2 across, uint boundary)
{
    if (boundary == 0)
    {
        return float4(0, 0, 0, 1);
    }

    return SampleFogCells(volume, float3(across, min(boundary, FogGrid.z) - 1));
}

// The fog in front of a surface: the light it scatters toward the camera and the share of the surface's light it lets through.
float4 SampleFog(FrameData frame, float2 pixel, float depth)
{
    ByteAddressBuffer volume = Buffers[frame.FogVolume];
    float slice = FogSliceAt(frame, depth);
    float2 across = pixel / frame.TargetSize * float2(FogGrid.xy) - 0.5;
    uint lower = (uint)floor(slice);
    float4 before = FogBoundary(volume, across, lower);
    float4 after = FogBoundary(volume, across, lower + 1);
    return lerp(before, after, slice - lower);
}
