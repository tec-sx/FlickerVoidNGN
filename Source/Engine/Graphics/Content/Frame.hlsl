// The bindless tables, the frame buffer's FrameData and the view and indoor volume helpers the scene renderer's shaders share,
// which include this file.
// FrameData mirrors FrameData.cs.

#pragma once

Texture2D Textures[] : register(t0, space1);
ByteAddressBuffer Buffers[] : register(t0, space2);
SamplerState Samplers[] : register(s0, space3);
RWTexture2D<float4> RWTextures[] : register(u0, space4);

struct FrameData
{
    float4x4 ViewProjection;
    float4 DepthAxis;
    float3 SunDirection;
    float Ambient;
    float2 TargetSize;
    float SliceScale;
    float SliceBias;
    uint LogarithmicSlices;
    uint LightCount;
    uint ClustersOffset;
    uint IndicesOffset;
    uint ShadowsOffset;
    uint SunShadow;
    uint ShadowAtlas;
    uint ClampSampler;
    float3 ProbeMin;
    uint Probes;
    float3 ProbeSize;
    uint3 ProbeCounts;
    // How far this frame's view, and so ViewProjection, was moved for an upscaler, in render pixels right and down; zero without
    // one. TargetSize is the render size.
    float2 Jitter;
    float3 CameraPosition;
    float NearPlane;
    float3 FogColor;
    float FogDensity;
    float FogAnisotropy;
    float FogHeight;
    float FogHeightFalloff;
    // The frame's number while an upscaler denoises it, so its noise is drawn afresh each frame as white noise, as Ray
    // Reconstruction asks; else None, and noise may hold a pattern.
    uint NoiseFrame;
    float4x4 InverseViewProjection;
    uint ScreenShadows;
    float AmbientOcclusion;
    float AmbientOcclusionRadius;
    float ContactShadowLength;
    float FocusDepth;
    float NearStart;
    float NearEnd;
    float NearAmount;
    float NearBurn;
    float FarStart;
    float FarEnd;
    float FarAmount;
    // The frame before's jitter; PreviousViewProjection is without it.
    float2 PreviousJitter;
    float3 CutMin;
    uint Cut;
    float3 CutMax;
    float CutMuted;
    uint IndoorCount;
    uint IndoorsOffset;
    // The traced shadows while the frame traces rays (ShadowRays.hlsl), the sun's in red and the lamps' after it, and the
    // traced ambient occlusion in red, else None.
    uint RayShadows;
    uint RayOcclusion;
    float4x4 PreviousViewProjection;
    uint DrawsOffset;
    // The scene's depth and the G-buffer's targets (GBuffer.cs), by their bindless indices.
    uint Depth;
    uint GBufferAlbedo;
    uint GBufferNormal;
    uint GBufferMaterial;
    uint GBufferObjectDepth;
    uint GBufferMotion;
    // The scene's top-level acceleration structure while the frame traces rays, else 0, an empty one; the table of them
    // (t0, space5) exists only on devices with ray queries.
    uint AccelerationStructure;
    float3 SunLight;
    // The frame buffer's own bindless index, which LoadFrame was given.
    uint Buffer;
    // The haze (Haze.hlsl): its colour as it looks on screen, its density, its start behind the focus, its most, and its height
    // and the falloff above it.
    float3 HazeColor;
    float HazeDensity;
    float HazeStart;
    float HazeMax;
    float HazeHeight;
    float HazeHeightFalloff;
    // The depth axis of the frame before, which reprojects the fog volume's history.
    float4 PreviousDepthAxis;
    // How far the fog is lit along the view, and the integrated fog volume's bindless index (Lighting.hlsl), None without fog.
    float FogRange;
    uint FogVolume;
    // How hard it rains, from 0 to 1 (LightingMood.Rain), which wets outdoor surfaces.
    float Rain;
    // The buffer the light cull pass wrote the clusters into (LightCullPass.cs), else None: the frame buffer holds them.
    uint ClusterBuffer;
    // The lit scene before glass was drawn over it (TransparentPass), which glass bends and blurs.
    uint Behind;
    // The world glossy surfaces reflect (LightingMood.Reflection), an equirectangular image with its mips, else None; the sampler
    // it is read with and how bright it is.
    uint Reflection;
    uint ReflectionSampler;
    float ReflectionIntensity;
    // The colour light in the sun's shadow is multiplied by, and how much of the sun's light the shadow takes away.
    float3 ShadowColor;
    float ShadowDarkness;
    // The frame's joints and those of the frame before (JointBuffers.cs), which instanced skins are posed from, None for none.
    uint Joints;
    uint PreviousJoints;
    // The buffer every material's parameters lie in (Material.hlsl), and the sampler their paintings are read with.
    uint Materials;
    uint MaterialSampler;
    // The ground's colour seen from above (RenderScene.GroundColor), linear, its alpha 0 where there is no ground, else None; and
    // where it lies: the world's x and z of its first corner, then 1 over its width and its depth.
    uint GroundColor;
    float4 GroundColorRect;
    // What the water's shaders share this frame (Water.hlsl), None without water in view.
    uint Water;
    // 1 while the view goes down into the reliefs of materials that have depth (Paint.hlsl), else 0.
    float Parallax;
    // Where the decals' rows start in the frame buffer (Decal.hlsl), and the buffer the decal pass listed them in by light cluster
    // (DecalPass.cs), None while no decal lies on anything in view.
    uint DecalsOffset;
    uint DecalClusters;
    // Where the coats' rows start in the frame buffer (Coat.hlsl).
    uint CoatsOffset;
    // The wind (Wind.cs): the way it blows over the ground, its mean speed in metres a second, how far gusts take it from that, how
    // far the air has gone and the seconds of weather, now and the frame before.
    float2 WindAlong;
    float WindSpeed;
    float WindGust;
    float WindTravel;
    float PreviousWindTravel;
    float WindTime;
    float PreviousWindTime;
    // How far leaves have turned to their autumn colour and how many have fallen.
    float LeafTurn;
    float LeafFall;
    // Where the ground was touched (Touch.hlsl), which plants bend from, None for none; the world's x and z of its first corner,
    // then 1 over its width.
    uint TouchMap;
    float4 TouchRect;
    // The point the view is about and how far what it is about reaches, 0 without one.
    float4 Focus;

