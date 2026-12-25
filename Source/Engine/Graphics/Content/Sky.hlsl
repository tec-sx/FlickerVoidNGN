// The sky: fills what the scene left empty in the lit scene, before the depth fade, the upscale and the grade. Its gradient is
// the mood's: the ground below the horizon (darkening farther down), the horizon's colour and the zenith's overhead, blended
// across the horizon over its softness, by where each pixel's view ray points. An orthographic view, whose rays all point the
// same way, sees the sky through a virtual lens: the lens's sky field of view, looking level along the camera's heading. A
// scene's painted mask, wrapped once round the sky, gives the position in the gradient in place of the plain elevation, a band
// in its own colour, where the sun's glow is held back and where stars show, blended in by the mask's strength. The gradient's colours are meant for the screen, so they are
// turned back through the mood's grade (Grade.hlsl), and it is the thinnest paint (SkyCoverage): over a canvas Post.hlsl
// lets the canvas's threads through it whole, and it is painted at the gradient times the canvas's average brightness,
// a wash the paper shows through, as dark as the sky is (SkyLight.hlsl). Over it, as light that the grade, bloom and flares take as they take the scene's, the sun's
// disc and glow, the moon's disc, lit on the side facing the sun, and its corona, and the stars, turning about the pole with
// the sun and drowned where the sky is bright; the ground hides them below the horizon. Last, the fog volume over its whole range.
// A thread a pixel.

#include "FogVolume.hlsl"
#include "Frame.hlsl"
#include "SkyLight.hlsl"

struct SkyConstants
{
    Grading Grade;
    uint Canvas;
    uint Frame;
    uint Output;
    float3 CanvasTint;
    uint WrapSampler;
    float Orthographic;
    uint Data;
    uint Mask;
};

[[vk::push_constant]] ConstantBuffer<SkyConstants> Sky : register(b0, space0);

// The stars: cells of a grid this many to a unit round the sky, the share of cells holding a star, and the sky's screen
// brightness at which they are drowned.
static const float StarCells = 160;
static const float StarShare = 0.25;
static const float StarDrowned = 0.02;

// The sine of the height over the horizon below which the stars fade into the air.
static const float StarHorizon = 0.1;

SkyData LoadSky()
{
    return Buffers[Sky.Data].Load<SkyData>(0);
}

float3 WorldAtNdc(FrameData frame, float2 ndc, float depth)
{
    float4 world = mul(float4(ndc, depth, 1), frame.InverseViewProjection);
    return world.xyz / world.w;
}

// The direction an orthographic pixel sees the sky along: through a virtual lens of the sky's field of view, looking level
// along the camera's heading (or, looking straight down, toward the top of the screen).
float3 VirtualRay(FrameData frame, SkyData sky, float2 pixel)
{
    float3 centre = WorldAtNdc(frame, float2(0, 0), 0);
    float3 forward = WorldAtNdc(frame, float2(0, 0), 1) - centre;
    float3 screenUp = WorldAtNdc(frame, float2(0, 1), 0) - centre;
    float3 heading = float3(forward.x, 0, forward.z);
    if (dot(heading, heading) < 1e-6 * dot(forward, forward))
    {
        heading = float3(screenUp.x, 0, screenUp.z);
    }

    heading = normalize(heading);
    float3 up = float3(0, 1, 0);
    float3 right = cross(heading, up);
    float2 uv = pixel / frame.TargetSize;
    float2 ndc = float2(uv.x * 2 - 1, 1 - uv.y * 2);
    float aspect = frame.TargetSize.x / frame.TargetSize.y;
    float3 ray = heading + right * (ndc.x * sky.SkyTanHalfView * aspect) + up * (ndc.y * sky.SkyTanHalfView);
    return normalize(ray);
}

// The direction a pixel sees the sky along: its own view ray in a perspective view, else the virtual lens's.
float3 ViewRay(FrameData frame, SkyData sky, float2 pixel)
{
    if (Sky.Orthographic > 0.5)
    {
        return VirtualRay(frame, sky, pixel);
    }

    float3 nearPoint = WorldAtPixel(frame, pixel, 0);
    float3 farPoint = WorldAtPixel(frame, pixel, 1);
    return normalize(farPoint - nearPoint);
}

