// Draws a mesh part's depth into a shadow atlas tile; vertices are pulled as in SceneSurface.hlsl, single meshes many in one
// indirect draw, the number of each its row's first instance. Solid parts have no pixel shader; CutoutMain, for those in a cutout
// material, reads the paint's coverage through the draw's record and leaves out its holes, where the
// coverage falls below the material's cutoff, so a card casts the shape of its paint. A batch's part draws every copy, an
// instance each, placed as the copy says (Instance.hlsl), its draw's world being the identity; so do a part's instanced skins,
// each posed as it is drawn (SkinnedCopy.hlsl).

#include "Draw.hlsl"
#include "Instance.hlsl"
#include "SkinnedCopy.hlsl"

struct ShadowConstants
{
    row_major float4x4 ViewProjection;
    uint Frame;
    // The number of the draw whose copies are drawn; a single mesh's is its instance's number.
    uint Draw;
    // A batch's copies, or the frame's skinned copies for a part's instanced skins, else None.
    uint Copies;
};

[[vk::push_constant]] ConstantBuffer<ShadowConstants> Shadow : register(b0, space0);

struct ShadowVertex
{
    float4 Position : SV_Position;
    float2 Uv : TEXCOORD0;
    nointerpolation uint Draw : TEXCOORD1;
};

ShadowVertex VertexMain(uint vertexId : SV_VertexID, uint instanceId : SV_InstanceID)
{
    FrameData frame = LoadFrame(Shadow.Frame);
    uint number = Shadow.Copies == None ? instanceId : Shadow.Draw;
    Draw draw = LoadDraw(frame, number);
    ByteAddressBuffer vertices = Buffers[draw.Vertices];
    uint attributeOffset = draw.Attributes + vertexId * AttributeStride;
    float4 position = float4(vertices.Load<float3>(draw.Positions + vertexId * PositionStride), 1);
    if (Shadow.Copies == None)
    {
        position = mul(position, draw.World);
    }
    else
    {
        if ((draw.Flags & FlagInstancedSkin) != 0)
        {
            SkinnedCopy skin = LoadSkinnedCopy(Buffers[Shadow.Copies], draw.FirstCopy + instanceId);
            float3 posed = position.xyz;
            float3 normal = vertices.Load<float3>(attributeOffset + AttributeNormal);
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
    output.Position = mul(position, Shadow.ViewProjection);
    output.Uv = vertices.Load<float2>(attributeOffset + AttributeUv);
    output.Draw = number;
    return output;
}

void CutoutMain(ShadowVertex input)
{
    FrameData frame = LoadFrame(Shadow.Frame);
    Draw draw = LoadDraw(frame, input.Draw);
    Material material = LoadMaterial(frame, draw.Material);
    float2 uv = input.Uv;
    uint texture = PaintTexture(draw, material, uv);
    float4 paint = Textures[texture].Sample(Samplers[draw.Sampler], uv);
    if (paint.a * draw.BaseColor.a < material.Cutoff)
    {
        discard;
    }
}
