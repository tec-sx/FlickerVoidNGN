// Draws a mesh part whose vertices (float3 position, float3 normal, float2 uv) are pulled from a bindless buffer, as its record
// among the frame buffer's draws says. Single meshes are drawn many in one indirect draw (DrawRuns.cs), the number of each its
// row's first instance. A batch's part draws an instance a copy, placed as the copy says
// (Instance.hlsl): the instance's number reads the copy's own through the list of those the view sees, when there is one. A
// part's instanced skins draw an instance a copy too, placed and posed as the copy says (SkinnedCopy.hlsl), now and before. The geometry pass leaves its surface in the G-buffer (GBuffer.cs)
// for Lighting.hlsl: its base color times its texture and its material's tint, its normal tilted by a painting's relief, its
// material, its object's depth and its motion, without the jitter. While the camera looks into an indoor volume (the cutaway),
// whatever stands in front of its box is cut away. The outline pass draws outlined meshes' silhouettes in their outline's color
// at the output's size, without the jitter. Neither draws a cutout card's holes, where its paint covers less than its
// material's cutoff.
// The frame buffer holds FrameData (Frame.hlsl), then the lights, the shadows, each cluster's range of light indices, the
// indices, the indoor volumes and the draws (Draw.hlsl).

#pragma once

#include "Draw.hlsl"
#include "GBuffer.hlsl"
#include "Instance.hlsl"
#include "SkinnedCopy.hlsl"
#include "Sway.hlsl"

struct SceneConstants
{
    uint Frame;
    // The number of the draw whose copies are drawn; a single mesh's is its instance's number.
    uint Draw;
    // A batch's copies, or the frame's skinned copies for a part's instanced skins, and the list of those the view sees; None for
    // a single mesh, and for the list when every copy draws.
    uint Copies;
    uint Visible;
};

[[vk::push_constant]] ConstantBuffer<SceneConstants> Scene : register(b0, space0);

struct VertexOutput
{
    float4 Position : SV_Position;
    float3 WorldPosition : POSITION;
    float3 Normal : NORMAL;
    float2 Uv : TEXCOORD0;
    // Where the vertex stood in the frame before, as the view then saw it.
    float4 PreviousClip : TEXCOORD1;
    // The centre of the box round what is drawn, the draw's or its copy's, for the depth tone.
    nointerpolation float3 Center : TEXCOORD2;
    // The draw's number, by which the pixel finds its record.
    nointerpolation uint Draw : TEXCOORD3;
    // For a mesh that sways, the vertex's shade and its branch's place in the swing (VertexSway.cs); else 1 and 0.
    float2 Plant : TEXCOORD4;
};

// Where a batch's copy, by its instance's number, places its model, and where the copy's box centre then stands.
float4x4 CopyWorld(Draw draw, uint instanceId, inout float3 center, out Instance copy)
{
    uint index = instanceId;
    if (Scene.Visible != None)
    {
        index = Buffers[Scene.Visible].Load<uint>(instanceId * 4);
    }

    copy = LoadInstance(Buffers[Scene.Copies], index);
    float size = InstanceScale(copy, draw.Scales);
    float4x4 world = InstanceWorld(copy, size);
    center = mul(float4(center, 1), world).xyz;
    return world;
}

