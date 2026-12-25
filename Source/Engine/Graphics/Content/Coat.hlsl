// What is painted on a thing: its coat's record in the frame buffer (GpuCoat.cs), and how much of each layer lies at a place, kept
// at the corners of cells in the thing's own space (Coat.cs). The coat's buffer holds a table of slots, a key and a value each, in
// which a key finds its brick, then the bricks, each the amounts at 9 by 9 by 3 corners, four layers a corner, a byte each.

#pragma once

#include "Frame.hlsl"

struct Coat
{
    // They turn a place in the world into the thing's space, counted in cells.
    float4 X;
    float4 Y;
    float4 Z;
    uint Buffer;
    // How far a key's hash is moved down to its first slot, and where the bricks' amounts start after the slots.
    uint Shift;
    uint Samples;
    // A cell's metres.
    float Cell;
    // Where the places of its layers' materials are in the frame buffer, two to a word, by the layers' numbers from 1.
    uint Layers;
};

// How much of a brick's four layers lies at a place, their numbers (4 bits each from the lowest, 0 for none), and how much more of
// them there is a cell on along the thing's x, y and z.
struct Amounts
{
    uint Layers;
    float4 Here;
    float4 GrowX;
    float4 GrowY;
    float4 GrowZ;
};

static const uint CoatSize = 96;

static const uint NoLayer = 0xFFFF;

static const uint BrickSize = 972;

// The bytes from a corner to the next across, up and deep.
static const uint3 CornerSteps = uint3(4, 36, 324);

// The cells from the thing's origin at which the keys begin again.
static const float CoatReach = 2048;

// The most slots a search looks at. A table is a quarter full, and none was seen to look at more than nine.
static const uint MostSlots = 32;

Coat LoadCoat(ByteAddressBuffer frame, uint coatsOffset, uint index)
{
    uint at = coatsOffset + index * CoatSize;
    Coat coat;
    coat.X = frame.Load<float4>(at);
    coat.Y = frame.Load<float4>(at + 16);
    coat.Z = frame.Load<float4>(at + 32);
    uint4 rest = frame.Load4(at + 48);
    coat.Buffer = rest.x;
    coat.Shift = rest.y;
    coat.Samples = rest.z;
    coat.Cell = asfloat(rest.w);
    coat.Layers = at + 64;
    return coat;
}

// The place of a layer's material, NoLayer for one that is not drawn.
uint LayerMaterial(ByteAddressBuffer frame, Coat coat, uint number)
{
    uint pair = frame.Load<uint>(coat.Layers + (number >> 1) * 4);
    return (number & 1) != 0 ? pair >> 16 : pair & 0xFFFF;
}

float3 ToCells(Coat coat, float3 position)
{
    float4 place = float4(position, 1);
    return float3(dot(place, coat.X), dot(place, coat.Y), dot(place, coat.Z));
}

// A way in the world as so many cells of the thing's.
float3 ToCellsAlong(Coat coat, float3 way)
{
    return float3(dot(way, coat.X.xyz), dot(way, coat.Y.xyz), dot(way, coat.Z.xyz));
}

// The way a surface faces in the thing's space, from its normal in the world.
float3 FacingOf(Coat coat, float3 normal)
{
    float3 lengths = float3(dot(coat.X.xyz, coat.X.xyz), dot(coat.Y.xyz, coat.Y.xyz), dot(coat.Z.xyz, coat.Z.xyz));
    return normalize(ToCellsAlong(coat, normal) / lengths);
}

// The axis a surface faces along the most.
uint AxisOf(float3 facing)
{
    float3 size = abs(facing);
    return size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
}

float4 Unpack(uint amounts)
{
    return float4(amounts & 0xFF, (amounts >> 8) & 0xFF, (amounts >> 16) & 0xFF, amounts >> 24) / 255;
}

// Reads how much of each layer lies at a place, told in cells, on what faces along the axis, against it or with it; false where
// nothing was painted.
bool ReadAmounts(Coat coat, float3 cells, uint axis, bool against, out Amounts amounts)
{
    amounts = (Amounts)0;
    if (any(abs(cells) >= CoatReach))
    {
        return false;
    }

    // Across, up and deep of the side: x lies across z, y across x, and z across x.
    float3 turned = axis == 0 ? cells.zyx : (axis == 1 ? cells.xzy : cells);
    float3 cell = floor(turned);
    float3 inside = turned - cell;
    int3 corner = int3(cell);
    int3 brick = corner >> int3(3, 3, 1);
    uint side = axis * 2 + (against ? 1 : 0);
    uint key = (side << 29) | ((uint(brick.z) & 0x7FF) << 18) | ((uint(brick.y) & 0x1FF) << 9) | (uint(brick.x) & 0x1FF);
    ByteAddressBuffer painted = Buffers[NonUniformResourceIndex(coat.Buffer)];
    uint slots = 0xFFFFFFFFu >> coat.Shift;
    uint slot = (key * 0x9E3779B1u) >> coat.Shift;
    uint value = None;
    for (uint tried = 0; tried < MostSlots; tried++)
    {
        uint2 found = painted.Load2(slot * 8);
        if (found.x == key || found.y == None)
        {
            value = found.y;
            break;
        }

        slot = (slot + 1) & slots;
    }

    if (value == None)
    {
        return false;
    }

    // The cell's cube is cut into six tetrahedra round the line from its lowest corner to its highest: the place lies in the one
    // whose corners are met going from the one to the other along the axis with the largest share first.
    uint3 low = uint3(corner - (brick << int3(3, 3, 1)));
    uint3 order = inside.x >= inside.y
        ? (inside.y >= inside.z ? uint3(0, 1, 2) : (inside.x >= inside.z ? uint3(0, 2, 1) : uint3(2, 0, 1)))
        : (inside.x >= inside.z ? uint3(1, 0, 2) : (inside.y >= inside.z ? uint3(1, 2, 0) : uint3(2, 1, 0)));
    uint first = coat.Samples + (value & 0xFFFF) * BrickSize + dot(low, CornerSteps);
    uint second = first + CornerSteps[order.x];
    uint third = second + CornerSteps[order.y];
    uint4 packed = uint4(painted.Load(first), painted.Load(second), painted.Load(third), painted.Load(third + CornerSteps[order.z]));
    if (all(packed == 0))
    {
        return false;
    }

    float4 firstAmounts = Unpack(packed.x);
    float4 secondAmounts = Unpack(packed.y);
    float4 thirdAmounts = Unpack(packed.z);
    float4 largest = secondAmounts - firstAmounts;
    float4 middle = thirdAmounts - secondAmounts;
    float4 smallest = Unpack(packed.w) - thirdAmounts;
    float4 across = order.x == 0 ? largest : (order.y == 0 ? middle : smallest);
    float4 up = order.x == 1 ? largest : (order.y == 1 ? middle : smallest);
    float4 deep = order.x == 2 ? largest : (order.y == 2 ? middle : smallest);
    amounts.Layers = value >> 16;
    amounts.Here = firstAmounts + across * inside.x + up * inside.y + deep * inside.z;
    amounts.GrowX = axis == 0 ? deep : across;
    amounts.GrowY = axis == 1 ? deep : up;
    amounts.GrowZ = axis == 0 ? across : (axis == 1 ? up : deep);
    return true;
}

// How much of a layer there is among those of a brick; none where the brick has none of it.
float AmountOf(Amounts amounts, uint number)
{
    uint4 numbers = (amounts.Layers >> uint4(0, 4, 8, 12)) & 0xF;
    return dot(amounts.Here, select(numbers == number, 1.0, 0.0));
}
