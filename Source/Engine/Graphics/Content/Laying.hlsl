// What is laid over a surface where it is drawn: the decals whose boxes hold it (DecalPass.cs), the topmost last. There is one way
// for a painting to meet what lies beneath it, whatever laid it there: it hides the colour beneath or only stains it, fills the
// relief beneath as far as its material flattens it, stands on it with its own, and takes the light as itself where it covers half
// or more. Included with LAID defined, after SceneSurface.hlsl.

#pragma once

#include "Clusters.hlsl"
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

// A surface as it is laid over: its colour, the alpha how much paint there is; how it climbs along itself, metres a metre, and how
// high it stands, a share of its relief; its impasto, shade and hollow (Paint.hlsl), and the material it takes light as.
struct Ground
{
    float4 Color;
    float3 Rise;
    float Height;
    float Impasto;
    float Shade;
    float Hollow;
    uint Material;
};

// How much a layer covers by how much of it there is. One that settles comes first where the surface is low, or with a settle
// under 0 where it is high, and its edge follows the relief beneath and its own.
float Settled(Material material, float amount, float height, float own)
{
    float settle = abs(material.Settle);
    float hold = material.Settle >= 0 ? height : 1 - height;
    float wanted = clamp(lerp(0.5, hold, settle) + (0.5 - own) * OwnShape, LeastHold, 1);
    float covered = saturate((amount - wanted * (1 - material.Edge)) / material.Edge);
    return lerp(amount, covered, settle);
}

// What is left of the share beneath (impasto, shade, hollow) under a layer that leaves so much of its relief, with the layer's own over it.
float OverShare(float beneath, float left, float own, float cover)
{
    return 1 - (1 - beneath * left) * (1 - own * cover);
}

void Lay(inout Ground ground, Paint paint, Material material, uint place, float cover)
{
    float3 color = paint.Color.rgb * material.Tint * lerp(1, ground.Color.rgb, material.Stain);
    float left = 1 - cover * material.Flatten;
    ground.Color.rgb = lerp(ground.Color.rgb, color, cover);
    ground.Color.a = lerp(ground.Color.a, 1, cover * (1 - material.Stain));
    ground.Rise = ground.Rise * left + paint.Rise * cover;
    ground.Height = lerp(paint.Height, ground.Height, left);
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
    float share = decal.Opacity * sides.x * sides.y * ends * saturate((facing - DecalFacing) / DecalFacingWhole);
    if (share <= 0)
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
        float2 rim = min(max(abs(lie.UvX) + abs(lie.UvY), 0.5 / float2(width, height)), 0.5 * decal.Tiling);
        lie.Uv = clamp(lie.Uv, rim, decal.Tiling - rim);
    }

    Paint paint = ReadPaint(frame, material, sampler, lie, place.ToCamera, place.Normal);
    float cover = Settled(material, paint.Color.a * share, ground.Height, paint.Height);
    Lay(ground, paint, material, decal.Material, cover);
    return true;
}

// Lays over a draw's surface what lies on it and returns the material it takes light as, by its place. A surface nothing lies on
// stays as it was to the bit.
uint LayOnSurface(FrameData frame, VertexOutput input, Draw draw, bool front, bool bothSides, inout Surface surface)
{
    Place place;
    place.Position = input.WorldPosition;
    place.PositionX = ddx(input.WorldPosition);
    place.PositionY = ddy(input.WorldPosition);
    if (draw.Carrier == None || frame.DecalClusters == None)
    {
        return draw.Material;
    }

    ByteAddressBuffer clusters = Buffers[frame.DecalClusters];
    uint cluster = FindCluster(frame, input.Position.xy, input.WorldPosition);
    uint2 range = clusters.Load<uint2>(cluster * 8);
    if (range.y == 0)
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

    Ground ground;
    ground.Color = surface.Albedo;
    ground.Rise = place.Normal - surface.Normal / max(dot(surface.Normal, place.Normal), 0.1);
    ground.Height = surface.Height;
    ground.Impasto = surface.Impasto;
    ground.Shade = surface.Shade;
    ground.Hollow = surface.Hollow;
    ground.Material = draw.Material;
    ByteAddressBuffer rows = Buffers[frame.Buffer];
    bool laid = false;
    for (uint under = range.y; under > 0; under--)
    {
        uint number = clusters.Load<uint>(DecalListsOffset + (range.x + under - 1) * 4);
        Decal decal = LoadDecal(rows, frame.DecalsOffset, number);
        if (decal.Carrier == draw.Carrier && LayDecal(frame, decal, Samplers[draw.Sampler], place, bothSides, ground))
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
