// Lays a transition over the picture (TransitionPass.cs): the picture held for a dissolve, then a colour faded over both, alpha
// premultiplied, so what lies under is kept by (1 - dissolve) x (1 - fade). The fade's colour is given in display values and made
// linear on a target that stores linear values; the held picture is a copy of the same target, read as it was written.

Texture2D Textures[] : register(t0, space1);

struct TransitionConstants
{
    float3 FadeColor;
    float Fade;
    uint Held;
    float Dissolve;
    uint LinearOutput;
};

[[vk::push_constant]] ConstantBuffer<TransitionConstants> Pass : register(b0, space0);

static const uint None = 0xFFFFFFFF;

float3 SrgbToLinear(float3 color)
{
    float3 low = color / 12.92;
    float3 high = pow((color + 0.055) / 1.055, 2.4);
    return lerp(low, high, step(0.04045, color));
}

float4 VertexMain(uint vertexId : SV_VertexID) : SV_Position
{
    float2 corner = float2((vertexId << 1) & 2, vertexId & 2);
    return float4(corner * 2 - 1, 0, 1);
}

float4 PixelMain(float4 position : SV_Position) : SV_Target
{
    float3 color = float3(0, 0, 0);
    float dissolve = 0;
    if (Pass.Held != None)
    {
        dissolve = Pass.Dissolve;
        color = Textures[Pass.Held].Load(int3(int2(position.xy), 0)).rgb * dissolve;
    }

    float3 fadeColor = Pass.FadeColor;
    if (Pass.LinearOutput != 0)
    {
        fadeColor = SrgbToLinear(fadeColor);
    }

    color = (color * (1 - Pass.Fade)) + (fadeColor * Pass.Fade);
    float alpha = 1 - ((1 - dissolve) * (1 - Pass.Fade));
    return float4(color, alpha);
}
