// Paints a PaintList (PaintRenderer.cs) in one draw, six vertices a shape, each shape over the ones before it: boxes with their corners
// rounded or cut and a line inside their edge, and outlines (letters, icons) worked out for each pixel from their curves, so nothing is
// ever blurred by being drawn at another size. Every edge is as solid as the part of the pixel it covers. Colours are a display's own,
// alpha premultiplied on the way out.
//
// Outlines are drawn by the Slug algorithm, after Eric Lengyel's reference shaders, https://github.com/EricLengyel/Slug, Copyright (c)
// 2017 Eric Lengyel, MIT licence (THIRD-PARTY-NOTICES.md). Its curves and lists lie in a buffer here, the curves inside the lists.

#include "../../../../Engine/Graphics/Content/Srgb.hlsl"

Texture2D Textures[] : register(t0, space1);
ByteAddressBuffer Buffers[] : register(t0, space2);
SamplerState Samplers[] : register(s0, space3);

struct PaintConstants
{
    // From the target's pixels, which run down, to clip space, which runs up.
    float2 Scale;
    uint List;
    uint Outlines;

    // Where each part of the list's buffer begins; the shapes are at its start.
    uint Groups;
    uint Clips;
    uint Fills;
    uint Warps;

    // The list's own time.
    float Seconds;
};

[[vk::push_constant]] ConstantBuffer<PaintConstants> Pass : register(b0, space0);

// ShapeRecord.cs
static const uint ShapeSize = 48;
static const uint OutlineBit = 1;
static const uint EntryBit = 2;
static const uint WholeXBit = 4;
static const uint WholeYBit = 8;
static const uint GlowBit = 16;
static const uint InsideBit = 32;

// GroupRecord.cs, WarpRecord.cs, ClipRecord.cs, FillRecord.cs
static const uint GroupSize = 32;
static const uint WholeBit = 1u << 31;
static const uint WarpShift = 16;
static const uint WarpMask = 0x7fff;
static const uint WarpSize = 48;
static const uint ClipSize = 96;
static const uint SweepBit = 1;
static const uint WideBit = 2;
static const uint AcrossBit = 4;
static const uint DownBit = 8;
static const uint AroundBit = 16;
static const uint RevealBit = 32;
static const uint NothingBit = 64;
static const uint FillSize = 64;
static const uint FillPicture = 2;
static const uint FillPattern = 3;
static const uint PatternShift = 4;
static const uint FillSrgbBit = 4;
static const uint FillPremultipliedBit = 8;

// OutlineTable.cs
static const uint OutlineHeader = 32;
static const uint CurveSize = 24;
static const uint CountBits = 12;
static const uint EvenOddBit = 1u << 16;

struct VertexOutput
{
    float4 Position : SV_Position;

    // A box: the pixel from its middle along its own sides. An outline: the place in its own units.
    float2 At : TEXCOORD0;

    // The part of a box, 0 at its left and top, 1 at its right and bottom.
    float2 Part : TEXCOORD1;

    // A box: half its size in pixels. An outline: its least corner.
    nointerpolation float2 Half : TEXCOORD2;

    // An outline: rows and columns a unit, and pixels a unit.
    nointerpolation float4 Rows : TEXCOORD3;

    nointerpolation float Opacity : TEXCOORD4;
    nointerpolation uint Kind : TEXCOORD5;
    nointerpolation uint Fill : TEXCOORD6;
    nointerpolation uint Line : TEXCOORD7;

    // An outline: its first byte, and its counts of rows and columns.
    nointerpolation uint2 Outline : TEXCOORD8;
    nointerpolation float4 Corners : TEXCOORD9;

    // A glow: its reach, its offset, and the width of a frame it is of, or for one of an outline the pixels in one of its units.
    nointerpolation float4 LineWidths : TEXCOORD10;

    // The clip it lies in and, from WarpShift up, its warp.
    nointerpolation uint Clip : TEXCOORD11;
};