// Where the frame's view, jittered for an upscaler, puts the vertex; `sways` moves a batch's copies as its profile says.
VertexOutput Project(FrameData frame, uint vertexId, uint instanceId, bool sways)
{
    uint number = Scene.Copies == None ? instanceId : Scene.Draw;
    Draw draw = LoadDraw(frame, number);
    float4x4 placement = draw.World;
    float4x4 previousPlacement = draw.PreviousWorld;
    float3 center = draw.Center;
    bool skinned = (draw.Flags & FlagInstancedSkin) != 0;
    SkinnedCopy copy = (SkinnedCopy)0;
    Instance instance = (Instance)0;
    if (skinned)
    {
        copy = LoadSkinnedCopy(Buffers[Scene.Copies], draw.FirstCopy + instanceId);
        placement = copy.World;
        previousPlacement = copy.PreviousWorld;
        center = mul(float4(center, 1), placement).xyz;
    }
    else if (Scene.Copies != None)
    {
        placement = CopyWorld(draw, instanceId, center, instance);
        previousPlacement = placement;
    }

    ByteAddressBuffer vertices = Buffers[draw.Vertices];
    uint offset = vertexId * PositionStride;
    uint attributeOffset = draw.Attributes + vertexId * AttributeStride;
    float3 position = vertices.Load<float3>(draw.Positions + offset);
    float3 normal = vertices.Load<float3>(attributeOffset + AttributeNormal);
    float3 previousPosition;
    if (skinned)
    {
        float3 bindPosition = position;
        float3 bindNormal = normal;
        uint skinVertex = vertexId - draw.FirstVertex;
        SkinCopyVertex(frame, draw, copy, skinVertex, position, normal);
        previousPosition = SkinCopyPreviousPosition(frame, draw, copy, skinVertex, bindPosition, bindNormal, position);
    }
    else
    {
        previousPosition = vertices.Load<float3>(draw.PreviousPositions + offset);
    }

    float4 world = mul(float4(position, 1), placement);

    // The cofactor matrix keeps normals at right angles to surfaces under non-uniform scale; mirroring flips its sign.
    float3x3 basis = (float3x3)placement;
    float3x3 cofactor = float3x3(cross(basis[1], basis[2]), cross(basis[2], basis[0]), cross(basis[0], basis[1]));
    float mirror = sign(dot(basis[0], cofactor[0]));

    VertexOutput output;
    output.Normal = mul(normal, cofactor) * mirror;
    output.Uv = vertices.Load<float2>(attributeOffset + AttributeUv);
    output.Plant = float2(1, 0);
    float4 previousWorld = mul(float4(previousPosition, 1), previousPlacement);
    if (sways && draw.Sway.Height > 0)
    {
        float4 weights = float4(0, 0, 0, 1);
        if (draw.Sway.Vertices != 0)
        {
            uint packed = vertices.Load<uint>(draw.Sway.Vertices + vertexId * 4);
            weights = float4(packed & 0xFF, (packed >> 8) & 0xFF, (packed >> 16) & 0xFF, packed >> 24) / 255;
        }

        SwayedVertex swayed = SwayVertex(frame, draw.Sway, world.xyz, output.Normal, output.Uv, instance, InstanceScale(instance, draw.Scales), weights);
        world.xyz = swayed.Position;
        previousWorld.xyz = swayed.Previous;
        output.Normal = swayed.Normal;
        output.Plant = weights.ag;
    }

    output.Position = mul(world, frame.ViewProjection);
    output.WorldPosition = world.xyz;
    output.PreviousClip = mul(previousWorld, frame.PreviousViewProjection);
    output.Center = center;
    output.Draw = number;
    return output;
}

VertexOutput VertexMain(uint vertexId : SV_VertexID, uint instanceId : SV_InstanceID)
{
    FrameData frame = LoadFrame(Scene.Frame);
    return Project(frame, vertexId, instanceId, false);
}

// The masters' that sway.
VertexOutput SwayVertexMain(uint vertexId : SV_VertexID, uint instanceId : SV_InstanceID)
{
    FrameData frame = LoadFrame(Scene.Frame);
    return Project(frame, vertexId, instanceId, true);
}

// For passes drawing at the output's size, such as the outlines' silhouettes: where the view puts the vertex without the jitter.
VertexOutput SilhouetteVertexMain(uint vertexId : SV_VertexID, uint instanceId : SV_InstanceID)
{
    FrameData frame = LoadFrame(Scene.Frame);
    VertexOutput output = Project(frame, vertexId, instanceId, false);
    output.Position = Unjitter(frame, output.Position);
    return output;
}

// Whether a point stands between the camera and the cutaway's room: outside it, with the room behind it along the view. The point
// is told as the room's box is.
bool IsBeforeRoom(FrameData frame, float3 position, float3 away)
{
    if (IsInBox(position, frame.CutMin, frame.CutMax))
    {
        return false;
    }

    away = select(abs(away) < 1e-6, 1e-6, away);
    float3 toMin = (frame.CutMin - IndoorMargin - position) / away;
    float3 toMax = (frame.CutMax + IndoorMargin - position) / away;
    float3 nearSides = min(toMin, toMax);
    float3 farSides = max(toMin, toMax);
    float enter = max(max(nearSides.x, nearSides.y), max(nearSides.z, 0));
    float leave = min(farSides.x, min(farSides.y, farSides.z));
    return enter <= leave;
}

// How much paint covers the draw where the pixel falls: its painting's alpha times its base color's.
float Coverage(VertexOutput input, Draw draw, Material material)
{
    float2 uv = input.Uv;
    uint texture = PaintTexture(draw, material, uv);
    float4 paint = Textures[texture].Sample(Samplers[draw.Sampler], uv);
    return paint.a * draw.BaseColor.a;
}

// The outline pass draws outlined meshes' silhouettes in their outline's color, but for a cutout card's holes.
float4 OutlineMain(VertexOutput input) : SV_Target
{
    FrameData frame = LoadFrame(Scene.Frame);
    Draw draw = LoadDraw(frame, input.Draw);
    Material material = LoadMaterial(frame, draw.Material);
    if (Coverage(input, draw, material) < material.Cutoff)
    {
        discard;
    }

    return float4(draw.OutlineColor.rgb, 1);
}

