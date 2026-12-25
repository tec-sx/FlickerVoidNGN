// What the eye sees of a material's painting at a place of a surface: its colour, how its relief tilts the light and how thick it
// stands. One reader for a surface's own material and for what is laid over it. With LAID defined, as in the shader draws take that
// have more to them than a flat painting, the relief's height is seen as depth too (parallax): the view goes on down into it, and it
// keeps some of the sun and of the light around off itself. Without, the reader holds none of that and costs nothing for it.

#pragma once

#include "Frame.hlsl"
#include "Material.hlsl"

#ifdef LAID
// Neighbouring pixels may read different materials.
#define PICTURE(index) Textures[NonUniformResourceIndex(index)]
#else
#define PICTURE(index) Textures[index]
#endif

// The relief's height (a share of the painting's impasto range) at which paint stands thick enough to hide the canvas.
static const float ImpastoCover = 0.1;

// The least a surface counts as facing the view: seen flatter than that, its relief would stretch without end.
static const float LeastFacing = 0.15;

// The most steps the view takes down into a relief, and the light up out of it.
static const int MostSteps = 32;
static const int MostShadeSteps = 16;

// How a painting lies on a surface at a pixel: the uv there, how it changes over the screen, and how u and v grow along the surface,
// a metre.
struct Lie
{
    float2 Uv;
    float2 UvX;
    float2 UvY;
    float3 AlongU;
    float3 AlongV;
};

// What a painting shows at a place: its colour, its alpha how much paint there is; how its relief climbs along the surface, metres a
// metre, and how high it stands there, a share of its depth; its impasto (1 where the paint hides the canvas); how much of the sun
// and of the light around its own relief keeps off it; and how far along the uv, and how many metres on past the surface, the view
// went to get there.
struct Paint
{
    float4 Color;
    float3 Rise;
    float Height;
    float Impasto;
    float Shade;
    float Hollow;
    float2 Slid;
    float Reach;
};

// Works out how u and v grow along a mesh's surface from how its uv and its place change over the screen, so no tangents are needed
// (Mikkelsen 2020, "Surface Gradient-Based Bump Mapping Framework"). A face seen edge on has no width to tell it by and stays flat.
void FindAlong(inout Lie lie, float3 positionX, float3 positionY, float3 normal)
{
    float3 acrossY = cross(positionY, normal);
    float3 acrossX = cross(normal, positionX);
    float determinant = dot(positionX, acrossY);
    float share = abs(determinant) > 1e-14 ? 1 / determinant : 0;
    lie.AlongU = (lie.UvX.x * acrossY + lie.UvY.x * acrossX) * share;
    lie.AlongV = (lie.UvX.y * acrossY + lie.UvY.y * acrossX) * share;
}

// How far the uv moves for a way along the surface, in metres.
float2 Slide(Lie lie, float3 way)
{
    return float2(dot(way, lie.AlongU), dot(way, lie.AlongV));
}

