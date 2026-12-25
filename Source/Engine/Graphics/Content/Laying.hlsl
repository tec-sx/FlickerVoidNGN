// What is laid over a surface where it is drawn: the layers of its coat (CoatPass.cs), then the decals whose boxes hold it
// (DecalPass.cs), the topmost last. There is one way for a painting to meet what lies beneath it, whatever laid it there: it hides
// the colour beneath or only stains it, fills the relief beneath as far as its material flattens it, stands on it with its own, and
// takes the light as itself where it covers half or more. Included with LAID defined, after SceneSurface.hlsl.

#pragma once

#include "Clusters.hlsl"
#include "Coat.hlsl"
#include "Decal.hlsl"

// How much the shape of a settling layer's own relief breaks its edge.
static const float OwnShape = 0.3;

// The least amount a settling layer wants before it shows at all.
static const float LeastHold = 0.03;

// A decal lies on what turns its way by this much (the cosine between them), wholly once it turns that much more.
static const float DecalFacing = 0.2;
static const float DecalFacingWhole = 0.25;

// The share of its box's half depth in which a decal fades out toward either end.
static const float DecalEnds = 0.25;

// A layer without uv in metres is laid from the way a surface faces most and from those it faces less than this much less, and of
// these the higher shows, by this many times twice as much for all of its relief.
static const float SideBand = 0.2;
static const float SideRise = 6;

// The steepest a layer's edge climbs, metres a metre, and how steep the broken side of a hole is.
static const float SteepestEdge = 2;
static const float HoleSide = 2.2;

// How much of its colour what a hole is broken in keeps on the broken side.
static const float BrokenShade = 0.82;

// What breaks out comes off in pieces no finer than this share of how deep the hole is.
static const float FinestPiece = 0.25;

// A surface as it is laid over: its colour, the alpha how much paint there is; how it climbs along itself, metres a metre, and how
// high it stands, a share of its relief, and how deep that is; its impasto, shade and hollow (Paint.hlsl), and the material it takes
// light as.
struct Ground
{
    float4 Color;
    float3 Rise;
    float Height;
    float Depth;
    float Impasto;
    float Shade;
    float Hollow;
    uint Material;
};

// How much a layer covers by how much of it there is: none of it nothing, and all of it all. Between, its edge follows its own relief
// and, as far as it settles, the relief beneath: it comes first where that is low, or with a settle under 0 where it is high.
float Covered(Material material, float amount, float height, float own)
{
    float hold = material.Settle >= 0 ? height : 1 - height;
    float wanted = clamp(lerp(0.5, hold, abs(material.Settle)) + (0.5 - own) * OwnShape, LeastHold, 1);
    return saturate((amount - wanted * (1 - material.Edge)) / material.Edge);
}

// The amounts a layer's edge lies between, whatever the reliefs: with no more than the first it covers nothing, and with the second
// all, so where there is that little of it or that much no relief needs to be asked.
float2 EdgeBand(Material material)
{
    float even = 0.5 - 0.5 * abs(material.Settle);
    float2 wanted = clamp(float2(even, 1 - even) + float2(-0.5, 0.5) * OwnShape, LeastHold, 1);
    return wanted * (1 - material.Edge) + float2(0, material.Edge);
}

// A decal covers by its picture's own edge, but as far as it settles.
float Settled(Material material, float amount, float height, float own)
{
    return lerp(amount, Covered(material, amount, height, own), abs(material.Settle));
}

// Keeps of a decal what a pixel holds of it that its box's rim cuts through. A stain lets the light through by that share, as if it lay
// that much thinner, so where two stains meet they are as dark as one and no line shows between them.
void CutAtRim(inout Paint paint, inout float cover, Material material, float share)
{
    float3 through = pow(max(1 - cover * (1 - paint.Color.rgb), 0), share);
    cover *= share;
    float3 stain = 1 - (1 - through) / max(cover, 1e-4);
    paint.Color.rgb = lerp(paint.Color.rgb, stain, material.Stain);
}