// Tilts the normal by the slope of a painting's relief, so its impasto catches the light without tangents: the relief's
// slope across the uvs, turned into the screen's by the uvs' derivatives, bends the normal by Mikkelsen's surface gradient
// over the position's derivatives. The derivatives come from the caller, outside the branch that reads the relief. Gives how
// high the paint stands there too.
float RaiseRelief(Material material, SamplerState sampler, float2 uv, float2 uvX, float2 uvY, float3 positionX, float3 positionY, inout float3 normal)
{
    Texture2D relief = Textures[material.Relief];
    float width;
    float height;
    relief.GetDimensions(width, height);
    float2 size = float2(width, height);
    float2 texelsX = uvX * size;
    float2 texelsY = uvY * size;
    float level = max(0.5 * log2(max(dot(texelsX, texelsX), dot(texelsY, texelsY))), 0);
    float2 step = exp2(level) / size;
    float left = relief.SampleLevel(sampler, uv - float2(step.x, 0), level).r;
    float right = relief.SampleLevel(sampler, uv + float2(step.x, 0), level).r;
    float up = relief.SampleLevel(sampler, uv - float2(0, step.y), level).r;
    float down = relief.SampleLevel(sampler, uv + float2(0, step.y), level).r;
    float centre = relief.SampleLevel(sampler, uv, level).r;
    float2 slope = float2(right - left, down - up) / (2 * step) * material.ReliefDepth;
    float heightX = dot(slope, uvX);
    float heightY = dot(slope, uvY);
    float3 acrossY = cross(positionY, normal);
    float3 acrossX = cross(normal, positionX);
    float determinant = dot(positionX, acrossY);
    float3 gradient = sign(determinant) * (heightX * acrossY + heightY * acrossX);
    if (material.ReliefDepth > 0)
    {
        normal = normalize(abs(determinant) * normal - gradient);
    }

    return centre;
}

// The colour of the palette's row at the paint's brightness, read the way it looks (sRGB), the darkest at the row's start; the two
// nearest texels are blended, as the palette is uncompressed.
float3 PaletteColor(Material material, float3 paint)
{
    Texture2D palette = Textures[material.Palette];
    float width;
    float height;
    palette.GetDimensions(width, height);
    float brightness = pow(saturate(dot(paint, float3(0.2126, 0.7152, 0.0722))), 1 / 2.2);
    float along = brightness * (width - 1);
    int row = clamp(int(material.PaletteRow + 0.5), 0, int(height) - 1);
    int first = int(floor(along));
    int second = min(first + 1, int(width) - 1);
    float3 before = palette.Load(int3(first, row, 0)).rgb;
    float3 after = palette.Load(int3(second, row, 0)).rgb;
    return lerp(before, after, along - first);
}

// The relief's height (a share of the painting's impasto range) at which paint stands thick enough to hide the canvas.
static const float ImpastoCover = 0.1;

// A draw's surface at a pixel before any light: its color and coverage, its normal tilted by a painting's relief, and how thick
// its paint stands (1 where the impasto hides the canvas). A normal that is its mass's rather than its card's, as a leaf's is its
// crown's, is kept on the card's back.
struct Surface
{
    float4 Albedo;
    float3 Normal;
    float Impasto;
    bool KeepsNormal;
};

Surface ReadSurface(VertexOutput input, Draw draw, Material material)
{
    SamplerState sampler = Samplers[draw.Sampler];
    float2 uv = input.Uv;
    uint texture = PaintTexture(draw, material, uv);
    Surface surface;
    surface.Albedo = Textures[texture].Sample(sampler, uv);
    if (material.Palette != None)
    {
        surface.Albedo.rgb = PaletteColor(material, surface.Albedo.rgb);
    }

    surface.Albedo *= draw.BaseColor;
    surface.Albedo.rgb *= material.Tint;
    surface.Normal = normalize(input.Normal);
    float2 uvX = ddx(uv);
    float2 uvY = ddy(uv);
    float3 positionX = ddx(input.WorldPosition);
    float3 positionY = ddy(input.WorldPosition);
    surface.Impasto = 0;
    surface.KeepsNormal = false;
    if (material.Texture != None && material.Relief != None)
    {
        float height = RaiseRelief(material, sampler, uv, uvX, uvY, positionX, positionY, surface.Normal);
        surface.Impasto = saturate(height / ImpastoCover);
    }

    return surface;
}

// Whether the cutaway cuts the draw away at a point: what is before its room and what is over its height in its house, but for the
// meshes it keeps. The mirror in BuildingView.IsUnseen says the same for the pointer.
bool IsCut(FrameData frame, Draw draw, float3 worldPosition, float2 pixel)
{
    if (frame.Cut == 0 || (draw.Flags & FlagUncut) != 0)
    {
        return false;
    }

    float3 position = ToBox(frame.CutTurn, worldPosition);
    float over = position.y - frame.HouseTop;
    if ((frame.Cut & CutHouse) != 0 && over > 0 && IsInBox(position, frame.HouseMin, frame.HouseMax) && over >= frame.HouseSoft * Dither(frame, pixel))
    {
        return true;
    }

    return (frame.Cut & CutRoom) != 0 && IsBeforeRoom(frame, position, ToBox(frame.CutTurn, -ToCamera(frame, worldPosition)));
}
