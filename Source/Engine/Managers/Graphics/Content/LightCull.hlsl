// Sorts the frame's lights into the light clusters (LightCullPass.cs): one group per cluster tests the lights against its box, a
// light per thread, and lists the hits in the order of the lights, as LightClusters does on the CPU. The output holds each
// cluster's range (offset, count) and then each cluster's lights in a span of MaxClusterLights.

#include "Clusters.hlsl"
#include "Light.hlsl"

RWByteAddressBuffer RWBuffers[] : register(u0, space2);

struct LightCullConstants
{
    uint Frame;
    uint Output;
    uint LightCount;
    uint Logarithmic;
    float Near;
    float Far;
    float2 Extent;
    float4 ViewX;
    float4 ViewY;
    float4 ViewZ;
};

[[vk::push_constant]] ConstantBuffer<LightCullConstants> Cull : register(b0, space0);

static const uint GroupSize = 64;

static const uint MaxClusterLights = 128;

static const uint IndicesOffset = ClusterCount * 8;

groupshared uint Hits[GroupSize];

groupshared uint Listed;

// Whether a light's sphere reaches the box, as LightClusters.AddReachedClusters: none past the near and far planes, else the
// box's point nearest its centre within its range.
bool Reaches(float4 sphere, float3 low, float3 high)
{
    float4 position = float4(sphere.xyz, 1);
    float3 center = float3(dot(position, Cull.ViewX), dot(position, Cull.ViewY), -dot(position, Cull.ViewZ));
    float radius = sphere.w;
    if (center.z + radius < Cull.Near || center.z - radius > Cull.Far)
    {
        return false;
    }

    float3 offset = clamp(center, low, high) - center;
    return dot(offset, offset) <= radius * radius;
}

[numthreads(GroupSize, 1, 1)]
void ComputeMain(uint3 group : SV_GroupID, uint thread : SV_GroupIndex)
{
    uint cluster = group.x;
    float3 low;
    float3 high;
    ClusterBox(cluster, Cull.Near, Cull.Far, Cull.Extent, Cull.Logarithmic != 0, low, high);
    if (thread == 0)
    {
        Listed = 0;
    }

    ByteAddressBuffer frame = Buffers[Cull.Frame];
    RWByteAddressBuffer output = RWBuffers[Cull.Output];
    uint start = cluster * MaxClusterLights;
    for (uint first = 0; first < Cull.LightCount; first += GroupSize)
    {
        uint light = first + thread;
        bool hit = false;
        if (light < Cull.LightCount)
        {
            float4 sphere = frame.Load<float4>(FrameDataSize + light * LightSize);
            hit = Reaches(sphere, low, high);
        }

        Hits[thread] = hit ? 1 : 0;
        GroupMemoryBarrierWithGroupSync();

        // The hits of the threads before this one come before its own, so the lights stay in order.
        uint before = 0;
        for (uint other = 0; other < thread; other++)
        {
            before += Hits[other];
        }

        uint at = Listed + before;
        if (hit && at < MaxClusterLights)
        {
            output.Store(IndicesOffset + (start + at) * 4, light);
        }

        GroupMemoryBarrierWithGroupSync();
        if (thread == GroupSize - 1)
        {
            Listed = at + Hits[thread];
        }

        GroupMemoryBarrierWithGroupSync();
    }

    if (thread == 0)
    {
        output.Store2(cluster * 8, uint2(start, min(Listed, MaxClusterLights)));
    }
}