float4 UnpackColor(uint packed)
{
    return float4(packed & 255, (packed >> 8) & 255, (packed >> 16) & 255, packed >> 24) / 255.0;
}

float4 UnpackHalves(uint2 packed)
{
    return float4(f16tof32(packed.x), f16tof32(packed.x >> 16), f16tof32(packed.y), f16tof32(packed.y >> 16));
}

VertexOutput VertexMain(uint vertexId : SV_VertexID)
{
    // Two triangles: 0 1 2, 2 1 3.
    static const uint Corners[6] = { 0, 1, 2, 2, 1, 3 };
    uint corner = Corners[vertexId % 6];
    float2 side = float2(corner & 1, corner >> 1);

    ByteAddressBuffer list = Buffers[Pass.List];
    uint shape = (vertexId / 6) * ShapeSize;
    float4 place = list.Load<float4>(shape);
    uint4 look = list.Load<uint4>(shape + 16);
    uint4 edges = list.Load<uint4>(shape + 32);

    uint group = Pass.Groups + ((look.x >> 16) * GroupSize);
    float4 axes = list.Load<float4>(group);
    float4 rest = list.Load<float4>(group + 16);
    float2 origin = rest.xy;
    uint clip = asuint(rest.w);

    VertexOutput output = (VertexOutput)0;
    output.Opacity = rest.z;
    output.Kind = look.x;
    output.Fill = look.y;
    output.Line = look.z;
    output.Clip = clip;
    uint warp = (clip >> WarpShift) & WarpMask;

    // How far a pixel may be drawn from its place.
    float moved = 0;
    if (warp != 0)
    {
        moved = list.Load<float>(Pass.Warps + ((warp - 1) * WarpSize) + 32);
    }

    float2 pixel;
    if ((look.x & OutlineBit) != 0)
    {
        ByteAddressBuffer outlines = Buffers[Pass.Outlines];
        uint outline = look.w * 4;
        float4 bounds = outlines.Load<float4>(outline);
        float4 header = outlines.Load<float4>(outline + 16);

        float2 across = axes.xy * place.z;
        float2 down = axes.zw * place.w;
        float2 start = (place.x * axes.xy) + (place.y * axes.zw) + origin;
        if ((look.x & WholeXBit) != 0)
        {
            start.x = round(start.x);
        }

        if ((look.x & WholeYBit) != 0)
        {
            start.y = round(start.y);
        }

        // Half a pixel more on every side, for the pixels an edge covers in part.
        float2 room = 0.75 + moved;
        if ((look.x & GlowBit) != 0)
        {
            output.LineWidths.x = f16tof32(edges.z) * length(axes.xy);
            output.LineWidths.w = length(across);
            room += output.LineWidths.x;
        }

        room /= max(float2(length(across), length(down)), 1e-6);
        float2 at = lerp(bounds.xy - room, bounds.zw + room, side);
        pixel = start + (at.x * across) + (at.y * down);
        output.At = at;
        output.Half = bounds.xy;

        // How far a pixel's step across and down goes in the outline's units, turned or not.
        float turn = (across.x * down.y) - (across.y * down.x);
        float2 unitsAcross = float2(down.y, -across.y) / turn;
        float2 unitsDown = float2(-down.x, across.x) / turn;
        float2 pixelsAUnit = 1 / max(abs(unitsAcross) + abs(unitsDown), 1e-12);
        output.Rows = float4(header.xy, pixelsAUnit);
        output.Outline = uint2(outline, asuint(header.z));
    }
    else
    {
        float2 across = axes.xy;
        float2 down = axes.zw;
        float2 scale = float2(length(across), length(down));
        float2 half2 = place.zw * scale * 0.5;
        float2 least = (place.x * across) + (place.y * down) + origin;
        float4 widths = UnpackHalves(edges.zw);
        float2 room = 0.75 + moved;
        if ((look.x & GlowBit) != 0)
        {
            output.LineWidths = widths * float4(min(scale.x, scale.y), scale, min(scale.x, scale.y));
            if ((look.x & InsideBit) == 0)
            {
                room += output.LineWidths.x + abs(output.LineWidths.yz);
            }
        }

        widths *= scale.xyxy;

        if ((clip & WholeBit) != 0)
        {
            // Every edge on a whole pixel, and what is there at all at least one pixel thick.
            float2 most = least + float2(place.z * across.x, place.w * down.y);
            float2 from = round(least);
            float2 to = max(round(most), from + select(place.zw > 0, float2(1, 1), float2(0, 0)));
            half2 = (to - from) * 0.5;
            widths = select(widths > 0, max(round(widths), 1.0), float4(0, 0, 0, 0));
            float2 more = moved;
            if ((look.x & GlowBit) != 0)
            {
                more = room;
                output.LineWidths.w = widths.w > 0 ? max(round(output.LineWidths.w), 1.0) : 0;
            }

            float2 way = lerp(from - more, to + more, side);
            pixel = way;
            output.At = way - ((from + to) * 0.5);
        }
        else
        {
            output.At = lerp(-half2 - room, half2 + room, side);
            float2 middle = least + (across * place.z * 0.5) + (down * place.w * 0.5);
            pixel = middle + (across * (output.At.x / max(scale.x, 1e-6))) + (down * (output.At.y / max(scale.y, 1e-6)));
        }

        output.Part = (output.At / max(half2, 1e-6)) * 0.5 + 0.5;
        output.Half = half2;
        output.Corners = UnpackHalves(edges.xy) * min(scale.x, scale.y);
        if ((look.x & GlowBit) == 0)
        {
            output.LineWidths = widths;
        }
    }

    output.Position = float4((pixel * Pass.Scale) + float2(-1, 1), 0, 1);
    return output;
}

