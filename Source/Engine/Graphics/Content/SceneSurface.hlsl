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
#include "Paint.hlsl"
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

// A draw's surface at a pixel before any light: its color and coverage, its normal tilted by a painting's relief, how thick its
// paint stands (1 where the impasto hides the canvas), and how much of the sun and of the light around its own relief keeps off it.
// A normal that is its mass's rather than its card's, as a leaf's is its crown's, is kept on the card's back. The uv is the mesh's
// where the view met the paint, which goes down into a relief that has depth, with its change over the screen; the height there is a
// share of the relief's (a half without one), and the reach how many metres the view went on past the surface to it.
struct Surface
{
    float4 Albedo;
    float3 Normal;
    float Height;
    float Reach;
    float Impasto;
    float Shade;
    float Hollow;
    bool KeepsNormal;
    float2 Uv;
    float2 UvX;
    float2 UvY;
};

Surface ReadSurface(VertexOutput input, Draw draw, Material material)
{
    Lie lie = (Lie)0;
    lie.Uv = input.Uv;
    float scale = 1;
    if (material.Texture == None)
    {
        // The part's own picture, which has no relief.
        material.Texture = draw.Texture;
        material.Relief = None;
    }
    else
    {
        scale = material.TextureScale;
        lie.Uv *= scale;
    }

    lie.UvX = ddx(lie.Uv);
    lie.UvY = ddy(lie.Uv);
    float3 positionX = ddx(input.WorldPosition);
    float3 positionY = ddy(input.WorldPosition);
    Surface surface = (Surface)0;
    surface.Normal = normalize(input.Normal);
    if (material.Relief != None)
    {
        FindAlong(lie, positionX, positionY, surface.Normal);
    }

    FrameData frame = LoadFrame(Scene.Frame);
    float3 toCamera = ToCamera(frame, input.WorldPosition);
    Paint paint = ReadPaint(frame, material, Samplers[draw.Sampler], lie, toCamera, surface.Normal, false);
    surface.Albedo = paint.Color * draw.BaseColor;
    surface.Albedo.rgb *= material.Tint;
    if (material.Relief != None && material.ReliefDepth > 0)
    {
        surface.Normal = normalize(surface.Normal - paint.Rise);
    }

    surface.Height = paint.Height;
    surface.Reach = paint.Reach;
    surface.Impasto = paint.Impasto;
    surface.Shade = paint.Shade;
    surface.Hollow = paint.Hollow;
    surface.Uv = input.Uv + paint.Slid / max(scale, 0.001);
    surface.UvX = ddx(input.Uv);
    surface.UvY = ddy(input.Uv);
    return surface;
}

// Another picture of the surface's, repeated by the scale over the mesh's uv, where the view met its paint.
float4 ReadBeside(Texture2D picture, SamplerState sampler, Surface surface, float scale)
{
#ifdef LAID
    return picture.SampleGrad(sampler, surface.Uv * scale, surface.UvX * scale, surface.UvY * scale);
#else
    return picture.Sample(sampler, surface.Uv * scale);
#endif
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