    // The sine and cosine of the cutaway's turn, the height a house is cut at and the metres over it in which it thins out.
    float2 CutTurn;
    float HouseTop;
    float HouseSoft;
    float3 HouseMin;
    float3 HouseMax;
};

static const uint FrameDataSize = 800;
static const uint None = 0xFFFFFFFF;

// PCG's output hash (Jarzynski and Olano 2020, "Hash Functions for GPU Rendering").
uint Hash(uint value)
{
    uint state = value * 747796405u + 2891336453u;
    uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
    return (word >> 22u) ^ word;
}

// A number from 0 to 1 of a hash's top 24 bits, which a float holds exactly.
float HashToUnit(uint hash)
{
    return float(hash >> 8) / 16777216.0;
}

FrameData LoadFrame(uint index)
{
    ByteAddressBuffer buffer = Buffers[index];
    FrameData frame;
    // Rows of a System.Numerics matrix, which multiplies row vectors.
    frame.ViewProjection = float4x4(buffer.Load<float4>(0), buffer.Load<float4>(16), buffer.Load<float4>(32), buffer.Load<float4>(48));
    frame.DepthAxis = buffer.Load<float4>(64);
    frame.SunDirection = buffer.Load<float3>(80);
    frame.Ambient = buffer.Load<float>(92);
    frame.TargetSize = buffer.Load<float2>(96);
    frame.SliceScale = buffer.Load<float>(104);
    frame.SliceBias = buffer.Load<float>(108);
    frame.LogarithmicSlices = buffer.Load<uint>(112);
    frame.LightCount = buffer.Load<uint>(116);
    frame.ClustersOffset = buffer.Load<uint>(120);
    frame.IndicesOffset = buffer.Load<uint>(124);
    frame.ShadowsOffset = buffer.Load<uint>(128);
    frame.SunShadow = buffer.Load<uint>(132);
    frame.ShadowAtlas = buffer.Load<uint>(136);
    frame.ClampSampler = buffer.Load<uint>(140);
    frame.ProbeMin = buffer.Load<float3>(144);
    frame.Probes = buffer.Load<uint>(156);
    frame.ProbeSize = buffer.Load<float3>(160);
    frame.ProbeCounts = buffer.Load<uint3>(172);
    frame.Jitter = buffer.Load<float2>(184);
    frame.CameraPosition = buffer.Load<float3>(192);
    frame.NearPlane = buffer.Load<float>(204);
    frame.FogColor = buffer.Load<float3>(208);
    frame.FogDensity = buffer.Load<float>(220);
    frame.FogAnisotropy = buffer.Load<float>(224);
    frame.FogHeight = buffer.Load<float>(228);
    frame.FogHeightFalloff = buffer.Load<float>(232);
    frame.NoiseFrame = buffer.Load<uint>(236);
    frame.InverseViewProjection = float4x4(buffer.Load<float4>(240), buffer.Load<float4>(256), buffer.Load<float4>(272), buffer.Load<float4>(288));
    frame.ScreenShadows = buffer.Load<uint>(304);
    frame.AmbientOcclusion = buffer.Load<float>(308);
    frame.AmbientOcclusionRadius = buffer.Load<float>(312);
    frame.ContactShadowLength = buffer.Load<float>(316);
    frame.FocusDepth = buffer.Load<float>(320);
    frame.NearStart = buffer.Load<float>(324);
    frame.NearEnd = buffer.Load<float>(328);
    frame.NearAmount = buffer.Load<float>(332);
    frame.NearBurn = buffer.Load<float>(336);
    frame.FarStart = buffer.Load<float>(348);
    frame.FarEnd = buffer.Load<float>(352);
    frame.FarAmount = buffer.Load<float>(356);
    frame.PreviousJitter = buffer.Load<float2>(360);
    frame.CutMin = buffer.Load<float3>(368);
    frame.Cut = buffer.Load<uint>(380);
    frame.CutMax = buffer.Load<float3>(384);
    frame.CutMuted = buffer.Load<float>(396);
    frame.IndoorCount = buffer.Load<uint>(400);
    frame.IndoorsOffset = buffer.Load<uint>(404);
    frame.RayShadows = buffer.Load<uint>(408);
    frame.RayOcclusion = buffer.Load<uint>(412);
    frame.PreviousViewProjection = float4x4(buffer.Load<float4>(416), buffer.Load<float4>(432), buffer.Load<float4>(448), buffer.Load<float4>(464));
    frame.DrawsOffset = buffer.Load<uint>(480);
    frame.Depth = buffer.Load<uint>(484);
    frame.GBufferAlbedo = buffer.Load<uint>(488);
    frame.GBufferNormal = buffer.Load<uint>(492);
    frame.GBufferMaterial = buffer.Load<uint>(496);
    frame.GBufferObjectDepth = buffer.Load<uint>(500);
    frame.GBufferMotion = buffer.Load<uint>(504);
    frame.AccelerationStructure = buffer.Load<uint>(508);
    frame.SunLight = buffer.Load<float3>(512);
    frame.HazeColor = buffer.Load<float3>(528);
    frame.HazeDensity = buffer.Load<float>(540);
    frame.HazeStart = buffer.Load<float>(544);
    frame.HazeMax = buffer.Load<float>(548);
    frame.HazeHeight = buffer.Load<float>(552);
    frame.HazeHeightFalloff = buffer.Load<float>(556);
    frame.PreviousDepthAxis = buffer.Load<float4>(560);
    frame.FogRange = buffer.Load<float>(576);
    frame.FogVolume = buffer.Load<uint>(580);
    frame.Rain = buffer.Load<float>(584);
    frame.ClusterBuffer = buffer.Load<uint>(588);
    frame.Behind = buffer.Load<uint>(592);
    frame.Reflection = buffer.Load<uint>(596);
    frame.ReflectionSampler = buffer.Load<uint>(600);
    frame.ReflectionIntensity = buffer.Load<float>(604);
    frame.ShadowColor = buffer.Load<float3>(608);
    frame.ShadowDarkness = buffer.Load<float>(620);
    frame.Joints = buffer.Load<uint>(624);
    frame.PreviousJoints = buffer.Load<uint>(628);
    frame.Materials = buffer.Load<uint>(632);
    frame.MaterialSampler = buffer.Load<uint>(636);
    frame.GroundColor = buffer.Load<uint>(640);
    frame.GroundColorRect = buffer.Load<float4>(656);
    frame.Water = buffer.Load<uint>(644);
    frame.Parallax = buffer.Load<float>(648);
    frame.DecalsOffset = buffer.Load<uint>(652);
    frame.DecalClusters = buffer.Load<uint>(716);
    frame.CoatsOffset = buffer.Load<uint>(780);
    frame.WindAlong = buffer.Load<float2>(672);
    frame.WindSpeed = buffer.Load<float>(680);
    frame.WindGust = buffer.Load<float>(684);
    frame.WindTravel = buffer.Load<float>(688);
    frame.PreviousWindTravel = buffer.Load<float>(692);
    frame.WindTime = buffer.Load<float>(696);
    frame.PreviousWindTime = buffer.Load<float>(700);
    frame.LeafTurn = buffer.Load<float>(704);
    frame.LeafFall = buffer.Load<float>(708);
    frame.TouchMap = buffer.Load<uint>(712);
    frame.TouchRect = buffer.Load<float4>(720);
    frame.Focus = buffer.Load<float4>(736);
    frame.CutTurn = buffer.Load<float2>(752);
    frame.HouseTop = buffer.Load<float>(760);
    frame.HouseSoft = buffer.Load<float>(764);
    frame.HouseMin = buffer.Load<float3>(768);
    frame.HouseMax = buffer.Load<float3>(784);
    frame.Buffer = index;
    return frame;
}