// How much of the pixel around a place lies inside a box round the origin, its corners rounded (more than zero) or cut (less).
float CoverBox(float2 at, float2 halfSize, float4 corners)
{
    float2 sides = saturate(min(at + 0.5, halfSize) - max(at - 0.5, -halfSize));
    float cover = sides.x * sides.y;
    float corner = at.y < 0 ? (at.x < 0 ? corners.x : corners.y) : (at.x < 0 ? corners.w : corners.z);
    if (corner > 0)
    {
        corner = min(corner, min(halfSize.x, halfSize.y));
        float2 past = abs(at) - (halfSize - corner);
        if (past.x > 0 && past.y > 0)
        {
            cover = min(cover, saturate(0.5 + corner - length(past)));
        }
    }
    else if (corner < 0)
    {
        float2 from = abs(at);
        cover = min(cover, saturate(0.5 - ((from.x + from.y - halfSize.x - halfSize.y - corner) * 0.70710678)));
    }

    return cover;
}

// How far a place is from the edge of such a box, less than zero inside it.
float FindDistance(float2 at, float2 halfSize, float4 corners)
{
    float corner = at.y < 0 ? (at.x < 0 ? corners.x : corners.y) : (at.x < 0 ? corners.w : corners.z);
    float2 past = abs(at) - halfSize;
    if (corner < 0)
    {
        float side = length(max(past, 0)) + min(max(past.x, past.y), 0);
        return max(side, (past.x + past.y - corner) * 0.70710678);
    }

    corner = min(corner, min(halfSize.x, halfSize.y));
    past += corner;
    return length(max(past, 0)) + min(max(past.x, past.y), 0) - corner;
}

