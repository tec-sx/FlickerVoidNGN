// Lights the water WaterSurface.hlsl drew, a thread a pixel, over the lit scene: the scene behind it seen through the water, which
// takes the light's colours one after another and lays its own over what is far down, under the mirror of the sky.

#include "Shading.hlsl"
#include "Water.hlsl"

[[vk::push_constant]] ConstantBuffer<WaterConstants> Pass : register(b0, space0);

// How much light still water throws back seen straight on.
static const float WaterReflectance = 0.02;

float Fresnel(WaterLook look, float facing)
{
    float grazing = pow(1 - saturate(facing), 5);
    return saturate((WaterReflectance + (1 - WaterReflectance) * grazing) * look.Reflection);
}

[numthreads(8, 8, 1)]
void ComputeMain(uint3 id : SV_DispatchThreadID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    if (any(id.xy >= uint2(frame.TargetSize)))
    {
        return;
    }

    WaterFrame water = LoadWaterFrame(frame);
    int3 texel = int3(id.xy, 0);
    float4 surface = Textures[water.Surface].Load(texel);
    if (surface.a == 0)
    {
        return;
    }

    WaterBody body = LoadWaterBody(frame, uint(abs(surface.a)) - 1);
    WaterLook look = body.Look;
    float2 pixel = float2(id.xy) + 0.5;
    float depth = Textures[frame.Depth].Load(texel).r;
    float3 position = WorldAtPixel(frame, pixel, depth);
    float3 normal = DecodeNormal(Textures[frame.GBufferNormal].Load(texel).xy);
    float3 toCamera = ToCamera(frame, position);
    float3 up = float3(0, 1, 0);

    // What lies behind the water, and how much water is before it.
    float4 behind = Textures[frame.Behind].Load(texel);
    float3 bed = WorldAtPixel(frame, pixel, Textures[water.DepthBehind].Load(texel).r);
    float reach = distance(bed, position);

    float3 toSun = -normalize(frame.SunDirection);
    float sun = 1 - frame.Ambient;
    if (frame.SunShadow != None)
    {
        sun *= SampleShadow(frame, frame.SunShadow, position, up, 0);
    }

    float3 indoorPoint = IndoorPoint(position, up);
    float3 ambient = frame.Ambient * IndoorAmbient(frame, indoorPoint) + SampleProbes(frame, position, up, toCamera);
    float3 inWater = ambient + frame.SunLight * sun * (0.3 + 0.7 * saturate(toSun.y));
    float hidden = 1 - exp(-look.Murk * reach);
    float3 through = behind.rgb * exp(-look.Absorption * reach) * (1 - hidden) + look.Scatter * inWater * hidden;

    float3 mirrored = reflect(-toCamera, normal);
    mirrored = normalize(float3(mirrored.x, max(mirrored.y, 0.02), mirrored.z));
    float3 mirror = IsIndoors(frame, position)
        ? ambient
        : SkyAlong(frame, water.Sky, WaterSky(water), water.Grade, mirrored);
    float fresnel = Fresnel(look, dot(normal, toCamera));
    float3 color = lerp(through, mirror, fresnel);
    if (frame.FogVolume != None)
    {
        float4 fog = SampleFog(frame, pixel, dot(float4(position, 1), frame.DepthAxis));
        color = color * fog.a + fog.rgb;
    }

    color = MuteOutside(frame, color, indoorPoint);
    float paint = max(behind.a, lerp(look.Paint, 1, saturate(hidden + fresnel)));
    RWTextures[Pass.Output][id.xy] = float4(color, paint);
}
