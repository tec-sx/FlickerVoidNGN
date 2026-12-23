// Lights the water WaterSurface.hlsl drew, a thread a pixel, over the lit scene: the scene behind it seen through the water, which
// bends it, takes the light's colours one after another and lays its own over what is far down, under the mirror of the sky and of
// what stands over it, the highlights of the sun and the lamps, and the foam. Alpha is the paint's: thin over clear shallows, thicker
// than whole where foam lies.

#include "Caustics.hlsl"
#include "Shading.hlsl"
#include "Water.hlsl"
#include "WaterMirror.hlsl"

[[vk::push_constant]] ConstantBuffer<WaterConstants> Pass : register(b0, space0);

// How far foam stands over the rest of the paint, for the canvas.
static const float FoamPaint = 0.35;

// A pixel of water: where it is, which way it faces and the camera and the sun lie, and how sharp its highlights are.
struct WaterPoint
{
    float3 Position;
    float3 Normal;
    float3 ToCamera;
    float Exponent;
    float Fresnel;
};

// The mirror's share of what is seen on water whose unseen ripples tilt it by so much (Bruneton, Neyret and Holzschuch 2010,
// "Real-time Realistic Ocean Lighting", section 4.3): rough water mirrors less toward the horizon.
float Fresnel(WaterLook look, float facing, float rough)
{
    float grazing = pow(1 - saturate(facing), 5 * exp(-2.69 * rough)) / (1 + 22.7 * pow(rough, 1.5));
    return saturate((WaterReflectance + (1 - WaterReflectance) * grazing) * look.Reflection);
}

// The highlight of a light from a direction, as bright on the whole however sharp it is.
float Highlight(WaterPoint surface, float3 toLight)
{
    float3 halfway = normalize(toLight + surface.ToCamera);
    float spread = pow(saturate(dot(surface.Normal, halfway)), surface.Exponent);
    return spread * (surface.Exponent + 2) / 8 * surface.Fresnel * saturate(toLight.y * 8);
}

// What lies behind the water at a pixel, where the ripples bend the view to: the pixel itself where something before the water
// stands there. Gives the point there too.
float4 SeenThrough(FrameData frame, WaterFrame water, WaterLook look, int2 own, float depth, float3 position, float3 normal, out float3 bed)
{
    bed = BedAt(frame, water, own, position);
    float3 bent = bed + float3(normal.x, 0, normal.z) * look.Refraction * min(distance(bed, position), 3);
    int2 there = clamp(int2(ProjectToPixel(frame, bent).xy), 0, int2(frame.TargetSize) - 1);
    float depthThere = Textures[water.DepthBehind].Load(int3(there, 0)).r;
    if (depthThere <= depth || Textures[water.Surface].Load(int3(there, 0)).a == 0)
    {
        there = own;
    }
    else
    {
        bed = BedAt(frame, water, there, position);
    }

    return Textures[frame.Behind].Load(int3(there, 0));
}