// How far a place is from the nearest of an outline's curves, in the outline's units, or the most that matters where all are farther;
// each curve is taken as three lines.
float FindDistance(float2 at, uint curves, float most)
{
    ByteAddressBuffer outlines = Buffers[Pass.Outlines];
    uint count = outlines.Load(curves + 24);
    uint curve = curves + OutlineHeader;
    float least = most * most;
    for (uint i = 0; i < count; i++)
    {
        float4 points = outlines.Load<float4>(curve) - at.xyxy;
        float2 third = outlines.Load<float2>(curve + 16) - at;
        curve += CurveSize;

        // A curve lies in the box of its points, which most often is farther than one looked at before.
        float2 outside = max(max(min(min(points.xy, points.zw), third), -max(max(points.xy, points.zw), third)), 0);
        if (dot(outside, outside) >= least)
        {
            continue;
        }

        float2 from = points.xy;
        for (uint part = 1; part <= 3; part++)
        {
            float time = part / 3.0;
            float2 to = lerp(lerp(points.xy, points.zw, time), lerp(points.zw, third, time), time);
            float2 way = to - from;
            float2 gap = from + (way * saturate(-dot(from, way) / max(dot(way, way), 1e-12)));
            least = min(least, dot(gap, gap));
            from = to;
        }
    }

    return sqrt(least);
}

// What a cut leaves of the pixel at a place from the middle of its box: ClipRecord.cs.
float CoverCut(float2 at, uint cuts, uint clip)
{
    if ((cuts & NothingBit) != 0)
    {
        return 0;
    }

    ByteAddressBuffer list = Buffers[Pass.List];
    float kept = 1;
    if ((cuts & SweepBit) != 0)
    {
        float4 ways = list.Load<float4>(clip + 48);
        float2 past = saturate(float2(dot(at, ways.xy), dot(at, ways.zw)) + 0.5);
        kept = (cuts & WideBit) != 0 ? max(past.x, past.y) : min(past.x, past.y);
    }

    if ((cuts & (AcrossBit | DownBit | AroundBit)) != 0)
    {
        float4 parts = list.Load<float4>(clip + 64);
        float gap;
        if ((cuts & AroundBit) != 0)
        {
            const float Turn = 6.28318531;
            float angle = atan2(at.x, -at.y) - parts.z;
            angle -= floor(angle / Turn) * Turn;
            float nearest = round(angle / parts.x);
            bool isWhole = parts.w * parts.x > Turn - (parts.x * 0.5);
            if (!isWhole)
            {
                nearest = clamp(nearest, 1, parts.w);
            }

            float2 way;
            sincos(parts.z + (nearest * parts.x), way.y, way.x);
            float2 along = float2(way.y, -way.x);
            gap = dot(at, along) > 0 ? abs(dot(at, way)) : length(at);
        }
        else
        {
            float2 way = (cuts & DownBit) != 0 ? at.yx : at;
            float from = way.x + (way.y * parts.z) - parts.w;
            float count = round(-parts.w * 2 / parts.x);
            float nearest = clamp(round(from / parts.x), 1, count - 1);

            // Across a gap that leans.
            gap = abs(from - (nearest * parts.x)) / sqrt(1 + (parts.z * parts.z));
        }

        kept *= saturate(gap - parts.y + 0.5);
    }

    if ((cuts & RevealBit) != 0)
    {
        float3 reveal = list.Load<float3>(clip + 80);
        kept *= saturate(reveal.z - dot(at, reveal.xy) + 0.5);
    }

    return kept;
}

// A number from 0 to 1 that tells nothing of the next one's.
float Scatter(uint first, uint second)
{
    uint mixed = (first * 1664525u) ^ (second * 1013904223u);
    mixed = (mixed ^ (mixed >> 15)) * 2246822519u;
    mixed = (mixed ^ (mixed >> 13)) * 3266489917u;
    return ((mixed >> 8) & 0xffff) / 65535.0;
}

// How far slices of a height that slip slip now, -1 to 1, about one in a few.
float SlipSlice(float down, float height, uint now, float few)
{
    uint slice = (uint)(int)floor(down / height);
    float drawn = Scatter(slice, now);
    return drawn * few < 1 ? (drawn * few * 2) - 1 : 0;
}