// What is left of the share beneath (impasto, shade, hollow) under a layer that leaves so much of its relief, with the layer's own over it.
float OverShare(float beneath, float left, float own, float cover)
{
    return 1 - (1 - beneath * left) * (1 - own * cover);
}

// Lays a painting in its own colours, its material's tint among them, over the ground.
void Lay(inout Ground ground, Paint paint, Material material, uint place, float cover)
{
    float3 color = paint.Color.rgb * lerp(1, ground.Color.rgb, material.Stain);
    float left = 1 - cover * material.Flatten;
    ground.Color.rgb = lerp(ground.Color.rgb, color, cover);
    ground.Color.a = lerp(ground.Color.a, 1, cover * (1 - material.Stain));
    ground.Rise = ground.Rise * left + paint.Rise * cover;
    ground.Height = lerp(paint.Height, ground.Height, left);
    ground.Depth = lerp(material.Relief != None ? material.ReliefDepth : 0, ground.Depth, left);
    ground.Impasto = OverShare(ground.Impasto, left, paint.Impasto, cover);
    ground.Shade = OverShare(ground.Shade, left, paint.Shade, cover);
    ground.Hollow = OverShare(ground.Hollow, left, paint.Hollow, cover);
    if (cover >= 0.5 && (material.Stain < 0.5 || material.Specular > 0))
    {
        ground.Material = place;
    }
}

// Where a pixel's surface is laid over: its place and how that changes over the screen, the place its view met deeper in its relief,
// the smooth normal and the way to the camera.
struct Place
{
    float3 Position;
    float3 PositionX;
    float3 PositionY;
    float3 Met;
    float3 Normal;
    float3 ToCamera;
};

// Lays a decal on the ground where the place is in its box. One seen through glass shows on both of its sides.
bool LayDecal(FrameData frame, Decal decal, SamplerState sampler, Place place, bool bothSides, inout Ground ground)
{
    float3 box = ToDecal(decal, place.Position);
    float3 met = ToDecal(decal, place.Met);
    float2 boxX = float2(dot(place.PositionX, decal.X.xyz), dot(place.PositionX, decal.Y.xyz));
    float2 boxY = float2(dot(place.PositionY, decal.X.xyz), dot(place.PositionY, decal.Y.xyz));
    float3 wide = float3(abs(boxX) + abs(boxY), 0);
    float facing = dot(place.Normal, normalize(decal.Z.xyz));
    if (bothSides)
    {
        facing = abs(facing);
    }

    if (any(min(box, met) > 0.5 + wide) || any(max(box, met) < -0.5 - wide) || facing <= DecalFacing)
    {
        return false;
    }

    // Thin paint lies in the relief, where the view met it, and what fills the relief on top of it.
    Material material = LoadMaterial(frame, decal.Material);
    box = lerp(met, box, material.Flatten);
    float2 sides = saturate((0.5 - abs(box.xy)) / max(wide.xy, 1e-6) + 0.5);
    float ends = saturate((0.5 - abs(box.z)) / (0.5 * DecalEnds));
    float rim = sides.x * sides.y;
    float share = decal.Opacity * ends * saturate((facing - DecalFacing) / DecalFacingWhole);
    if (rim * share <= 0)
    {
        return false;
    }

    Lie lie;
    lie.Uv = float2(box.x + 0.5, 0.5 - box.y) * decal.Tiling;
    lie.UvX = float2(boxX.x, -boxX.y) * decal.Tiling;
    lie.UvY = float2(boxY.x, -boxY.y) * decal.Tiling;
    float3 alongU = decal.X.xyz * decal.Tiling.x;
    float3 alongV = decal.Y.xyz * -decal.Tiling.y;
    lie.AlongU = alongU - place.Normal * dot(alongU, place.Normal);
    lie.AlongV = alongV - place.Normal * dot(alongV, place.Normal);
    if (material.Texture != None)
    {
        // A picture repeats, so by its rim it would blend with its other side: it is read a pixel or half a texel in from there.
        float width;
        float height;
        PICTURE(material.Texture).GetDimensions(width, height);
        float2 inset = min(max(abs(lie.UvX) + abs(lie.UvY), 0.5 / float2(width, height)), 0.5 * decal.Tiling);
        lie.Uv = clamp(lie.Uv, inset, decal.Tiling - inset);
    }

    Paint paint = ReadPaint(frame, material, sampler, lie, place.ToCamera, place.Normal, true);
    if (paint.Color.a <= 0)
    {
        return false;
    }

    if (decal.Premultiplied)
    {
        paint.Color.rgb /= max(paint.Color.a, 1e-3);
    }

    paint.Color.rgb *= material.Tint;
    float cover = Settled(material, paint.Color.a * share, ground.Height, paint.Height);
    if (rim < 1)
    {
        CutAtRim(paint, cover, material, rim);
    }

    Lay(ground, paint, material, decal.Material, cover);
    return true;
}

