// What the water's shaders share: the frame's part (GpuWaterFrame.cs) and the surfaces' records (GpuWater.cs) after it in the
// water's buffer, which FrameData.Water names.

#pragma once

#include "Frame.hlsl"
#include "SkyLight.hlsl"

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
};

// Mirrors WaterWaves: eight waves, four to a row.
struct Waves
{
    float4 DirectionX[2];
    float4 DirectionZ[2];
    float4 Number[2];
    float4 Frequency[2];
    float4 Amplitude[2];
    float4 Steepness[2];
    float4 Phase[2];
    float4 Geometric[2];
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
    return water;
}

Waves LoadWaves(ByteAddressBuffer buffer, uint offset)
{
    Waves waves;
    for (uint half = 0; half < 2; half++)
    {
        uint at = offset + half * 16;
        waves.DirectionX[half] = buffer.Load<float4>(at);
        waves.DirectionZ[half] = buffer.Load<float4>(at + 32);
        waves.Number[half] = buffer.Load<float4>(at + 64);
        waves.Frequency[half] = buffer.Load<float4>(at + 96);
        waves.Amplitude[half] = buffer.Load<float4>(at + 128);
        waves.Steepness[half] = buffer.Load<float4>(at + 160);
        waves.Phase[half] = buffer.Load<float4>(at + 192);
        waves.Geometric[half] = buffer.Load<float4>(at + 224);
    }

    return waves;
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

SkyPicture WaterSky(WaterFrame water)
{
    SkyPicture picture;
    picture.Mask = water.SkyMask;
    picture.Canvas = water.Canvas;
    picture.WrapSampler = water.WrapSampler;
    picture.CanvasTint = water.CanvasTint;
    return picture;
}