// Where the shapes lie that a pixel shows: how far from it, how far their colours lie apart, and the light on them (WarpRecord.cs).
void Warp(uint warp, float2 pixel, out float2 moved, out float split, out float3 light)
{
    ByteAddressBuffer list = Buffers[Pass.List];
    moved = 0;
    split = 0;
    light = 0;
    while (warp != 0)
    {
        uint from = Pass.Warps + ((warp - 1) * WarpSize);
        float4 first = list.Load<float4>(from);
        float4 second = list.Load<float4>(from + 16);
        float2 way = pixel + moved - first.xy;
        if (second.x == 0)
        {
            // Ten pictures a second, each with thin slices and a few thick ones over them.
            uint now = (uint)(Pass.Seconds * 10) + (uint)(int)first.y;
            float slip = SlipSlice(way.y, second.y, now, 5);
            slip += SlipSlice(way.y + (second.y * 2), second.y * 5, now + 7919, 4);
            moved.x += clamp(slip, -1, 1) * first.z;
            split += first.w * ((Scatter(now, 11) * 0.7) + 0.3);
        }
        else
        {
            float along = length(way);
            float run = (Pass.Seconds - second.z) * second.w;
            float behind = (run - along) / second.y;
            if (behind > 0 && behind < 2)
            {
                // Two waves, the first the highest, all lower the farther they are.
                float left = saturate(1 - (along / second.x)) * (1 - (behind * 0.5));
                float wave = sin(behind * 6.28318531);
                moved -= (way / max(along, 1e-3)) * (wave * left * first.z);
                float4 color = UnpackColor(list.Load(from + 36));
                light += color.rgb * (color.a * max(wave, 0) * left);
            }
        }

        warp = list.Load(from + 44);
    }
}

// Which of a curve's two crossings of an axis count, in bits 0 and 8, from the signs of its three points.
uint FindCrossings(float first, float second, float third)
{
    uint a = asuint(first) >> 31;
    uint b = asuint(second) >> 30;
    uint c = asuint(third) >> 29;
    uint shift = (b & 2) | (a & ~2u);
    shift = (c & 4) | (shift & ~4u);
    return (0x2E74u >> shift) & 0x0101u;
}

// Where a curve, its points from the pixel, crosses the pixel's row: how far across, at each of the two times.
float2 CrossRow(float2 first, float2 second, float2 third)
{
    float2 a = first - (second * 2) + third;
    float2 b = first - second;
    float root = sqrt(max((b.y * b.y) - (a.y * first.y), 0));
    float2 times = float2(b.y - root, b.y + root) / a.y;
    if (abs(a.y) < 1.0 / 65536.0)
    {
        times = first.y * 0.5 / b.y;
    }

    return (((a.x * times) - (b.x * 2)) * times) + first.x;
}

// How much of the pixel around a place an outline covers: the crossings of the pixel's row and of its column, each counted by how far
// past the pixel's edge they lie, weighed by how near its middle they come.
float CoverOutline(float2 at, float2 least, float4 rows, uint outline, uint counts)
{
    ByteAddressBuffer outlines = Buffers[Pass.Outlines];
    int2 last = int2(counts & 255, (counts >> 8) & 255) - 1;
    int2 list = clamp(int2((at - least) * rows.xy), 0, last);
    float2 pixels = rows.zw;

    float across = 0;
    float acrossWeight = 0;
    uint word = outlines.Load(outline + OutlineHeader + (list.y * 4));
    uint curve = outline + ((word >> CountBits) * 4);
    uint end = curve + ((word & ((1u << CountBits) - 1)) * CurveSize);
    for (; curve < end; curve += CurveSize)
    {
        float4 points = outlines.Load<float4>(curve) - at.xyxy;
        float2 third = outlines.Load<float2>(curve + 16) - at;
        if (max(max(points.x, points.z), third.x) * pixels.x < -0.5)
        {
            break;
        }

        uint crossings = FindCrossings(points.y, points.w, third.y);
        if (crossings != 0)
        {
            float2 where = CrossRow(points.xy, points.zw, third) * pixels.x;
            if ((crossings & 1) != 0)
            {
                across += saturate(where.x + 0.5);
                acrossWeight = max(acrossWeight, saturate(1 - (abs(where.x) * 2)));
            }

            if (crossings > 1)
            {
                across -= saturate(where.y + 0.5);
                acrossWeight = max(acrossWeight, saturate(1 - (abs(where.y) * 2)));
            }
        }
    }

    float down = 0;
    float downWeight = 0;
    word = outlines.Load(outline + OutlineHeader + ((last.y + 1 + list.x) * 4));
    curve = outline + ((word >> CountBits) * 4);
    end = curve + ((word & ((1u << CountBits) - 1)) * CurveSize);
    for (; curve < end; curve += CurveSize)
    {
        float4 points = outlines.Load<float4>(curve) - at.xyxy;
        float2 third = outlines.Load<float2>(curve + 16) - at;
        if (max(max(points.y, points.w), third.y) * pixels.y < -0.5)
        {
            break;
        }

        uint crossings = FindCrossings(points.x, points.z, third.x);
        if (crossings != 0)
        {
            float2 where = CrossRow(points.yx, points.wz, third.yx) * pixels.y;
            if ((crossings & 1) != 0)
            {
                down -= saturate(where.x + 0.5);
                downWeight = max(downWeight, saturate(1 - (abs(where.x) * 2)));
            }

            if (crossings > 1)
            {
                down += saturate(where.y + 0.5);
                downWeight = max(downWeight, saturate(1 - (abs(where.y) * 2)));
            }
        }
    }

    float weighed = abs((across * acrossWeight) + (down * downWeight)) / max(acrossWeight + downWeight, 1.0 / 65536.0);
    float cover = max(weighed, min(abs(across), abs(down)));
    if ((counts & EvenOddBit) != 0)
    {
        return 1 - abs(1 - (frac(cover * 0.5) * 2));
    }

    return saturate(cover);
}