// The sky's alpha: paint so thin that the canvas's threads show through it whole.
static const float SkyCoverage = 1.0 / 64;

// A direction in the stars' own frame, which turns about the pole with the sun, so they wheel through the night with it.
float3 ToStars(SkyData sky, float3 direction)
{
    float3 pole = sky.StarPole;
    float3 across = sky.TowardSun - pole * dot(sky.TowardSun, pole);
    if (dot(across, across) < 1e-6)
    {
        across = abs(pole.x) < 0.9 ? float3(1, 0, 0) : float3(0, 0, 1);
        across -= pole * dot(across, pole);
    }

    across = normalize(across);
    float3 side = cross(pole, across);
    return float3(dot(direction, across), dot(direction, side), dot(direction, pole));
}

// The stars' light along a direction, a pixel's width across, where the sky's own colour, before any paper darkens it, is as
// given; they fade into the thicker air toward the horizon.
float3 StarLight(SkyData sky, float3 direction, float pixelRadians, float3 gradient)
{
    float drowned = saturate(1 - dot(gradient, ToLuminance) / StarDrowned) * smoothstep(0, StarHorizon, direction.y);
    if (sky.StarIntensity <= 0 || drowned <= 0)
    {
        return 0;
    }

    float3 star = ToStars(sky, direction) * StarCells;
    float3 cell = floor(star);
    uint3 key = uint3(int3(cell) + 4096);
    uint seed = Hash(key.x ^ Hash(key.y ^ Hash(key.z)));
    if (HashToUnit(seed) > StarShare)
    {
        return 0;
    }

    float3 centre = cell + float3(HashToUnit(Hash(seed + 1)), HashToUnit(Hash(seed + 2)), HashToUnit(Hash(seed + 3)));
    float3 towardStar = normalize(centre);
    float angle = acos(clamp(dot(normalize(star), towardStar), -1, 1));
    float radius = max(pixelRadians * 0.75, 1e-5);
    float spot = 1 - smoothstep(radius * 0.5, radius, angle);
    float brightness = pow(HashToUnit(Hash(seed + 4)), 3);
    float warmth = HashToUnit(Hash(seed + 5));
    float3 tint = lerp(float3(0.8, 0.85, 1), float3(1, 0.9, 0.75), warmth);
    return tint * (spot * brightness * sky.StarIntensity * drowned);
}

[numthreads(8, 8, 1)]
void ComputeMain(uint3 id : SV_DispatchThreadID)
{
    FrameData frame = LoadFrame(Sky.Frame);
    if (any(id.xy >= uint2(frame.TargetSize)))
    {
        return;
    }

    float depth = Textures[frame.Depth].Load(int3(id.xy, 0)).r;
    if (depth < 1)
    {
        return;
    }

    SkyData sky = LoadSky();
    float2 pixel = float2(id.xy) + 0.5;
    float3 direction = ViewRay(frame, sky, pixel);
    SkyPicture picture;
    picture.Mask = Sky.Mask;
    picture.Canvas = Sky.Canvas;
    picture.WrapSampler = Sky.WrapSampler;
    picture.CanvasTint = Sky.CanvasTint;
    float elevation = direction.y;
    float4 mask = SampleMask(sky, picture, direction);
    float3 gradient = Gradient(sky, elevation, mask);
    float3 light = GradientLight(frame, sky, picture, Sky.Grade, direction, gradient);
    float3 next = ViewRay(frame, sky, pixel + float2(0, 1));
    float pixelRadians = acos(clamp(dot(direction, next), -1, 1));
    float3 stars = StarLight(sky, direction, pixelRadians, gradient) * saturate(mask.a);
    float3 bodies = SunLight(sky, direction, mask.b) + MoonLight(sky, direction) + stars;
    light += bodies * SkyShare(sky, elevation);

    // The sky lies past the fog's range, so it is seen through all the fog the volume holds, and thick fog hides it as it hides the far.
    if (frame.FogVolume != None)
    {
        float4 fog = SampleFog(frame, pixel, frame.FogRange);
        light = light * fog.a + fog.rgb;
    }

    RWTextures[Sky.Output][id.xy] = float4(light, SkyCoverage);
}