// How a layer's picture lies on what faces one of the six ways of the coat's thing: by the thing's own metres, upright on what stands,
// and on what lies as it is seen from the thing's front.
Lie LieOnSide(Coat coat, uint side, float3 cells, Place place, float scale)
{
    static const float3 Rights[6] = { float3(0, 0, -1), float3(0, 0, 1), float3(1, 0, 0), float3(1, 0, 0), float3(1, 0, 0), float3(-1, 0, 0) };
    static const float3 Downs[6] = { float3(0, -1, 0), float3(0, -1, 0), float3(0, 0, 1), float3(0, 0, -1), float3(0, -1, 0), float3(0, -1, 0) };
    float3 right = Rights[side] * coat.Cell * scale;
    float3 down = Downs[side] * coat.Cell * scale;
    float3 alongU = right.x * coat.X.xyz + right.y * coat.Y.xyz + right.z * coat.Z.xyz;
    float3 alongV = down.x * coat.X.xyz + down.y * coat.Y.xyz + down.z * coat.Z.xyz;
    Lie lie;
    lie.Uv = float2(dot(cells, right), dot(cells, down));
    lie.UvX = float2(dot(place.PositionX, alongU), dot(place.PositionX, alongV));
    lie.UvY = float2(dot(place.PositionY, alongU), dot(place.PositionY, alongV));
    lie.AlongU = alongU - place.Normal * dot(alongU, place.Normal);
    lie.AlongV = alongV - place.Normal * dot(alongV, place.Normal);
    return lie;
}

// What a coat's layers lie on at a pixel: the place in the thing's cells where the surface is and where the view met its relief, the
// way it faces there and the axis it faces along most, the share of the picture from each axis, and, for a mesh whose uv counts its
// metres, how its uv lies there, which the layers' pictures lie by too.
struct Wall
{
    float3 Cells;
    float3 Met;
    float3 Facing;
    uint Axis;
    float3 Shares;
    bool Metric;
    Lie Mesh;
    float2 MeshMet;
};

Lie LieOnWall(Coat coat, Wall wall, Place place, Material material, uint axis)
{
    if (wall.Metric)
    {
        Lie lie = wall.Mesh;
        lie.Uv = lerp(wall.MeshMet, lie.Uv, material.Flatten) * material.TextureScale;
        lie.UvX *= material.TextureScale;
        lie.UvY *= material.TextureScale;
        lie.AlongU *= material.TextureScale;
        lie.AlongV *= material.TextureScale;
        return lie;
    }

    uint side = axis * 2 + (wall.Facing[axis] < 0 ? 1 : 0);
    return LieOnSide(coat, side, lerp(wall.Met, wall.Cells, material.Flatten), place, material.TextureScale);
}