// How much of the pixel at a place a pattern's sign covers: PaintPatternType.cs. The box is in its own units, as the cell and width are.
float CoverPattern(uint type, float2 at, float2 box, float cell, float width, float2 way, float pixels)
{
    float past;
    if (type == 0)
    {
        // Stripes, by how far across them.
        float across = dot(at, float2(-way.y, way.x)) / cell;
        past = (abs(frac(across) - 0.5) * cell) - (width * 0.5);
    }
    else if (type == 1)
    {
        float2 line2 = abs(frac((at / cell) + 0.5) - 0.5) * cell;
        past = min(line2.x, line2.y) - (width * 0.5);
    }
    else if (type == 2)
    {
        past = length((frac(at / cell) - 0.5) * cell) - width;
    }
    else if (type == 3)
    {
        // The nearer middle of two square lattices; its sides are half a cell away.
        const float2 Step = float2(1, 1.7320508);
        float2 place = at / cell;
        float2 first = ((frac(place / Step) - 0.5) * Step);
        float2 second = ((frac((place / Step) + 0.5) - 0.5) * Step);
        float2 from = abs(dot(first, first) < dot(second, second) ? first : second);
        float side = 0.5 - max(from.x, dot(from, float2(0.5, 0.8660254)));
        past = (side * cell) - (width * 0.5);
    }
    else
    {
        // Dots on a lattice turned by half a right angle, each as large as its own place says.
        const float Half = 0.70710678;
        float2 place = float2(at.x + at.y, at.y - at.x) * Half / cell;
        float2 middle = floor(place) + 0.5;
        float2 where = float2(middle.x - middle.y, middle.x + middle.y) * Half * cell;
        float reach = (abs(way.x) * box.x) + (abs(way.y) * box.y);
        float share = saturate((dot(where - (box * 0.5), way) / max(reach, 1e-6)) + 0.5);
        past = (length(place - middle) * cell) - (share * Half * cell);
    }

    return saturate(0.5 - (past * pixels));
}