// The world position seen at a pixel centre with the given depth buffer value.
float3 WorldAtPixel(FrameData frame, float2 pixel, float depth)
{
    float2 uv = pixel / frame.TargetSize;
    float4 ndc = float4(uv.x * 2 - 1, 1 - uv.y * 2, depth, 1);
    float4 world = mul(ndc, frame.InverseViewProjection);
    return world.xyz / world.w;
}

// The clip position without the frame's jitter, as passes drawing at the output's size want.
float4 Unjitter(FrameData frame, float4 clip)
{
    float2 shift = float2(2, -2) * frame.Jitter / frame.TargetSize;
    clip.xy -= shift * clip.w;
    return clip;
}

// The pixel (with fraction) a clip position lands on.
float2 ClipToPixel(FrameData frame, float4 clip)
{
    float2 ndc = clip.xy / clip.w;
    return float2(ndc.x * 0.5 + 0.5, 0.5 - ndc.y * 0.5) * frame.TargetSize;
}

// The pixel (with fraction) a world position lands on, and its depth in front of the camera.
float3 ProjectToPixel(FrameData frame, float3 position)
{
    float4 clip = mul(float4(position, 1), frame.ViewProjection);
    float2 pixel = ClipToPixel(frame, clip);
    float depth = dot(float4(position, 1), frame.DepthAxis);
    return float3(pixel, depth);
}

