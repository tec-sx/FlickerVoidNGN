// Draws the quads of a draw list into the interface's texture. Each quad (96 bytes) and each placement (48 bytes) is read from a
// bindless buffer: six vertices per quad, its rectangle moved into the window by its placement's transform. Boxes, ellipses,
// polygons and lines are worked out per pixel from their distance to the shape, so their edges stay smooth at any scale or turn;
// glyphs read their coverage from the glyph atlas and images their texels. Colours are display (sRGB) values blended with
// premultiplied alpha, as Skia blends them, and the result is blended over the scene by GameUi.hlsl.

Texture2D Textures[] : register(t0, space1);
ByteAddressBuffer Buffers[] : register(t0, space2);
SamplerState Samplers[] : register(s0, space3);

struct UiCanvasConstants
{
    float2 Scale;
    float2 Translate;
    uint Quads;
    uint Placements;
    uint ClampSampler;
    uint WrapSampler;
};

[[vk::push_constant]] ConstantBuffer<UiCanvasConstants> Canvas : register(b0, space0);

static const uint QuadStride = 96;
static const uint PlacementStride = 48;

static const uint KindBox = 1;
static const uint KindEllipse = 2;
static const uint KindPolygon = 3;
static const uint KindLine = 4;
static const uint KindGlyph = 5;
static const uint KindImage = 6;

static const uint FlagTiled = 0x100;
static const uint FlagMask = 0x200;
static const uint FlagSrgbTexture = 0x400;

static const uint ClipRectangle = 1;
static const uint ClipEllipse = 2;

struct Quad
{
    float4 Rect;
    float4 Shape0;
    float4 Shape1;
    float4 Uv;
    uint Fill;
    uint Stroke;
    uint Texture;
    uint Placement;
    uint Kind;
    float StrokeWidth;
};

struct Placement
{
    float2 Row0;
    float2 Row1;
    float2 Translation;
    float Opacity;
    uint Clip;
    float4 ClipRect;
};

struct VertexOutput
{
    float4 Position : SV_Position;
    float2 Local : TEXCOORD0;
    nointerpolation uint Quad : TEXCOORD1;
};

Quad LoadQuad(uint index)
{
    ByteAddressBuffer quads = Buffers[Canvas.Quads];
    uint offset = index * QuadStride;
    Quad quad;
    quad.Rect = quads.Load<float4>(offset);
    quad.Shape0 = quads.Load<float4>(offset + 16);
    quad.Shape1 = quads.Load<float4>(offset + 32);
    quad.Uv = quads.Load<float4>(offset + 48);
    quad.Fill = quads.Load<uint>(offset + 64);
    quad.Stroke = quads.Load<uint>(offset + 68);
    quad.Texture = quads.Load<uint>(offset + 72);
    quad.Placement = quads.Load<uint>(offset + 76);
    quad.Kind = quads.Load<uint>(offset + 80);
    quad.StrokeWidth = quads.Load<float>(offset + 84);
    return quad;
}

Placement LoadPlacement(uint index)
{
    ByteAddressBuffer placements = Buffers[Canvas.Placements];
    uint offset = index * PlacementStride;
    Placement placement;
    placement.Row0 = placements.Load<float2>(offset);
    placement.Row1 = placements.Load<float2>(offset + 8);
    placement.Translation = placements.Load<float2>(offset + 16);
    placement.Opacity = placements.Load<float>(offset + 24);
    placement.Clip = placements.Load<uint>(offset + 28);
    placement.ClipRect = placements.Load<float4>(offset + 32);
    return placement;
}

// Colours are packed R, G, B, A from the lowest byte, straight alpha; the result is premultiplied.
float4 Unpack(uint packed)
{
    float4 color = float4(packed & 255, (packed >> 8) & 255, (packed >> 16) & 255, packed >> 24) / 255.0;
    return float4(color.rgb * color.a, color.a);
}

float3 LinearToSrgb(float3 color)
{
    float3 low = color * 12.92;
    float3 high = (1.055 * pow(color, 1 / 2.4)) - 0.055;
    return lerp(low, high, step(0.0031308, color));
}

bool UsesDistance(uint kind)
{
    return kind == KindBox || kind == KindEllipse || kind == KindPolygon || kind == KindLine;
}

