// Draws a water surface into the scene's depth and motion and into the water's own target, which WaterShading.hlsl lights once a
// pixel: where its waves move its vertices, which way it faces at each pixel, and how much foam lies on it.

#include "GBuffer.hlsl"
#include "Water.hlsl"

[[vk::push_constant]] ConstantBuffer<WaterConstants> Pass : register(b0, space0);

static const uint PositionStride = 12;
static const uint AttributeStride = 20;

struct SurfaceVertex
{
    float4 Position : SV_Position;
    float4 PreviousClip : TEXCOORD0;
    float3 World : TEXCOORD1;
    // Where the water rests, on x and z.
    float2 Rest : TEXCOORD2;
};

// The first in WaterPass.SurfaceFormats' order: how much the ripples too small to see spread the highlights, how far the surface
// is folded, how much of it foam covers, and the surface's row and 1, below 0 where it is seen from under the water.
struct SurfaceTargets
{
    float4 Surface : SV_Target0;
    float2 Normal : SV_Target1;
    float ObjectDepth : SV_Target2;
    float2 Motion : SV_Target3;
};

SurfaceVertex VertexMain(uint vertex : SV_VertexID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    WaterBody body = LoadWaterBody(frame, Pass.Row);
    ByteAddressBuffer vertices = Buffers[body.Vertices];
    float3 place = vertices.Load<float3>(body.Positions + vertex * PositionStride);
    float3 rest = place + float3(body.Origin.x, body.Level, body.Origin.y);
    SurfaceVertex output;
    output.Position = mul(float4(rest, 1), frame.ViewProjection);
    output.PreviousClip = mul(float4(rest, 1), frame.PreviousViewProjection);
    output.World = rest;
    output.Rest = rest.xz;
    return output;
}

SurfaceTargets PixelMain(SurfaceVertex input, bool front : SV_IsFrontFace)
{
    FrameData frame = LoadFrame(Pass.Frame);
    float3 normal = float3(0, 1, 0);
    float row = Pass.Row + 1;
    SurfaceTargets output;
    output.Surface = float4(0, 0, 0, front ? row : -row);
    output.Normal = EncodeNormal(normal);
    output.ObjectDepth = dot(float4(input.World, 1), frame.DepthAxis);
    float2 previous = ClipToPixel(frame, input.PreviousClip);
    output.Motion = previous - (input.Position.xy - frame.Jitter);
    return output;
}
