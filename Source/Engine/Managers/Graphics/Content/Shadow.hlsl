// Draws a mesh part's depth into a shadow atlas tile; vertices are pulled from the two bindless streams as in Scene.hlsl. CutoutMain,
// for parts in a cutout material, reads the paint's coverage through the draw's record and leaves out its holes, where the
// coverage falls below the material's cutoff, so a card casts the shape of its paint. A batch's part draws every copy, an
// instance each, placed as the copy says (Instance.hlsl), its draw's world being the identity; so do a part's instanced skins,
// each posed as it is drawn (SkinnedCopy.hlsl).

#include "Draw.hlsl"
#include "Instance.hlsl"
#include "SkinnedCopy.hlsl"

struct ShadowConstants
{
    row_major float4x4 WorldViewProjection;
    uint Vertices;
    uint Frame;
    uint Draw;
    // A batch's copies, or the frame's skinned copies for a part's instanced skins, else None.
    uint Copies;
    uint Attributes;
};

[[vk::push_constant]] ConstantBuffer<ShadowConstants> Shadow : register(b0, space0);

struct ShadowVertex
{
    float4 Position : SV_Position;
    float2 Uv : TEXCOORD0;
};

ShadowVertex VertexMain(uint vertexId : SV_VertexID, uint instanceId : SV_InstanceID)
{
    ByteAddressBuffer positions = Buffers[Shadow.Vertices];
    ByteAddressBuffer attributes = Buffers[Shadow.Attributes];
    uint attributeOffset = vertexId * AttributeStride;
    float4 position = float4(positions.Load<float3>(vertexId * PositionStride), 1);
    if (Shadow.Copies != None)
    {
        FrameData frame = LoadFrame(Shadow.Frame);
        Draw draw = LoadDraw(frame, Shadow.Draw);
        if ((draw.Flags & FlagInstancedSkin) != 0)
        {
            SkinnedCopy skin = LoadSkinnedCopy(Buffers[Shadow.Copies], draw.FirstCopy + instanceId);
            float3 posed = position.xyz;
            float3 normal = attributes.Load<float3>(attributeOffset + AttributeNormal);
            SkinCopyVertex(frame, draw, skin, vertexId - draw.FirstVertex, posed, normal);
            position = mul(float4(posed, 1), skin.World);
        }
        else
        {
            Instance copy = LoadInstance(Buffers[Shadow.Copies], instanceId);
            float size = InstanceScale(copy, draw.Scales);
            float4x4 placement = InstanceWorld(copy, size);
            position = mul(position, placement);
        }
    }

    ShadowVertex output;
    output.Position = mul(position, Shadow.WorldViewProjection);
    output.Uv = attributes.Load<float2>(attributeOffset + AttributeUv);
    return output;
}

void PixelMain()
{
}

void CutoutMain(ShadowVertex input)
{
    FrameData frame = LoadFrame(Shadow.Frame);
    Draw draw = LoadDraw(frame, Shadow.Draw);
    Material material = LoadMaterial(draw.Material);
    float2 uv = input.Uv;
    uint texture = PaintTexture(draw, material, uv);
    float4 paint = Textures[texture].Sample(Samplers[draw.Sampler], uv);
    if (paint.a * draw.BaseColor.a < material.Cutoff)
    {
        discard;
    }
}