// The direction from the point to the camera: toward its eye in perspective, against its view in orthographic.
float3 ToCamera(FrameData frame, float3 worldPosition)
{
    if (frame.LogarithmicSlices != 0)
    {
        return normalize(frame.CameraPosition - worldPosition);
    }

    return -normalize(frame.DepthAxis.xyz);
}

// Indoor volumes reach a little past their boxes, so walls, floors and ceilings standing on them count as inside.
static const float IndoorMargin = 0.05;

// How far out along its normal a surface is judged inside or outside an indoor volume: a surface takes the light of the space it
// faces, so a door leaf set in a wall's outer side still reads as inside the room it faces, and the wall's outer face as outside.
static const float IndoorReach = 0.3;

// The bits of FrameData.Cut.
static const uint CutRoom = 1;
static const uint CutHouse = 2;

bool IsInBox(float3 position, float3 boxMin, float3 boxMax)
{
    return all(position >= boxMin - IndoorMargin) && all(position <= boxMax + IndoorMargin);
}

// A point or a way as a box turned about the up axis is told in, by the sine and cosine of its turn.
float3 ToBox(float2 turn, float3 v)
{
    return float3(turn.y * v.x - turn.x * v.z, v.y, turn.x * v.x + turn.y * v.z);
}

float3 ToIndoorBox(float sine, float3 position)
{
    return ToBox(float2(sine, sqrt(1 - sine * sine)), position);
}