float Luminance(float3 color)
{
    return dot(color, float3(0.2126, 0.7152, 0.0722));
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
    float4 drawn = Textures[water.Surface].Load(texel);
    if (drawn.a == 0)
    {
        return;
    }

    WaterBody body = LoadWaterBody(frame, uint(abs(drawn.a)) - 1);
    WaterLook look = body.Look;
    float2 pixel = float2(id.xy) + 0.5;
    float depth = Textures[frame.Depth].Load(texel).r;
    float3 up = float3(0, 1, 0);
    float3 toSun = -normalize(frame.SunDirection);
    WaterPoint surface;
    surface.Position = WorldAtPixel(frame, pixel, depth);
    surface.ToCamera = ToCamera(frame, surface.Position);
    surface.Normal = DecodeNormal(Textures[frame.GBufferNormal].Load(texel).xy);
    // A ripple's far side is not seen: it turns to where it just would be.
    float away = dot(surface.Normal, surface.ToCamera);
    surface.Normal = normalize(surface.Normal + surface.ToCamera * max(0.02 - away, 0));
    float facing = dot(surface.Normal, surface.ToCamera);
    float rough = sqrt(drawn.r);
    surface.Fresnel = Fresnel(look, facing, rough);
    float sharp = exp2(1 + look.Gloss * 10);
    surface.Exponent = max(2 / (2 / (sharp + 2) + 2 * drawn.r) - 2, 1);

    // The light that falls on the water: the sun's or the moon's, the sky's and the lamps'.
    float sun = 1 - frame.Ambient;
    if (frame.SunShadow != None)
    {
        sun *= SampleShadow(frame, frame.SunShadow, surface.Position, up, 0);
    }
#ifdef WATER_RAYS
    else if (sun > 0 && any(frame.SunLight > 0))
    {
        sun *= TraceVisibility(frame, surface.Position + up * RayLift, toSun, 1e6);
    }
#endif

    float3 sunLight = frame.SunLight * sun;
    float3 indoorPoint = IndoorPoint(surface.Position, up);
    float3 ambient = frame.Ambient * IndoorAmbient(frame, indoorPoint) + SampleProbes(frame, surface.Position, up, surface.ToCamera);
    float3 highlights = sunLight * Highlight(surface, toSun);
    float3 lamps = 0;
    ByteAddressBuffer buffer = Buffers[ClusterBufferIndex(frame)];
    uint cluster = FindCluster(frame, pixel, surface.Position);
    uint2 range = buffer.Load<uint2>(frame.ClustersOffset + cluster * 8);
    for (uint index = 0; index < range.y; index++)
    {
        Light lamp = LoadLight(frame, buffer.Load<uint>(frame.IndicesOffset + (range.x + index) * 4));
        float3 direction;
        float3 incoming = IncomingLight(frame, lamp, surface.Position, up, texel, false, direction);
#ifdef WATER_RAYS
        if (lamp.RayShadow != None && lamp.Shadow == None && any(incoming > 0))
        {
            float3 origin = surface.Position + up * RayLift;
            incoming *= TraceVisibility(frame, origin, direction, max(distance(lamp.Position, origin) - LampClearance, 0));
        }
#endif

        highlights += incoming * Highlight(surface, direction);
        lamps += incoming * (0.3 + 0.7 * saturate(direction.y));
    }

    // Through the water: the light's colours go one after another, red first, and what floats in it hides the rest.
    float3 bed;
    float4 behind = SeenThrough(frame, water, look, int2(id.xy), depth, surface.Position, surface.Normal, bed);
    float reach = distance(bed, surface.Position);
    float deep = max(surface.Position.y - bed.y, 0);
    if (look.Caustics > 0 && deep > 0 && deep < look.CausticDepth && any(sunLight > 0))
    {
        // The net lies where the light came through the surface, and fades where a pixel holds more than a thread of it.
        float2 entered = bed.xz + toSun.xz / max(toSun.y, 0.25) * deep * 0.75;
        float gathered = RippleAt(frame, water, entered).a;
        float ruffle = 0.55 + 0.45 * body.Share + 0.5 * frame.Rain;
        float net = CausticAt(entered, deep, ruffle, water.Time) * gathered;
        float direct = Luminance(sunLight) / max(Luminance(sunLight) + Luminance(ambient + lamps), 1e-4);
        float shown = look.Caustics * direct * saturate(toSun.y * 3) * smoothstep(0, 0.25, 1 - deep / look.CausticDepth);
        behind.rgb *= max(1 + shown * (net * 0.62 - 1) * 0.6, 0.35);
    }

    float hidden = 1 - exp(-look.Murk * reach);
    float3 inWater = ambient + lamps + sunLight * (0.3 + 0.7 * saturate(toSun.y));
    float3 through = behind.rgb * exp(-look.Absorption * reach) * (1 - hidden) + look.Scatter * inWater * hidden;

    // A crest that folds is thin, and a low sun behind it shines through.
    float against = saturate(0.5 - 0.5 * dot(surface.ToCamera, toSun));
    through += look.Scatter * sunLight * (6 * look.Peak * saturate(2 * drawn.g) * against * against * against * against);

    // Of ripples too small to see, those that face the camera show most, and they mirror what stands higher.
    float3 mirrored = reflect(-surface.ToCamera, surface.Normal);
    mirrored.y = max(mirrored.y + 2 * drawn.r / (facing + rough + 1e-4), 0.02);
    mirrored = normalize(mirrored);
    float3 mirror = IsIndoors(frame, surface.Position)
        ? ambient
        : SkyAlong(frame, water.Sky, WaterSky(water), water.Grade, mirrored);
    float foam = drawn.b;
    float3 skyHue = mirror / max(Luminance(mirror), 1e-4);
    if (foam < 0.95)
    {
        float4 mirroredScene = MirrorAlong(frame, water, surface.Position, mirrored);
        mirror = lerp(mirror, mirroredScene.rgb, mirroredScene.a);
    }

    float3 color = lerp(through, mirror, surface.Fresnel) + highlights;

    // Foam throws all light back, the sky's in the sky's own colour.
    float3 foamLight = ambient * lerp(1, skyHue, 0.5) + lamps + sunLight * (0.45 + 0.55 * saturate(dot(surface.Normal, toSun)));
    color = lerp(color, look.FoamColor * foamLight, foam);
    if (frame.FogVolume != None)
    {
        float4 fog = SampleFog(frame, pixel, dot(float4(surface.Position, 1), frame.DepthAxis));
        color = color * fog.a + fog.rgb;
    }

    color = MuteOutside(frame, color, indoorPoint);
    float paint = max(behind.a, lerp(look.Paint, 1, saturate(hidden + surface.Fresnel))) * (1 + FoamPaint * foam);
    RWTextures[Pass.Output][id.xy] = float4(color, paint);
}