// The colour of the palette's row at the paint's brightness, read the way it looks (sRGB), the darkest at the row's start; the two
// nearest texels are blended, as the palette is uncompressed.
float3 PaletteColor(Material material, float3 paint)
{
    Texture2D palette = PICTURE(material.Palette);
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

#ifdef LAID

// How deep a view meets the relief, a share of its depth, on its way down from the top through the uv it crosses until the bottom:
// about as many steps as it crosses texels, then between the last two by how far off each was (Tatarchuk 2006, "Dynamic Parallax
// Occlusion Mapping with Approximate Soft Shadows").
float MeetRelief(Texture2D relief, SamplerState sampler, float2 uv, float2 across, float level, float texels)
{
    float over = 1 - relief.SampleLevel(sampler, uv, level).r;
    if (over <= 0 || texels < 0.5)
    {
        return over;
    }

    int steps = clamp(int(ceil(texels * 0.75)), 2, MostSteps);
    float share = 1.0 / steps;
    for (int index = 1; index <= steps; index++)
    {
        float deep = index * share;
        float now = 1 - deep - relief.SampleLevel(sampler, uv + across * deep, level).r;
        if (now <= 0)
        {
            return deep - share * now / (now - over);
        }

        over = now;
    }

    return 1;
}

// How much of a light the relief keeps off a place in it, from the light's way up out of it through the uv it crosses: the highest
// that stands over that way, softer the farther off it is (the same source).
float ShadeRelief(Texture2D relief, SamplerState sampler, float2 uv, float2 across, float level, float texels, float own)
{
    float room = 1 - own;
    if (room < 0.02)
    {
        return 0;
    }

    int steps = clamp(int(ceil(texels * room)), 4, MostShadeSteps);
    float shade = 0;
    for (int index = 1; index <= steps; index++)
    {
        // Nearer together where the shadow is sharp.
        float along = float(index) / (steps + 1);
        float up = along * sqrt(along) * room;
        float there = relief.SampleLevel(sampler, uv + across * up, level).r;
        shade = max(shade, (there - own - up) / (up * 0.4 + 0.04));
    }

    return saturate(shade);
}

#endif

// Reads the material's painting where it lies at a pixel whose surface faces along the normal, seen from the way toCamera. A
// picture's implicit derivatives need every pixel of a quad to read it, so the plain reader asks no question before it. A sparse one
// is mostly empty, as leaves and writing are, and where it is no more than that is read.
Paint ReadPaint(FrameData frame, Material material, SamplerState sampler, Lie lie, float3 toCamera, float3 normal, bool sparse)
{
    Paint paint = (Paint)0;
    paint.Height = 0.5;
#ifdef LAID
    // What is laid over a surface may be of its tint alone. A picture that its relief moves is read once it is known how far.
    paint.Color = 1;
    bool pictured = material.Texture != None;
    bool moved = material.Relief != None && material.Parallax * frame.Parallax > 0;
    if (pictured && !moved)
    {
        paint.Color = PICTURE(material.Texture).SampleGrad(sampler, lie.Uv, lie.UvX, lie.UvY);
        if (sparse && paint.Color.a <= 0)
        {
            return paint;
        }
    }
#endif

    if (material.Relief != None)
    {
        Texture2D relief = PICTURE(material.Relief);
        float width;
        float height;
        relief.GetDimensions(width, height);
        float2 size = float2(width, height);
        float2 texelsX = lie.UvX * size;
        float2 texelsY = lie.UvY * size;
        float level = max(0.5 * log2(max(dot(texelsX, texelsX), dot(texelsY, texelsY))), 0);
        float texel = exp2(level);
        float2 step = texel / size;

#ifdef LAID
        // A relief less than half a texel deep, as from far away, shows no depth.
        float deep = material.ReliefDepth * material.Parallax * frame.Parallax;
        float texelsAMetre = length(lie.AlongU) * size.x / texel;
        if (deep * texelsAMetre > 0.5)
        {
            float through = deep / max(dot(normal, toCamera), LeastFacing);
            float2 across = Slide(lie, -toCamera) * through;
            float reach = MeetRelief(relief, sampler, lie.Uv, across, level, length(across / step));
            paint.Slid = across * reach;
            paint.Reach = through * reach;
            lie.Uv += paint.Slid;
            float own = relief.SampleLevel(sampler, lie.Uv, level).r;
            float3 toSun = -normalize(frame.SunDirection);
            float up = dot(normal, toSun);
            if (up > 0.02)
            {
                float2 toward = Slide(lie, toSun) * deep / up;
                paint.Shade = ShadeRelief(relief, sampler, lie.Uv, toward, level, length(toward / step), own);
            }

            // The height around, over about 12 texels: how much of the sky it hides goes by how steep it climbs to it.
            float around = 0.5 * (relief.SampleLevel(sampler, lie.Uv, level + 3).r + relief.SampleLevel(sampler, lie.Uv, level + 4.5).r);
            paint.Hollow = saturate(1.6 * deep * max(around - own, 0) / max(12 / texelsAMetre, 0.004));
        }
#endif

        float left = relief.SampleLevel(sampler, lie.Uv - float2(step.x, 0), level).r;
        float right = relief.SampleLevel(sampler, lie.Uv + float2(step.x, 0), level).r;
        float above = relief.SampleLevel(sampler, lie.Uv - float2(0, step.y), level).r;
        float below = relief.SampleLevel(sampler, lie.Uv + float2(0, step.y), level).r;
        float centre = relief.SampleLevel(sampler, lie.Uv, level).r;
        float2 slope = float2(right - left, below - above) / (2 * step) * material.ReliefDepth;
        paint.Rise = slope.x * lie.AlongU + slope.y * lie.AlongV;
        paint.Height = centre;
        paint.Impasto = saturate(centre / ImpastoCover);
    }

#ifdef LAID
    if (pictured && moved)
    {
        paint.Color = PICTURE(material.Texture).SampleGrad(sampler, lie.Uv, lie.UvX, lie.UvY);
    }
#else
    paint.Color = PICTURE(material.Texture).Sample(sampler, lie.Uv);
#endif
    if (material.Palette != None)
    {
        paint.Color.rgb = PaletteColor(material, paint.Color.rgb);
    }

    return paint;
}
