// Sorts the frame's lights (LightCullPass.cs) or its decals (DecalPass.cs) into the light clusters: one group per cluster tests
// them against its box, one per thread, and lists the hits in their order, the lights as LightClusters does on the CPU. The output
// holds each cluster's range (offset, count) and then each cluster's list in a span of the most it holds; a cluster reached by more
// keeps the first.

#include "Clusters.hlsl"
#include "Decal.hlsl"
#include "Light.hlsl"

RWByteAddressBuffer RWBuffers[] : register(u0, space2);

struct LightCullConstants
{
    uint Frame;
    uint Output;
    uint Count;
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

static const uint ListsOffset = ClusterCount * 8;

groupshared uint Hits[GroupSize];

groupshared uint Listed;

// A place (w of 1) or a way (w of 0) in the world as the view has it, z the depth in front of the camera.
float3 ToView(float4 place)
{
    return float3(dot(place, Cull.ViewX), dot(place, Cull.ViewY), -dot(place, Cull.ViewZ));
}

// Whether a light's sphere reaches the box, as LightClusters.AddReachedClusters: none past the near and far planes, else the
// box's point nearest its centre within its range.
bool LightReaches(float4 sphere, float3 low, float3 high)
{
    float3 center = ToView(float4(sphere.xyz, 1));
    float radius = sphere.w;
    if (center.z + radius < Cull.Near || center.z - radius > Cull.Far)
    {
        return false;
    }

    float3 offset = clamp(center, low, high) - center;
    return dot(offset, offset) <= radius * radius;
}

// Whether a decal's box reaches the cluster's: no gap between them along the axes of either. Boxes that pass each other corner to
// corner are taken too, which only lists a decal the pixels then find themselves outside of.
bool DecalReaches(Decal decal, float3 low, float3 high)
{
    // A row is the box's axis over its size, so over its own square it is the box's side.
    float3 sideX = decal.X.xyz / dot(decal.X.xyz, decal.X.xyz);
    float3 sideY = decal.Y.xyz / dot(decal.Y.xyz, decal.Y.xyz);
    float3 sideZ = decal.Z.xyz / dot(decal.Z.xyz, decal.Z.xyz);
    float3 center = -(decal.X.w * sideX + decal.Y.w * sideY + decal.Z.w * sideZ);
    float3 middle = (low + high) * 0.5;
    float3 room = (high - low) * 0.5;
    float3 apart = ToView(float4(center, 1)) - middle;
    float3 reach = 0.5 * (abs(ToView(float4(sideX, 0))) + abs(ToView(float4(sideY, 0))) + abs(ToView(float4(sideZ, 0))));
    if (any(abs(apart) > room + reach))
    {
        return false;
    }

    float3 rowX = ToView(float4(decal.X.xyz, 0));
    float3 rowY = ToView(float4(decal.Y.xyz, 0));
    float3 rowZ = ToView(float4(decal.Z.xyz, 0));
    float3 gap = abs(float3(dot(rowX, apart), dot(rowY, apart), dot(rowZ, apart)));
    return all(gap <= 0.5 + float3(dot(abs(rowX), room), dot(abs(rowY), room), dot(abs(rowZ), room)));
}

// Lists what reaches the group's cluster, up to the most it holds.
void List(uint cluster, uint thread, uint most, bool decals)
{
    float3 low;
    float3 high;
    ClusterBox(cluster, Cull.Near, Cull.Far, Cull.Extent, Cull.Logarithmic != 0, low, high);
    if (thread == 0)
    {
        Listed = 0;
    }

    ByteAddressBuffer buffer = Buffers[Cull.Frame];
    uint decalsOffset = LoadFrame(Cull.Frame).DecalsOffset;
    RWByteAddressBuffer output = RWBuffers[Cull.Output];
    uint start = cluster * most;
    for (uint first = 0; first < Cull.Count; first += GroupSize)
    {
        uint number = first + thread;
        bool hit = false;
        if (number < Cull.Count)
        {
            if (decals)
            {
                hit = DecalReaches(LoadDecal(buffer, decalsOffset, number), low, high);
            }
            else
            {
                hit = LightReaches(buffer.Load<float4>(FrameDataSize + number * LightSize), low, high);
            }
        }

        Hits[thread] = hit ? 1 : 0;
        GroupMemoryBarrierWithGroupSync();

        // The hits of the threads before this one come before its own, so they stay in order.
        uint before = 0;
        for (uint other = 0; other < thread; other++)
        {
            before += Hits[other];
        }

        uint at = Listed + before;
        if (hit && at < most)
        {
            output.Store(ListsOffset + (start + at) * 4, number);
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
        output.Store2(cluster * 8, uint2(start, min(Listed, most)));
    }
}

[numthreads(GroupSize, 1, 1)]
void ComputeMain(uint3 group : SV_GroupID, uint thread : SV_GroupIndex)
{
    List(group.x, thread, MaxClusterLights, false);
}

[numthreads(GroupSize, 1, 1)]
void DecalMain(uint3 group : SV_GroupID, uint thread : SV_GroupIndex)
{
    List(group.x, thread, MaxClusterDecals, true);
}
