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
    float WetHeight;
    // The simulation's window (WaterSimulation.cs): the least x and z it covers now and when its ripples were last stepped.
    float2 WindowMin;
    float2 RipplesMin;
    float RippleSeconds;
    float FoamLife;
    uint Info;
    uint Ripples;
    uint RipplesBefore;
    uint Touches;
    // The water over the eye (Underwater.cs): the least x and z its picture covers, how many metres, the height its heights count
    // from, and the picture, none while the eye is over the water.
    float2 NearMin;
    float NearSize;
    float NearLevel;
    uint Near;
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

static const uint WaterFrameSize = 320;
static const uint WaterBodySize = 448;

// WaterSurfaceType.
static const uint WaterSheet = 0;
static const uint WaterRibbon = 1;
static const uint WaterFollowing = 2;

// How much light still water throws back seen straight on.
static const float WaterReflectance = 0.02;

// The metres the simulation's window covers each way, and its texels.
static const float WindowSize = 64;
static const float WindowTexels = 512;

// Below this the picture of the water from above holds none.
static const float NoWater = -50000;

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
    water.WetHeight = buffer.Load<float>(240);
    water.WindowMin = buffer.Load<float2>(244);
    water.RipplesMin = buffer.Load<float2>(252);
    water.RippleSeconds = buffer.Load<float>(260);
    water.FoamLife = buffer.Load<float>(264);
    water.Info = buffer.Load<uint>(268);
    water.Ripples = buffer.Load<uint>(272);
    water.RipplesBefore = buffer.Load<uint>(276);
    water.Touches = buffer.Load<uint>(280);
    water.NearMin = buffer.Load<float2>(284);
    water.NearSize = buffer.Load<float>(292);
    water.NearLevel = buffer.Load<float>(296);
    water.Near = buffer.Load<uint>(300);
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

// The simulation's window alone, for the passes that read nothing else of the water.
struct WaterWindow
{
    float WetHeight;
    float2 Min;
    uint Info;
};

WaterWindow LoadWaterWindow(FrameData frame)
{
    ByteAddressBuffer buffer = Buffers[frame.Water];
    WaterWindow window;
    window.WetHeight = buffer.Load<float>(240);
    window.Min = buffer.Load<float2>(244);
    window.Info = buffer.Load<uint>(268);
    return window;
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

// Where water rests at a vertex of its mesh, before its waves move it; `rest` is where its map and its waves are asked for: x and z, or
// along a ribbon's course and the share across it.
float3 RestAt(WaterBody body, uint vertex, out float3 normal, out float2 uv, out float2 rest)
{
    ByteAddressBuffer vertices = Buffers[body.Vertices];
    uint attributes = body.Attributes + vertex * 20;
    normal = vertices.Load<float3>(attributes);
    uv = vertices.Load<float2>(attributes + 12);
    float3 place = vertices.Load<float3>(body.Positions + vertex * 12) + float3(body.Origin.x, body.Level, body.Origin.y);
    rest = body.Type == WaterRibbon ? normal.xy : place.xz;
    return place;
}

// So many of a following grid's cells reach from any place on it to its middle.
static const float CellsToMiddle = 32;

// A vertex of a surface's mesh where the waves move it now, and where they had it the frame before.
struct WaterVertex
{
    float3 World;
    float3 Before;
    // Where the water rests: x and z, or along a ribbon's course and the share across it.
    float2 Rest;
    // A ribbon's metres across its course, how much it climbs a metre along it, and its speed.
    float3 Course;
};

float3 PlaceAt(WaterBody body, float3 rest, float3 normal, float share, float cell, float time)
{
    if (body.Type == WaterRibbon)
    {
        rest.y += RiverRipple(body.Waves, body.Look.Ripple, normal.x, normal.y, normal.z, time);
        return rest;
    }

    WaveShares shares = MovingShares(body.Waves, share, cell);
    return rest + MoveWaves(body.Waves, shares, rest.xz, time).Offset;
}

WaterVertex LoadWaterVertex(FrameData frame, WaterFrame water, WaterBody body, uint vertex)
{
    WaterVertex output;
    float3 normal;
    float2 uv;
    float3 rest = RestAt(body, vertex, normal, uv, output.Rest);
    // The cells of a following grid double in size each time the way from its middle does.
    float cell = 0;
    if (body.Type == WaterFollowing)
    {
        float2 away = abs(rest.xz - body.Origin);
        cell = max(away.x, away.y) / CellsToMiddle;
    }

    float share = body.Share * DepthShare(MapAt(frame, body, output.Rest).a, body.Look.DampDepth);
    output.World = PlaceAt(body, rest, normal, share, cell, water.Time);
    output.Before = PlaceAt(body, rest, normal, share, cell, water.PreviousTime);
    output.Course = float3(uv, normal.z);
    return output;
}

// The ripples and the foam the simulation holds at a place: the ripples' height, their speed, the foam and how much they gather the
// light under them; still water out of its window.
float4 RippleAt(FrameData frame, WaterFrame water, float2 place)
{
    float2 uv = (place - water.WindowMin) / WindowSize;
    if (water.Ripples == None || any(saturate(uv) != uv))
    {
        return float4(0, 0, 0, 1);
    }

    return Textures[water.Ripples].SampleLevel(Samplers[frame.ClampSampler], uv, 0);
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
