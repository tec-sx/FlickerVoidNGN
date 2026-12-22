// Draws a texture made on the GPU over the target (TextureOverlay.cs): one triangle covers the target, the scissor keeps it to the
// texture's place, and each pixel reads the texture's pixel at the same place less the offset, times the scale when the texture is
// stretched, alpha premultiplied in display colours. A texture stored as sRGB is read back to display colours first; on a target that stores linear values the colours are
// made linear, the alpha kept.

Texture2D Textures[] : register(t0, space1);

struct OverlayConstants
{
    uint Texture;
    uint LinearOutput;
    int2 Offset;
    float2 Scale;
    uint SrgbTexture;
};

[[vk::push_constant]] ConstantBuffer<OverlayConstants> Pass : register(b0, space0);

float3 SrgbToLinear(float3 color)
{
    float3 low = color / 12.92;
    float3 high = pow((color + 0.055) / 1.055, 2.4);
    return lerp(low, high, step(0.04045, color));
}

float3 LinearToSrgb(float3 color)
{
    float3 low = color * 12.92;
    float3 high = (1.055 * pow(color, 1 / 2.4)) - 0.055;
    return lerp(low, high, step(0.0031308, color));
}

float4 VertexMain(uint vertexId : SV_VertexID) : SV_Position
{
    float2 corner = float2((vertexId << 1) & 2, vertexId & 2);
    return float4(corner * 2 - 1, 0, 1);
}

float4 PixelMain(float4 position : SV_Position) : SV_Target
{
    int2 pixel = int2((position.xy - Pass.Offset) * Pass.Scale);
    float4 color = Textures[Pass.Texture].Load(int3(pixel, 0));
    if (Pass.SrgbTexture != 0)
    {
        color.rgb = LinearToSrgb(color.rgb);
    }

    if (Pass.LinearOutput != 0 && color.a > 0)
    {
        float3 straight = color.rgb / color.a;
        color.rgb = SrgbToLinear(straight) * color.a;
    }

    return color;
}