// Reads a layer's painting so far along the surface from the place. Where a thing's round corner faces two ways or three, it is read
// from each, and the higher shows, so that shapes meet there and don't fade into each other.
Paint ReadLayer(FrameData frame, Coat coat, Wall wall, Place place, Material material, SamplerState sampler, float3 slide)
{
    Paint paint = (Paint)0;
    float total = 0;
    uint looks = wall.Metric ? 1 : 3;
    [loop]
    for (uint axis = 0; axis < looks; axis++)
    {
        float share = wall.Metric ? 1 : wall.Shares[axis];
        if (share <= 0)
        {
            continue;
        }

        Lie lie = LieOnWall(coat, wall, place, material, axis);
        lie.Uv += Slide(lie, slide);
        Paint look = ReadPaint(frame, material, sampler, lie, place.ToCamera, place.Normal, false);
        share *= exp2(look.Height * SideRise);
        total += share;
        paint.Color += look.Color * share;
        paint.Rise += look.Rise * share;
        paint.Height += look.Height * share;
        paint.Impasto += look.Impasto * share;
        paint.Shade += look.Shade * share;
        paint.Hollow += look.Hollow * share;
    }

    paint.Color /= total;
    paint.Rise /= total;
    paint.Height /= total;
    paint.Impasto /= total;
    paint.Shade /= total;
    paint.Hollow /= total;
    return paint;
}

// The height of a material's relief where a painting lies, so far along the surface from the place, read so many pixels wide.
float HeightAt(Material material, SamplerState sampler, Lie lie, float3 slide, float wide)
{
    if (material.Relief == None)
    {
        return 0.5;
    }

    return PICTURE(material.Relief).SampleGrad(sampler, lie.Uv + Slide(lie, slide), lie.UvX * wide, lie.UvY * wide).r;
}

// How far a layer that lies deeper opens the ground so far along the surface from the place, by how much of the layer there is there.
float Opened(Material material, float amount, Lie lie, Material base, Lie baseLie, SamplerState sampler, float3 slide, float wide)
{
    float2 band = EdgeBand(material);
    if (amount <= band.x || amount >= band.y)
    {
        return amount >= band.y ? 1 : 0;
    }

    float height = HeightAt(base, sampler, baseLie, slide, wide);
    float own = HeightAt(material, sampler, lie, slide, wide);
    return Covered(material, amount, height, own);
}

// The same where how much there is has to be read first.
float OpenAt(Coat coat, Wall wall, Material material, Lie lie, Material base, Lie baseLie, SamplerState sampler, uint number, float3 slide, float wide)
{
    Amounts amounts;
    if (!ReadAmounts(coat, wall.Cells + ToCellsAlong(coat, slide), wall.Axis, wall.Facing[wall.Axis] < 0, amounts))
    {
        return 0;
    }

    return Opened(material, AmountOf(amounts, number), lie, base, baseLie, sampler, slide, wide);
}

