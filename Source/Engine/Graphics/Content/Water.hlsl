// What the water's shaders share: the frame's part (GpuWaterFrame.cs) and the surfaces' records (GpuWater.cs) after it in the
// water's buffer, which FrameData.Water names.

#pragma once

#include "Frame.hlsl"
#include "SkyLight.hlsl"
#include "Waves.hlsl"

struct WaterConstants
{
    uint Frame;
    uint Row;
    uint Output;
};

struct WaterFrame
{
    SkyData Sky;
    Grading Grade;
    uint Canvas;
    float3 CanvasTint;
    uint WrapSampler;
    uint SkyMask;
    float Time;
    float PreviousTime;
    uint Surface;
    uint DepthBehind;
    uint Paint;
};

// Mirrors WaterLookValues.
struct WaterLook
{
    float3 Absorption;
    float Murk;
    float3 Scatter;
    float Peak;
    float3 FoamColor;
    float Gloss;
    float Reflection;
    float Refraction;
    float DetailScale;
    float DetailStrength;
    float Paint;
    float FoamCrest;
    float FoamShore;
    float FoamFlow;
    float FoamScale;
    float FoamLife;
    float Caustics;
    float CausticDepth;
    float WetHeight;
    float Shafts;
    float DampDepth;
    float Ripple;
};

struct WaterBody
{
    Waves Waves;
    WaterLook Look;
    float Level;
    float Share;
    float2 Drift;
    float4 MapPlace;
    uint Map;
    uint NormalMap;
    uint FoamMap;
    uint Type;
    uint Vertices;
    uint Positions;
    uint Attributes;
    float2 Origin;
};

static const uint WaterFrameSize = 256;
static const uint WaterBodySize = 448;

// WaterSurfaceType.
static const uint WaterSheet = 0;
static const uint WaterRibbon = 1;
static const uint WaterFollowing = 2;

// How much light still water throws back seen straight on.
static const float WaterReflectance = 0.02;

// What water no map tells the depth of is: open and deep.
static const float DeepWater = 60;

// Structs within structs are read one by one, as a whole one's inner offsets come out wrong.
WaterFrame LoadWaterFrame(FrameData frame)
{
    ByteAddressBuffer buffer = Buffers[frame.Water];
    WaterFrame water;
    water.Sky = buffer.Load<SkyData>(0);
    water.Grade = buffer.Load<Grading>(160);
    water.Canvas = buffer.Load<uint>(196);
    water.CanvasTint = buffer.Load<float3>(200);
    water.WrapSampler = buffer.Load<uint>(212);
    water.SkyMask = buffer.Load<uint>(216);
    water.Time = buffer.Load<float>(220);
    water.PreviousTime = buffer.Load<float>(224);
    water.Surface = buffer.Load<uint>(228);
    water.DepthBehind = buffer.Load<uint>(232);
    water.Paint = buffer.Load<uint>(236);
    return water;
}

WaterBody LoadWaterBody(FrameData frame, uint row)
{
    ByteAddressBuffer buffer = Buffers[frame.Water];
    uint offset = WaterFrameSize + row * WaterBodySize;
    WaterBody body;
    body.Waves = LoadWaves(buffer, offset);
    body.Look = buffer.Load<WaterLook>(offset + 256);
    body.Level = buffer.Load<float>(offset + 368);
    body.Share = buffer.Load<float>(offset + 372);
    body.Drift = buffer.Load<float2>(offset + 376);
    body.MapPlace = buffer.Load<float4>(offset + 384);
    body.Map = buffer.Load<uint>(offset + 400);
    body.NormalMap = buffer.Load<uint>(offset + 404);
    body.FoamMap = buffer.Load<uint>(offset + 408);
    body.Type = buffer.Load<uint>(offset + 412);
    body.Vertices = buffer.Load<uint>(offset + 416);
    body.Positions = buffer.Load<uint>(offset + 420);
    body.Attributes = buffer.Load<uint>(offset + 424);
    body.Origin = buffer.Load<float2>(offset + 432);
    return body;
}

// A surface's map at a place of it (x and z, or along a ribbon and the share across it): how fast the water runs on x and z, the foam
// it carries, and how deep it is.
float4 MapAt(FrameData frame, WaterBody body, float2 place)
{
    float4 open = float4(0, 0, 0, DeepWater);
    if (body.Map == None)
    {
        return open;
    }

    float2 uv = (place - body.MapPlace.xy) * body.MapPlace.zw;
    if (body.Type == WaterFollowing && any(saturate(uv) != uv))
    {
        return open;
    }

    return Textures[body.Map].SampleLevel(Samplers[frame.ClampSampler], uv, 0);
}

// What stands behind the water at a pixel, seen from the camera through the place on its surface: open water's depth below where
// nothing does.
float3 BedAt(FrameData frame, WaterFrame water, int2 texel, float3 surface)
{
    float depth = Textures[water.DepthBehind].Load(int3(texel, 0)).r;
    if (depth >= 1)
    {
        return surface - float3(0, DeepWater, 0);
    }

    return WorldAtPixel(frame, float2(texel) + 0.5, depth);
}

SkyPicture WaterSky(WaterFrame water)
{
    SkyPicture picture;
    picture.Mask = water.SkyMask;
    picture.Canvas = water.Canvas;
    picture.WrapSampler = water.WrapSampler;
    picture.CanvasTint = water.CanvasTint;
    return picture;
}
