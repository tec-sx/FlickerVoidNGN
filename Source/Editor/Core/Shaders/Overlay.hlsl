// The editor's overlay: coloured triangles in world space, such as gizmos and selection boxes, pulled from a bindless buffer of
// OverlayVertex (float3 position, style, float4 colour) and drawn over everything. A style of 0 is a plain triangle; HatchStyle
// fills it with slanted stripes that keep their width on the screen; anything between is a corner of a line's strip, its distance
// across the line in pixels, a pixel past the line's edge on either side, which fades the edge so thin lines stay smooth. A line that
// lies on something of the scene has that distance SurfaceStyle farther, and is hidden where the scene's depth, read at the render
// size, is less than its own.

ByteAddressBuffer Buffers[] : register(t0, space2);
Texture2D Textures[] : register(t0, space1);

struct OverlayConstants
{
    // Multiplies row vectors, as System.Numerics' matrices do.
    row_major float4x4 ViewProjection;
    uint Vertices;
    // The scene's depth, by its bindless index, and render pixels to an output pixel.
    uint Depth;
    float2 DepthScale;
};

[[vk::push_constant]] ConstantBuffer<OverlayConstants> Overlay : register(b0, space0);

static const uint VertexStride = 32;
static const float HatchStyle = 1000;
static const float SurfaceStyle = 500;
// A stripe and the gap after it, in pixels, and how much of the colour's alpha the gap keeps.
static const float HatchPeriod = 9;
static const float HatchStripe = 3;
static const float HatchGap = 0.3;

struct VertexOutput
{
    float4 Position : SV_Position;
    float4 Color : COLOR0;
    // From minus the style's size on one side of a line's strip to all of it on the other, evenly over the screen, where the strip is as
    // wide at its far end as at its near one.
    noperspective float Across : TEXCOORD0;
    // The style's size, the same at every corner of a triangle.
    nointerpolation float Style : TEXCOORD1;
};

VertexOutput VertexMain(uint vertexId : SV_VertexID)
{
    ByteAddressBuffer vertices = Buffers[Overlay.Vertices];
    uint offset = vertexId * VertexStride;
    float3 position = vertices.Load<float3>(offset);
    float style = vertices.Load<float>(offset + 12);
    VertexOutput output;
    output.Position = mul(float4(position, 1), Overlay.ViewProjection);
    output.Color = vertices.Load<float4>(offset + 16);
    output.Across = style;
    output.Style = abs(style);
    return output;
}

// Whether something stands before what lies on a surface, at a place on the screen and so deep. Over a flat surface the depth changes
// evenly on the screen, so it follows from the four pixels about the place, but for half a pixel that an upscaler has the scene drawn aside.
bool IsHidden(float2 place, float depth)
{
    Texture2D scene = Textures[Overlay.Depth];
    uint2 size;
    scene.GetDimensions(size.x, size.y);
    float2 at = place * Overlay.DepthScale - 0.5;
    float2 share = frac(at);
    int2 low = clamp(int2(floor(at)), 0, int2(size) - 1);
    int2 high = min(low + 1, int2(size) - 1);
    float a = scene.Load(int3(low.x, low.y, 0)).r;
    float b = scene.Load(int3(high.x, low.y, 0)).r;
    float c = scene.Load(int3(low.x, high.y, 0)).r;
    float d = scene.Load(int3(high.x, high.y, 0)).r;
    float own = lerp(lerp(a, b, share.x), lerp(c, d, share.x), share.y);
    float change = max(max(a, b), max(c, d)) - min(min(a, b), min(c, d));
    return depth > own + change * 0.5;
}

float4 PixelMain(VertexOutput input) : SV_Target
{
    float4 color = input.Color;
    bool isOnSurface = input.Style > SurfaceStyle;
    float reach = isOnSurface ? input.Style - SurfaceStyle : input.Style;
    float across = input.Across / max(input.Style, 1) * reach;
    float2 way = float2(ddx(across), ddy(across));
    float2 deeper = float2(ddx(input.Position.z), ddy(input.Position.z));
    if (input.Style >= HatchStyle)
    {
        float along = fmod(input.Position.x + input.Position.y, HatchPeriod);
        float stripe = 1 - saturate(abs(along - HatchStripe * 0.5) - HatchStripe * 0.5 + 0.5);
        color.a *= lerp(HatchGap, 1, stripe);
    }
    else if (input.Style > 0)
    {
        color.a *= saturate(reach - 0.5 - abs(across));

        // The strip faces the eye, so only the line's middle lies on the surface, and stands for all of the line that is beside it.
        float2 toMiddle = -way * across / max(dot(way, way), 0.01);
        if (isOnSurface && IsHidden(input.Position.xy + toMiddle, input.Position.z + dot(deeper, toMiddle)))
        {
            color.a = 0;
        }
    }

    return color;
}