VertexOutput VertexMain(uint vertexId : SV_VertexID)
{
    static const uint2 Corners[6] = { uint2(0, 0), uint2(1, 0), uint2(0, 1), uint2(0, 1), uint2(1, 0), uint2(1, 1) };
    uint index = vertexId / 6;
    uint2 corner = Corners[vertexId % 6];
    Quad quad = LoadQuad(index);
    Placement placement = LoadPlacement(quad.Placement);

    // Shapes worked out from their distance get a pixel around them for their smoothed edge.
    float margin = UsesDistance(quad.Kind & 255) ? 1.0 : 0.0;
    float2 low = quad.Rect.xy - margin;
    float2 high = quad.Rect.xy + quad.Rect.zw + margin;
    float2 local = lerp(low, high, float2(corner));
    float2 screen = (local.x * placement.Row0) + (local.y * placement.Row1) + placement.Translation;

    VertexOutput output;
    output.Position = float4((screen * Canvas.Scale) + Canvas.Translate, 0, 1);
    output.Local = local;
    output.Quad = index;
    return output;
}

// The distance to a box whose corners are round (a positive size) or cut straight (a negative one), negative inside.
float BoxDistance(float2 p, float2 halfSize, float4 corners)
{
    // Corners are top left, top right, bottom right, bottom left, with y running down.
    float corner;
    if (p.x < 0)
    {
        corner = p.y < 0 ? corners.x : corners.w;
    }
    else
    {
        corner = p.y < 0 ? corners.y : corners.z;
    }

    float2 q = abs(p) - halfSize;
    if (corner > 0)
    {
        float radius = min(corner, min(halfSize.x, halfSize.y));
        float2 r = q + radius;
        return length(max(r, 0)) + min(max(r.x, r.y), 0) - radius;
    }

    float box = length(max(q, 0)) + min(max(q.x, q.y), 0);
    if (corner < 0)
    {
        float cut = min(-corner, min(halfSize.x, halfSize.y) * 2);
        float plane = (q.x + q.y + cut) * 0.70710678;
        return max(box, plane);
    }

    return box;
}

// The distance to an ellipse: Newton's method finds the nearest point of its edge from a first guess along the ray to the point.
float EllipseDistance(float2 p, float2 radii)
{
    if (abs(radii.x - radii.y) < 0.001)
    {
        return length(p) - radii.x;
    }

    float2 q = abs(p);
    float t = atan2(q.y * radii.x, q.x * radii.y);
    for (int i = 0; i < 4; i++)
    {
        float2 cs = float2(cos(t), sin(t));
        float2 edge = radii * cs;
        float2 tangent = float2(-radii.x * cs.y, radii.y * cs.x);
        float2 away = q - edge;
        float f = dot(away, tangent);
        float slope = dot(away, -edge) - dot(tangent, tangent);
        t = clamp(t - (f / slope), 0.0, 1.5707963);
    }

    float2 nearest = radii * float2(cos(t), sin(t));
    float inside = dot(q / radii, q / radii) - 1.0;
    return length(q - nearest) * (inside < 0 ? -1.0 : 1.0);
}

float PolygonDistance(float2 p, float2 points[4], uint count)
{
    float d = dot(p - points[0], p - points[0]);
    float sign = 1.0;
    uint j = count - 1;
    for (uint i = 0; i < count; i++)
    {
        float2 e = points[j] - points[i];
        float2 w = p - points[i];
        float2 b = w - (e * clamp(dot(w, e) / dot(e, e), 0.0, 1.0));
        d = min(d, dot(b, b));
        bool3 c = bool3(p.y >= points[i].y, p.y < points[j].y, (e.x * w.y) > (e.y * w.x));
        if (all(c) || all(!c))
        {
            sign = -sign;
        }

        j = i;
    }

    return sign * sqrt(d);
}

// A line from a to b with square caps: a box along it, half its thickness longer at each end.
float LineDistance(float2 p, float2 a, float2 b, float thickness)
{
    float2 along = b - a;
    float length2 = max(length(along), 0.0001);
    float2 direction = along / length2;
    float2 centre = (a + b) * 0.5;
    float2 d = p - centre;
    float2 q = float2(dot(d, direction), dot(d, float2(-direction.y, direction.x)));
    float2 halfSize = float2((length2 + thickness) * 0.5, thickness * 0.5);
    float2 outside = abs(q) - halfSize;
    return length(max(outside, 0)) + min(max(outside.x, outside.y), 0);
}