// The colour of a gradient at a part of its box, of a picture or of a pattern, alpha not premultiplied.
float4 ReadFill(uint entry, float2 part, float4 slope, float2 halfSize)
{
    ByteAddressBuffer list = Buffers[Pass.List];
    uint fill = Pass.Fills + (entry * FillSize);
    uint4 head = list.Load<uint4>(fill);
    float4 way = list.Load<float4>(fill + 16);
    uint4 colors = list.Load<uint4>(fill + 32);
    if ((head.x & 3) == FillPicture)
    {
        Texture2D picture = Textures[NonUniformResourceIndex(head.y)];
        float2 whole2 = way.zw - way.xy;
        float2 at = way.xy + (whole2 * part);
        float4 color = picture.SampleGrad(Samplers[NonUniformResourceIndex(head.z)], at, slope.xy * whole2, slope.zw * whole2);
        if ((head.x & FillPremultipliedBit) != 0 && color.a > 0)
        {
            color.rgb /= color.a;
        }

        if ((head.x & FillSrgbBit) != 0)
        {
            color.rgb = LinearToSrgb(color.rgb);
        }

        return color * UnpackColor(colors.x);
    }

    if ((head.x & 3) == FillPattern)
    {
        float2 way2 = list.Load<float2>(fill + 48);
        float2 scale = halfSize * 2 / max(way.xy, 1e-6);
        float cover = CoverPattern(head.x >> PatternShift, part * way.xy, way.xy, way.z, way.w, way2, min(scale.x, scale.y));
        float4 sign = UnpackColor(colors.x);
        float4 behind = UnpackColor(colors.y);
        float alpha = lerp(behind.a, sign.a, cover);
        float3 color = lerp(behind.rgb * behind.a, sign.rgb * sign.a, cover);
        return float4(color / max(alpha, 1e-6), alpha);
    }

    float along;
    if ((head.x & 3) == 0)
    {
        float2 whole = way.zw - way.xy;
        along = dot(part - way.xy, whole) / max(dot(whole, whole), 1e-6);
    }
    else
    {
        along = length((part - way.xy) / max(way.zw, 1e-6));
    }

    float4 stops = list.Load<float4>(fill + 48);
    float3 steps = saturate((along - stops.xyz) / max(stops.yzw - stops.xyz, 1e-6));
    float4 mixed = lerp(UnpackColor(colors.x), UnpackColor(colors.y), steps.x);
    mixed = lerp(mixed, UnpackColor(colors.z), steps.y);
    return lerp(mixed, UnpackColor(colors.w), steps.z);
}

// What the shape shows at a place of its own, given as the vertices give it.
float4 PaintShape(VertexOutput input, float2 at, float2 part, float4 slope)
{
    float4 painted;
    if ((input.Kind & GlowBit) != 0)
    {
        float distance;
        float cover = 1;
        if ((input.Kind & OutlineBit) != 0)
        {
            distance = FindDistance(at, input.Outline.x, input.LineWidths.x / input.LineWidths.w) * input.LineWidths.w;
        }
        else
        {
            distance = FindDistance(at - input.LineWidths.yz, input.Half, input.Corners);
            cover = CoverBox(at, input.Half, input.Corners);
            if ((input.Kind & InsideBit) != 0)
            {
                distance = -distance;
            }
            else
            {
                cover = 1 - cover;
                float frame = input.LineWidths.w;
                if (frame > 0)
                {
                    // Light falls into the middle of a frame too.
                    distance = max(distance, -(distance + frame));
                    cover = max(cover, saturate(0.5 - frame - FindDistance(at, input.Half, input.Corners)));
                }
            }
        }

        // Less the further, and gently gone where it ends.
        float left = saturate(1 - (distance / max(input.LineWidths.x, 1)));
        float4 color = UnpackColor(input.Fill);
        float alpha = color.a * left * left * cover;
        painted = float4(color.rgb * alpha, alpha);
    }
    else if ((input.Kind & OutlineBit) != 0)
    {
        float cover = CoverOutline(at, input.Half, input.Rows, input.Outline.x, input.Outline.y);
        float4 color = UnpackColor(input.Fill);
        float alpha = color.a * cover;
        painted = float4(color.rgb * alpha, alpha);
    }
    else
    {
        float4 fill = UnpackColor(input.Fill);
        if ((input.Kind & EntryBit) != 0)
        {
            fill = ReadFill(input.Fill, part, slope, input.Half);
        }

        float outer = CoverBox(at, input.Half, input.Corners);
        painted = float4(fill.rgb, 1) * (fill.a * outer);
        if (any(input.LineWidths > 0))
        {
            // The box inside the line: its middle moves where two sides differ, its corners shrink with it.
            float4 widths = input.LineWidths;
            float2 innerHalf = input.Half - ((widths.xy + widths.zw) * 0.5);
            float2 innerAt = at - ((widths.xy - widths.zw) * 0.5);
            float4 corners = input.Corners;
            float4 thick = float4(max(widths.x, widths.y), max(widths.z, widths.y), max(widths.z, widths.w), max(widths.x, widths.w));
            float4 innerCorners = select(corners > 0, max(corners - thick, 0), min(corners + (thick * 0.58578644), 0));
            float inner = 0;
            if (innerHalf.x > 0 && innerHalf.y > 0)
            {
                inner = CoverBox(innerAt, innerHalf, innerCorners);
            }

            float4 color = UnpackColor(input.Line);
            float alpha = color.a * max(outer - inner, 0);
            painted = (painted * (1 - alpha)) + float4(color.rgb * alpha, alpha);
        }
    }

    return painted;
}