// Lays the layers of a draw's coat on its ground where they were painted, the lowest first; false where there is none.
bool LayCoat(FrameData frame, Coat coat, Wall wall, Place place, Material base, Lie baseLie, SamplerState sampler, inout Ground ground)
{
    Amounts amounts;
    if (!ReadAmounts(coat, wall.Cells, wall.Axis, wall.Facing[wall.Axis] < 0, amounts))
    {
        return false;
    }

    ByteAddressBuffer rows = Buffers[frame.Buffer];
    float3 toSun = -normalize(frame.SunDirection);
    float up = dot(place.Normal, toSun);
    float pixel = max(length(place.PositionX), length(place.PositionY));
    bool laid = false;
    [loop]
    for (uint channel = 0; channel < 4; channel++)
    {
        float amount = amounts.Here[channel];
        uint number = (amounts.Layers >> (channel * 4)) & 0xF;
        uint at = LayerMaterial(rows, coat, number);
        if (amount <= 0 || at == NoLayer)
        {
            continue;
        }

        Material material = LoadMaterial(frame, at);
        float3 grow = coat.X.xyz * amounts.GrowX[channel] + coat.Y.xyz * amounts.GrowY[channel] + coat.Z.xyz * amounts.GrowZ[channel];
        grow -= place.Normal * dot(grow, place.Normal);

        // Its edge is never sharper than the pixels show.
        float pixelGrow = abs(dot(grow, place.PositionX)) + abs(dot(grow, place.PositionY));
        material.Edge = clamp(pixelGrow, material.Edge, 1);
        if (amount <= EdgeBand(material).x)
        {
            continue;
        }

        // What lies deeper is seen through the hole it makes: the view goes on down to its floor, and where the ground beside the hole
        // comes before that, it ends on the broken side. One less than half a pixel deep has neither.
        float deep = -material.Thickness;
        bool hole = deep > 0.5 * pixel;
        float3 slide = 0;
        float cover = 0;
        float floorShare = 1;
        float light = 1;
        if (material.Thickness < 0)
        {
            material.Flatten = 1;
        }

        Lie lie = LieOnWall(coat, wall, place, material, wall.Axis);
        if (hole)
        {
            float wide = max(FinestPiece * deep / pixel, 1);
            cover = Opened(material, amount, lie, base, baseLie, sampler, 0, wide);
            if (cover <= 0)
            {
                continue;
            }

            slide = (place.Normal * dot(place.ToCamera, place.Normal) - place.ToCamera) / max(dot(place.Normal, place.ToCamera), LeastFacing) * deep;
            floorShare = OpenAt(coat, wall, material, lie, base, baseLie, sampler, number, slide, wide);
            if (up > 0.02)
            {
                light = OpenAt(coat, wall, material, lie, base, baseLie, sampler, number, slide + (toSun - place.Normal * up) / up * deep, wide);
            }
        }

        Paint paint = ReadLayer(frame, coat, wall, place, material, sampler, slide);
        paint.Color.rgb *= material.Tint;
        if (!hole)
        {
            cover = Covered(material, amount * paint.Color.a, ground.Height, paint.Height);
            if (cover <= 0)
            {
                continue;
            }
        }

        // How the cover grows along the surface, a metre, at the layer's edge: as the amount does and as the reliefs fall that hold it off.
        float3 wanted = -OwnShape * paint.Rise / max(material.ReliefDepth, 1e-4);
        if (ground.Depth > 0)
        {
            wanted += material.Settle * ground.Rise / ground.Depth;
        }

        float3 climb = (grow - wanted * (1 - material.Edge)) / material.Edge;
        float edge = 4 * cover * (1 - cover);
        if (hole)
        {
            float away = max(amount - 0.5, 0) / max(length(grow), 1e-3);
            paint.Hollow = OverShare(paint.Hollow, 1, 0.55 * (1 - saturate(away / (deep * 1.5))), 1);
            paint.Shade = OverShare(paint.Shade, 1, 1 - light, 1);
            float side = 1 - floorShare;
            paint.Color.rgb = lerp(paint.Color.rgb, ground.Color.rgb * BrokenShade, side);
            paint.Rise = lerp(paint.Rise, -climb / max(length(climb), 1e-3) * HoleSide, side);
            paint.Shade *= floorShare;
            paint.Hollow *= floorShare;
            at = floorShare < 0.5 ? ground.Material : at;
        }

        Lay(ground, paint, material, at, cover);
        if (material.Thickness > 0)
        {
            float3 rim = climb * material.Thickness * 1.5 * edge;
            ground.Rise += rim * min(1, SteepestEdge / max(length(rim), 1e-6));
            ground.Hollow = OverShare(ground.Hollow, 1, 0.55 * edge * saturate(material.Thickness * 40), 1);
        }

        laid = true;
    }

    return laid;
}