// How much of the pixel lies inside, from the distance and how fast it changes across the pixel.
float Coverage(float distance)
{
    float width = max(length(float2(ddx(distance), ddy(distance))), 0.0001);
    return saturate(0.5 - (distance / width));
}

// A fill under an outline drawn inside the shape's edge, as a pen of that width centred half its width inside: the fill reaches
// the pen's middle, and the pen goes over it.
float4 FillAndOutline(float distance, Quad quad)
{
    float4 fill = Unpack(quad.Fill);
    float width = quad.StrokeWidth;
    if (width <= 0)
    {
        return fill * Coverage(distance);
    }

    float4 stroke = Unpack(quad.Stroke);
    float fillCoverage = Coverage(distance + (width * 0.5));
    float strokeCoverage = saturate(Coverage(distance) - Coverage(distance + width));
    float4 under = fill * fillCoverage;
    float4 over = stroke * strokeCoverage;
    return over + (under * (1 - over.a));
}

float2 TextureCoordinate(Quad quad, float2 local)
{
    float2 along = (local - quad.Rect.xy) / max(quad.Rect.zw, 0.0001);
    return lerp(quad.Uv.xy, quad.Uv.zw, along);
}

float4 Shade(Quad quad, float2 local)
{
    uint kind = quad.Kind & 255;
    float2 centre = quad.Rect.xy + (quad.Rect.zw * 0.5);
    switch (kind)
    {
        case KindBox:
        {
            float distance = BoxDistance(local - centre, quad.Rect.zw * 0.5, quad.Shape0);
            return FillAndOutline(distance, quad);
        }
        case KindEllipse:
        {
            float distance = EllipseDistance(local - centre, quad.Rect.zw * 0.5);
            return FillAndOutline(distance, quad);
        }
        case KindPolygon:
        {
            float2 points[4] = { quad.Shape0.xy, quad.Shape0.zw, quad.Shape1.xy, quad.Shape1.zw };
            uint count = clamp((quad.Kind >> 16) & 7, 3, 4);
            float distance = PolygonDistance(local, points, count);
            return FillAndOutline(distance, quad);
        }
        case KindLine:
        {
            float distance = LineDistance(local, quad.Shape0.xy, quad.Shape0.zw, quad.StrokeWidth);
            return Unpack(quad.Fill) * Coverage(distance);
        }
        case KindGlyph:
        {
            float2 uv = TextureCoordinate(quad, local);
            float coverage = Textures[quad.Texture].Sample(Samplers[Canvas.ClampSampler], uv).r;
            return Unpack(quad.Fill) * coverage;
        }
        case KindImage:
        {
            float2 uv = TextureCoordinate(quad, local);
            uint sampler = (quad.Kind & FlagTiled) != 0 ? Canvas.WrapSampler : Canvas.ClampSampler;
            float4 texel = Textures[quad.Texture].Sample(Samplers[sampler], uv);
            if ((quad.Kind & FlagSrgbTexture) != 0)
            {
                texel.rgb = LinearToSrgb(texel.rgb);
            }

            float4 tint = Unpack(quad.Fill);
            if ((quad.Kind & FlagMask) != 0)
            {
                return tint * texel.a;
            }

            return float4(texel.rgb * texel.a, texel.a) * tint;
        }
        default:
            return 0;
    }
}

float ClipCoverage(Placement placement, float2 pixel)
{
    float4 clip = placement.ClipRect;
    if (placement.Clip == ClipRectangle)
    {
        float2 inside = min(pixel - clip.xy, (clip.xy + clip.zw) - pixel) + 0.5;
        return saturate(inside.x) * saturate(inside.y);
    }

    if (placement.Clip == ClipEllipse)
    {
        float2 radii = clip.zw * 0.5;
        float distance = EllipseDistance(pixel - (clip.xy + radii), radii);
        return saturate(0.5 - distance);
    }

    return 1;
}

float4 PixelMain(VertexOutput input) : SV_Target
{
    Quad quad = LoadQuad(input.Quad);
    Placement placement = LoadPlacement(quad.Placement);
    float4 color = Shade(quad, input.Local);
    float clip = ClipCoverage(placement, input.Position.xy);
    return color * (placement.Opacity * clip);
}