// What the clips an element lies in leave of a pixel; from the one that stays where it is on, it is not moved with the shapes.
float Cut(VertexOutput input, float2 pixel, uint stays)
{
    ByteAddressBuffer list = Buffers[Pass.List];
    float kept = input.Opacity;
    uint next = input.Clip & ((1u << WarpShift) - 1);
    while (next != 0)
    {
        if (next == stays)
        {
            pixel = input.Position.xy;
        }

        uint clip = Pass.Clips + ((next - 1) * ClipSize);
        float4 axes = list.Load<float4>(clip);
        float4 rest = list.Load<float4>(clip + 16);
        uint4 more = list.Load<uint4>(clip + 32);
        float2 at = (pixel.x * axes.xy) + (pixel.y * axes.zw) + rest.xy;
        kept *= CoverBox(at, rest.zw, UnpackHalves(more.xy));
        if (more.w != 0)
        {
            kept *= CoverCut(at, more.w, clip);
        }

        next = more.z;
    }

    return kept;
}

float4 PixelMain(VertexOutput input) : SV_Target
{
    // A place in the shape goes the same way with each pixel, so what a pixel farther would show is known.
    float4 slope = float4(ddx(input.Part), ddy(input.Part));
    return PaintShape(input, input.At, input.Part, slope) * Cut(input, input.Position.xy, 0);
}

// For a list with glitches or ripples in it.
float4 PixelWarpMain(VertexOutput input) : SV_Target
{
    float4 slope = float4(ddx(input.Part), ddy(input.Part));
    float4 step = float4(ddx(input.At), ddy(input.At));
    float2 pixel = input.Position.xy;
    uint warp = (input.Clip >> WarpShift) & WarpMask;
    if (warp == 0)
    {
        return PaintShape(input, input.At, input.Part, slope) * Cut(input, pixel, 0);
    }

    float2 moved;
    float split;
    float3 light;
    Warp(warp, pixel, moved, split, light);
    float2 at = input.At + (step.xy * moved.x) + (step.zw * moved.y);
    float2 part = input.Part + (slope.xy * moved.x) + (slope.zw * moved.y);
    float4 painted = PaintShape(input, at, part, slope);
    if (split > 0)
    {
        float4 left = PaintShape(input, at + (step.xy * split), part + (slope.xy * split), slope);
        float4 right = PaintShape(input, at - (step.xy * split), part - (slope.xy * split), slope);
        painted = float4(left.r, painted.g, right.b, max(painted.a, max(left.a, right.a)));
    }

    painted.rgb = min(painted.rgb + (light * painted.a), painted.a);
    uint stays = Buffers[Pass.List].Load(Pass.Warps + ((warp - 1) * WarpSize) + 40);
    return painted * Cut(input, pixel + moved, stays);
}