// Another share for every pixel each frame, which the upscaler blends to a soft edge.
float Dither(FrameData frame, float2 pixel)
{
    float2 moved = pixel + frame.Jitter * 61;
    return frac(52.9829189 * frac(dot(moved, float2(0.06711056, 0.00583715))));
}

// Greys and darkens the world outside the cutaway's box by its muting, so the room it looks into stands out.
float3 MuteOutside(FrameData frame, float3 color, float3 worldPosition)
{
    if ((frame.Cut & CutRoom) == 0 || frame.CutMuted <= 0 || IsInBox(ToBox(frame.CutTurn, worldPosition), frame.CutMin, frame.CutMax))
    {
        return color;
    }

    float grey = dot(color, float3(0.2126, 0.7152, 0.0722));
    float3 muted = lerp(color, grey, frame.CutMuted);
    return muted * (1 - (0.5 * frame.CutMuted));
}

static const uint IndoorSize = 32;

// Whether the point stands inside any indoor volume.
bool IsIndoors(FrameData frame, float3 worldPosition)
{
    ByteAddressBuffer buffer = Buffers[frame.Buffer];
    for (uint index = 0; index < frame.IndoorCount; index++)
    {
        uint offset = frame.IndoorsOffset + index * IndoorSize;
        float3 boxMin = buffer.Load<float3>(offset);
        float4 boxMaxTurn = buffer.Load<float4>(offset + 16);
        if (IsInBox(ToIndoorBox(boxMaxTurn.w, worldPosition), boxMin, boxMaxTurn.xyz))
        {
            return true;
        }
    }

    return false;
}

// The point a surface facing along the unit normal is judged at by IndoorAmbient and MuteOutside.
float3 IndoorPoint(float3 worldPosition, float3 normal)
{
    return worldPosition + normal * IndoorReach;
}

// The share of the mood's ambient light at a point: the least of the indoor volumes it stands in, else all of it.
float IndoorAmbient(FrameData frame, float3 worldPosition)
{
    ByteAddressBuffer buffer = Buffers[frame.Buffer];
    float ambient = 1;
    for (uint index = 0; index < frame.IndoorCount; index++)
    {
        uint offset = frame.IndoorsOffset + index * IndoorSize;
        float3 boxMin = buffer.Load<float3>(offset);
        float boxAmbient = buffer.Load<float>(offset + 12);
        float4 boxMaxTurn = buffer.Load<float4>(offset + 16);
        if (IsInBox(ToIndoorBox(boxMaxTurn.w, worldPosition), boxMin, boxMaxTurn.xyz))
        {
            ambient = min(ambient, boxAmbient);
        }
    }

    return ambient;
}