// Finds how a coat's layers lie on the surface at a pixel.
Wall FindWall(Coat coat, VertexOutput input, Draw draw, Surface surface, Place place)
{
    Wall wall;
    wall.Cells = ToCells(coat, place.Position);
    wall.Met = ToCells(coat, place.Met);
    wall.Facing = FacingOf(coat, place.Normal);
    wall.Axis = AxisOf(wall.Facing);
    float3 size = abs(wall.Facing);
    wall.Shares = saturate(1 - (size[wall.Axis] - size) / SideBand);
    wall.Metric = (draw.Flags & FlagMetricUv) != 0;
    wall.Mesh.Uv = input.Uv;
    wall.Mesh.UvX = surface.UvX;
    wall.Mesh.UvY = surface.UvY;
    FindAlong(wall.Mesh, place.PositionX, place.PositionY, place.Normal);
    wall.MeshMet = surface.Uv;
    return wall;
}

// Lays over a draw's surface what lies on it and returns the material it takes light as, by its place. A surface nothing lies on
// stays as it was to the bit.
uint LayOnSurface(FrameData frame, VertexOutput input, Draw draw, Material material, bool front, bool bothSides, inout Surface surface)
{
    Place place;
    place.Position = input.WorldPosition;
    place.PositionX = ddx(input.WorldPosition);
    place.PositionY = ddy(input.WorldPosition);
    uint2 range = 0;
    if (draw.Carrier != None && frame.DecalClusters != None)
    {
        uint cluster = FindCluster(frame, input.Position.xy, input.WorldPosition);
        range = Buffers[frame.DecalClusters].Load<uint2>(cluster * 8);
    }

    if (range.y == 0 && draw.Coat == None)
    {
        return draw.Material;
    }

    place.ToCamera = ToCamera(frame, input.WorldPosition);
    place.Met = input.WorldPosition - place.ToCamera * surface.Reach;
    place.Normal = normalize(front ? input.Normal : -input.Normal);
    if (surface.KeepsNormal)
    {
        place.Normal = surface.Normal;
    }

    SamplerState sampler = Samplers[draw.Sampler];
    bool raised = material.Texture != None && material.Relief != None;
    Ground ground;
    ground.Color = surface.Albedo;
    ground.Rise = place.Normal - surface.Normal / max(dot(surface.Normal, place.Normal), 0.1);
    ground.Height = surface.Height;
    ground.Depth = raised ? material.ReliefDepth : 0;
    ground.Impasto = surface.Impasto;
    ground.Shade = surface.Shade;
    ground.Hollow = surface.Hollow;
    ground.Material = draw.Material;
    ByteAddressBuffer rows = Buffers[frame.Buffer];
    bool laid = false;
    if (draw.Coat != None)
    {
        Coat coat = LoadCoat(rows, frame.CoatsOffset, draw.Coat);
        Wall wall = FindWall(coat, input, draw, surface, place);
        Material base = material;
        base.Relief = raised ? material.Relief : None;
        Lie baseLie = wall.Mesh;
        baseLie.Uv *= material.TextureScale;
        baseLie.UvX *= material.TextureScale;
        baseLie.UvY *= material.TextureScale;
        baseLie.AlongU *= material.TextureScale;
        baseLie.AlongV *= material.TextureScale;
        if (bothSides)
        {
            // Paint on glass is seen through it from behind too, beneath what is painted on this side of it.
            wall.Facing = -wall.Facing;
            laid = LayCoat(frame, coat, wall, place, base, baseLie, sampler, ground);
            wall.Facing = -wall.Facing;
        }

        laid = LayCoat(frame, coat, wall, place, base, baseLie, sampler, ground) || laid;
    }

    for (uint under = range.y; under > 0; under--)
    {
        uint number = Buffers[frame.DecalClusters].Load<uint>(DecalListsOffset + (range.x + under - 1) * 4);
        Decal decal = LoadDecal(rows, frame.DecalsOffset, number);
        if (decal.Carrier == draw.Carrier && LayDecal(frame, decal, sampler, place, bothSides, ground))
        {
            laid = true;
        }
    }

    if (!laid)
    {
        return draw.Material;
    }

    surface.Albedo = ground.Color;
    surface.Normal = normalize(place.Normal - ground.Rise);
    surface.Impasto = ground.Impasto;
    surface.Shade = ground.Shade;
    surface.Hollow = ground.Hollow;
    return ground.Material;
}
