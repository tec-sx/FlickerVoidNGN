// Traces the shadows of the sun and of up to three lamps (Light.hlsl's RayShadow channels after the sun's), and the ambient
// light's, its occlusion, from every pixel the geometry pass drew, a ray each a frame. TraceMain aims each light's ray at a
// point on the light: within the sun's angle of its direction, or on a disk of the lamp's source radius facing the pixel, so
// shadows sharpen beside their casters and soften away from them; the occlusion's ray leaves over the surface's hemisphere,
// more often near its normal, and counts what it meets within the mood's occlusion radius. The points follow the R2
// low-discrepancy sequence, turned for each pixel and ray by a hash, so a pixel's samples cover the light or the hemisphere
// evenly over the frames; while an upscaler denoises the frame, they are white noise drawn afresh each frame instead, as Ray
// Reconstruction asks for samples without pattern, and the lighting pass reads them unfiltered.
//
// FilterMain takes the grains out without an upscaler, in space first and in time after (the order of NVIDIA's SIGMA). A ray
// that was blocked tells how wide the half shadow is where it lands (the blocker's distance times the light's angle), and
// only inside a half shadow can a shadow's sample be wrong: so a pixel's shadow is the mean of this frame's samples on its own
// surface within half that width, and under a half shadow a pixel wide the pixel's own sample. The occlusion has no such
// measure, so its mean reaches four pixels on a first frame and draws in as the frames gather. Both are then averaged with the
// frames before, up to MaxHistory of them, where the history, read between its four pixels, lands on the same surface (by
// the G-buffer's motion and the view depth). The history is first held to what this frame's samples allow: to their range
// within the half shadow's reach, to their mean where it is of enough samples, and under a narrow half shadow to the pixel's
// own sample, the closer the more of the eight samples round it agree; so a hard shadow follows its caster at once, all but
// the pixel at its edge, an edge that stands still keeps its history, and where a history gave way much the count starts low
// again. A shadow's history is read where the shadow lay, not where the surface did: by its caster's own motion at the ray's hit
// (SlideOnSurface), which the nearest pixel whose ray something moving blocked knows. The history keeps the averaged occlusion in red, which the lighting pass reads, how many frames it holds in green and
// the surface's view depth in blue.
//
// Most of a picture is wholly lit or wholly dark, so SortMain goes between the two: TraceMain leaves beside the occlusion what
// the pixel's five rays said, a bit each in one channel, SortMain gathers them four pixels a fetch and marks each tile of eight
// pixels a side where they all say the same, to four pixels round it, and in such a tile FilterMain reads the pixel's own
// sample alone. Elsewhere it asks the bits first, a fetch a tap, and a sample itself only where the blocked ray of a light whose
// rays differ tells how wide its half shadow is.

#include "Frame.hlsl"
#include "GBuffer.hlsl"
#include "Light.hlsl"
#include "RayTracing.hlsl"

struct ShadowRayConstants
{
    // The view depth axis of the frame before, which the history's depths were measured along.
    float4 PreviousDepthAxis;
    uint Frame;
    uint Raw;
    uint RawOcclusion;
    uint Visibility;
    uint History;
    // None when there is no history to filter with.
    uint PreviousVisibility;
    uint PreviousHistory;
    // A texel a tile, written by SortMain: red 1 where all of the tile's rays say the same, green where the lights' do.
    uint Tiles;
    uint Number;
    // The tangent of half the sun's angle.
    float SunRadius;
    uint Lamp0;
    uint Lamp1;
    uint Lamp2;
};

[[vk::push_constant]] ConstantBuffer<ShadowRayConstants> Pass : register(b0, space0);

static const float Pi = 3.14159265;

// The sample sequence's channel for the occlusion's rays, after the sun's and the lamps'.
static const uint OcclusionChannel = 4;

// How far a ray starts off its surface, along its normal: a little, and more the farther the surface is from the camera, as
// the depth buffer places it less precisely.
static const float RayOffset = 0.005;

static const float RayOffsetPerDepth = 0.001;

static const float MaxHistory = 16;

// A blocked ray's sample while the frame is filtered: the half shadow's width there in pixels, in steps of a quarter up to 47;
// a ray that reached its light is 1.
static const float WidthSteps = 4.0 / 255.0;

static const float WidestHalfShadow = 47;

// How far the means reach, in pixels: the taps lie two pixels apart to there, and one apart round the pixel.
static const float Reach = 4;

static const uint TileSize = 8;

// What a pixel's rays said, a bit each (the sun, the three lamps, the occlusion), as TraceMain leaves it in the occlusion's
// green; a pixel of the sky says what a lit one does.
static const float AllLit = 31;

// A pixel's rays also say which light's shadow its history follows, in the two bits after: the first blocked by something that
// moves. How far that shadow's point lay the frame before, in pixels along the surface, is kept beside it a byte an axis, finer
// the slower (the square root, to FarthestSlide); a byte of 0 is a pixel without any, as is one whose blocker moved less than
// StandingSlide.
static const float SaidRays = 31;

static const float FarthestSlide = 32;

static const float StandingSlide = 0.02;

static const uint NoLight = 4;

// Over how much, beyond the grains of this frame's mean, a history that lies off it passes over into the mean, and how far a
// history gave way when the count starts again.
static const float Leeway = 0.2;

static const float GaveWay = 0.25;

// How near a history lies to what all of a frame's samples round a pixel say for the pixel to need no filter.
static const float Settled = 0.01;

// Under a half shadow a pixel wide the pixel's own sample is exact but for the edge's pixels, so the history is held to it,
// with that much leeway for each of the eight samples round the pixel that says otherwise.
static const float Disagreeing = 0.2;

// The occlusion changes slowly over a surface, so its mean keeps the pixels beside the pixel for good and half the frames do:
// more samples than sixteen frames of one, and half the trail behind what moves.
static const float OcclusionHistory = 8;

static const float OcclusionNarrowest = 1.5;

// How far a surface's view depth may lie from the history's, as a share of it, for the history to count as the same surface.
static const float DepthTolerance = 0.02;

// The pixel's point for the light in this frame, in the unit square: the R2 sequence (Roberts 2018, "The Unreasonable
// Effectiveness of Quasirandom Sequences") in 32-bit fixed point, so it wraps exactly, turned by a hash of the pixel and light;
// or white noise, a hash of the pixel, light and frame, while the frame is denoised.
float2 SamplePoint(FrameData frame, uint2 pixel, uint channel)
{
    uint seed = Hash(pixel.x + Hash(pixel.y + Hash(channel)));
    if (frame.NoiseFrame != None)
    {
        uint first = Hash(seed + Hash(frame.NoiseFrame));
        uint second = Hash(first);
        return float2(HashToUnit(first), HashToUnit(second));
    }

    uint2 rotation = uint2(seed, Hash(seed));
    uint2 fixedPoint = rotation + Pass.Number * uint2(3242174889u, 2447445414u);
    return float2(fixedPoint >> 8) / 16777216.0;
}

// The square's point on the unit disk, keeping its evenness (Shirley and Chiu 1997, "A Low Distortion Map Between Disk and
// Square").
float2 ConcentricDisk(float2 square)
{
    float2 offset = square * 2 - 1;
    if (all(offset == 0))
    {
        return 0;
    }

    float radius;
    float angle;
    if (abs(offset.x) > abs(offset.y))
    {
        radius = offset.x;
        angle = (Pi / 4) * (offset.y / offset.x);
    }
    else
    {
        radius = offset.y;
        angle = (Pi / 2) - (Pi / 4) * (offset.x / offset.y);
    }

    return radius * float2(cos(angle), sin(angle));
}

// The disk's point turned to face along the unit axis (Duff et al. 2017, "Building an Orthonormal Basis, Revisited").
float3 FaceAlong(float3 axis, float2 disk)
{
    float side = axis.z >= 0 ? 1 : -1;
    float a = -1 / (side + axis.z);
    float b = axis.x * axis.y * a;
    float3 tangent = float3(1 + side * axis.x * axis.x * a, side * b, -side * axis.x);
    float3 bitangent = float3(b, side + axis.y * axis.y * a, -axis.y);
    return tangent * disk.x + bitangent * disk.y;
}

// The pixel, with fraction and without jitter, the world position lay on the frame before.
float2 PixelBefore(FrameData frame, float3 position)
{
    float4 clip = mul(float4(position, 1), frame.PreviousViewProjection);
    return ClipToPixel(frame, clip);
}

// What a shadow ray leaves in the frame's samples: 1 where it reached its light; where something blocked it that far along,
// 0, or while the frame is filtered the width of the half shadow there, in world units, as pixels (perPixel is a pixel's size).
float ShadowSample(float blocker, float width, float perPixel)
{
    if (blocker < 0)
    {
        return 1;
    }

    if (Pass.Visibility == None)
    {
        return 0;
    }

    return min(width / perPixel, WidestHalfShadow) * WidthSteps;
}

// How far back along the pixel's surface a shadow's point lay the frame before: its blocker's own motion at the ray's hit,
// carried along the ray onto the surface and grown as a lamp's rays spread behind the blocker (1 for the sun). This is the
// caster's motion SIGMA and its kin follow a shadow by, in place of the surface's, which a shadow doesn't move with.
float3 SlideOnSurface(float3 moved, float3 direction, float3 normal, float grown)
{
    float facing = dot(direction, normal);
    if (facing < 0.05)
    {
        return 0;
    }

    float3 along = moved - direction * (dot(moved, normal) / facing);
    return along * grown;
}

float2 EncodeSlide(float2 pixels)
{
    float2 share = sqrt(saturate(abs(pixels) / FarthestSlide));
    float2 steps = round(share * 127) * sign(pixels);
    return (steps + 128) / 255;
}

float2 DecodeSlide(float2 kept)
{
    float2 share = (round(kept * 255) - 128) / 127;
    return share * abs(share) * FarthestSlide;
}

// Takes the light's shadow as the one the pixel's history follows when its ray was blocked by something that moves and none
// before it was.
void Follow(float sample, float3 slide, uint light, inout uint followed, inout float3 best)
{
    if (followed == NoLight && sample < 0.75 && dot(slide, slide) > 0)
    {
        followed = light;
        best = slide;
    }
}

float TraceSun(FrameData frame, float3 origin, float3 normal, uint2 pixel, float perPixel, out float3 slide)
{
    slide = 0;
    if (frame.Ambient >= 1)
    {
        return 1;
    }

    float3 toSun = -normalize(frame.SunDirection);
    float2 square = SamplePoint(frame, pixel, ShadowRaySun);
    float2 disk = ConcentricDisk(square) * Pass.SunRadius;
    float3 offset = FaceAlong(toSun, disk);
    float3 direction = normalize(toSun + offset);
    float3 moved;
    float blocker = TraceBlocker(frame, origin, direction, 1e6, RAY_FLAG_NONE, moved);
    slide = SlideOnSurface(moved, direction, normal, 1);
    return ShadowSample(blocker, 2 * Pass.SunRadius * blocker, perPixel);
}

// Traces toward a point on the lamp whose place among the lights is given, or lets all light through where there is none or it
// doesn't reach the surface.
float TraceLamp(FrameData frame, uint index, float3 origin, float3 position, float3 normal, uint2 pixel, float perPixel, out float3 slide)
{
    slide = 0;
    if (index == None)
    {
        return 1;
    }

    Light light = LoadLight(frame, index);
    float3 direction;
    float distance;
    float3 reach = LightReach(light, position, direction, distance);
    if (all(reach <= 0))
    {
        return 1;
    }

    float2 square = SamplePoint(frame, pixel, light.RayShadow);
    float2 disk = ConcentricDisk(square) * light.SourceRadius;
    float3 target = light.Position + FaceAlong(direction, disk);
    float3 toTarget = target - origin;
    float span = sqrt(dot(toTarget, toTarget));
    float3 moved;
    float blocker = TraceBlocker(frame, origin, toTarget / span, max(span - LampClearance, 0), RAY_FLAG_NONE, moved);
    float behind = max(span - blocker, 0.01);
    slide = SlideOnSurface(moved, toTarget / span, normal, span / behind);
    float width = 2 * light.SourceRadius * blocker / behind;
    return ShadowSample(blocker, width, perPixel);
}

// 1 when the ray leaving the surface over its hemisphere meets nothing within the occlusion radius, else 0; 1 without
// occlusion. It meets fronts alone, and the backs of what is two-sided: from within a closed shape, such as the solids that
// throw a tree's shadow, every ray would meet a back and the ground there be black.
float TraceOcclusion(FrameData frame, float3 origin, float3 normal, uint2 pixel)
{
    if (frame.AmbientOcclusion <= 0 || frame.AmbientOcclusionRadius <= 0)
    {
        return 1;
    }

    // A point even on the disk, lifted onto the hemisphere, leaves along the normal's cosine (Malley's method).
    float2 square = SamplePoint(frame, pixel, OcclusionChannel);
    float2 disk = ConcentricDisk(square);
    float lift = sqrt(saturate(1 - dot(disk, disk)));
    float3 sideways = FaceAlong(normal, disk);
    float3 direction = normalize(sideways + normal * lift);
    return TraceVisibility(frame, origin, direction, frame.AmbientOcclusionRadius, RAY_FLAG_CULL_BACK_FACING_TRIANGLES);
}

[numthreads(8, 8, 1)]
void TraceMain(uint3 id : SV_DispatchThreadID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    if (any(id.xy >= uint2(frame.TargetSize)))
    {
        return;
    }

    RWTexture2D<float4> raw = RWTextures[Pass.Raw];
    RWTexture2D<float4> rawOcclusion = RWTextures[Pass.RawOcclusion];
    int3 texel = int3(id.xy, 0);
    float depth = Textures[frame.Depth].Load(texel).r;
    if (depth >= 1)
    {
        raw[id.xy] = 1;
        rawOcclusion[id.xy] = float4(1, AllLit / 255, 0, 0);
        return;
    }

    float2 pixel = float2(id.xy) + 0.5;
    float3 position = WorldAtPixel(frame, pixel, depth);
    float2 folded = Textures[frame.GBufferNormal].Load(texel).xy;
    float3 normal = DecodeNormal(folded);
    float3 toCamera = ToCamera(frame, position);
    float facing = dot(normal, toCamera);
    if (facing < 0)
    {
        // A smooth normal at a rounded edge leans a little away: mirrored to the camera's side it still leaves the surface.
        normal -= 2 * facing * toCamera;
    }

    float viewDepth = dot(float4(position, 1), frame.DepthAxis);
    float3 origin = position + normal * (RayOffset + RayOffsetPerDepth * viewDepth);
    float3 beside = WorldAtPixel(frame, pixel + float2(1, 0), depth);
    float perPixel = max(distance(beside, position), 1e-5);
    float4 visibility;
    uint followed = NoLight;
    float3 best = 0;
    float3 slide;
    visibility.r = TraceSun(frame, origin, normal, id.xy, perPixel, slide);
    Follow(visibility.r, slide, 0, followed, best);
    visibility.g = TraceLamp(frame, Pass.Lamp0, origin, position, normal, id.xy, perPixel, slide);
    Follow(visibility.g, slide, 1, followed, best);
    visibility.b = TraceLamp(frame, Pass.Lamp1, origin, position, normal, id.xy, perPixel, slide);
    Follow(visibility.b, slide, 2, followed, best);
    visibility.a = TraceLamp(frame, Pass.Lamp2, origin, position, normal, id.xy, perPixel, slide);
    Follow(visibility.a, slide, 3, followed, best);
    raw[id.xy] = visibility;
    float occlusion = TraceOcclusion(frame, origin, normal, id.xy);
    float4 lit = step(0.75, visibility);
    float said = dot(lit, float4(1, 2, 4, 8)) + occlusion * 16;
    float2 slid = 0;
    if (followed != NoLight)
    {
        float2 here = PixelBefore(frame, position);
        float2 there = PixelBefore(frame, position + best);
        slid = EncodeSlide(there - here);
        said += followed * 32;
        if (all(abs(there - here) < StandingSlide))
        {
            // What stands keeps the surface's own history, as a pixel whose rays all reached their lights does.
            slid = 0;
        }
    }

    rawOcclusion[id.xy] = float4(occlusion, said / 255, slid);
}

// Marks in red the tile where every ray of its pixels and of the four pixels round it said the same, and in green the one where
// the lights' rays did and the occlusion's alone differ: a quad of pixels a fetch.
[numthreads(8, 8, 1)]
void SortMain(uint3 id : SV_DispatchThreadID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    uint2 tiles = (uint2(frame.TargetSize) + TileSize - 1) / TileSize;
    if (any(id.xy >= tiles))
    {
        return;
    }

    Texture2D rawOcclusion = Textures[Pass.RawOcclusion];
    SamplerState sampler = Samplers[frame.ClampSampler];
    float2 corner = float2(id.xy * TileSize) - Reach + 1;
    uint everywhere = 255;
    uint somewhere = 0;
    for (uint quad = 0; quad < 64; quad++)
    {
        float2 between = corner + float2(quad % 8, quad / 8) * 2;
        float4 four = rawOcclusion.GatherGreen(sampler, between / frame.TargetSize);
        uint4 said = uint4(four * 255 + 0.5);
        everywhere &= said.x & said.y & said.z & said.w;
        somewhere |= said.x | said.y | said.z | said.w;
    }

    uint differing = (everywhere ^ somewhere) & uint(SaidRays);
    float same = differing == 0 ? 1 : 0;
    float shadowsSame = (differing & 15) == 0 ? 1 : 0;
    RWTextures[Pass.Tiles][id.xy] = float4(same, shadowsSame, 0, 0);
}

// Where the mean's tap lies from the pixel, the nearest first: the pixel, the eight beside it, then the rest of five by five
// two pixels apart. So a mean that reaches less far ends its loops sooner. The taps lie in rings, each equally far off.
static const int2 Taps[33] = {
    int2(0, 0),
    int2(-1, 0), int2(1, 0), int2(0, -1), int2(0, 1),
    int2(-1, -1), int2(1, -1), int2(-1, 1), int2(1, 1),
    int2(-2, 0), int2(2, 0), int2(0, -2), int2(0, 2),
    int2(-2, -2), int2(2, -2), int2(-2, 2), int2(2, 2),
    int2(-4, 0), int2(4, 0), int2(0, -4), int2(0, 4),
    int2(-4, -2), int2(4, -2), int2(-4, 2), int2(4, 2), int2(-2, -4), int2(2, -4), int2(-2, 4), int2(2, 4),
    int2(-4, -4), int2(4, -4), int2(-4, 4), int2(4, 4) };

// How far each ring lies, and the count of taps to its end.
static const float RingFar[8] = { 0, 1, 1.41422, 2, 2.82843, 4, 4.47214, 5.65686 };

static const uint RingEnd[8] = { 1, 5, 9, 13, 17, 21, 29, 33 };

// How many of the rings, from the pixel itself, lie within the reach.
uint RingsWithin(float reach)
{
    uint rings = 1;
    for (uint ring = 1; ring < 8; ring++)
    {
        if (RingFar[ring] <= reach)
        {
            rings = ring + 1;
        }
    }

    return rings;
}

// The history at the place the pixel's surface had in the frame before, between its four pixels, of those that then showed the
// surface: the shadows, the occlusion and the frames held, which is 0 when none of the four did.
void ReadHistory(FrameData frame, float2 previousPixel, float depthThen, out float4 shadows, out float occlusion, out float count)
{
    shadows = 0;
    occlusion = 0;
    count = 0;
    if (Pass.PreviousHistory == None)
    {
        return;
    }

    float2 corner = previousPixel - 0.5;
    int2 first = int2(floor(corner));
    float2 share = corner - first;
    int2 last = int2(frame.TargetSize) - 1;
    float weights = 0;
    for (uint index = 0; index < 4; index++)
    {
        int2 step = int2(index & 1, index >> 1);
        int2 at = first + step;
        float2 parts = lerp(1 - share, share, step);
        float weight = parts.x * parts.y;
        if (any(at < 0) || any(at > last) || weight <= 0)
        {
            continue;
        }

        float3 kept = Textures[Pass.PreviousHistory].Load(int3(at, 0)).xyz;
        if (kept.y <= 0 || abs(kept.z - depthThen) > DepthTolerance * depthThen)
        {
            continue;
        }

        shadows += Textures[Pass.PreviousVisibility].Load(int3(at, 0)) * weight;
        occlusion += kept.x * weight;
        count += kept.y * weight;
        weights += weight;
    }

    if (weights < 0.1)
    {
        count = 0;
        return;
    }

    shadows /= weights;
    occlusion /= weights;
    count /= weights;
}

// Which of the four lights' rays reached their light, by the bits TraceMain left: what the sample itself says, without its fetch.
float4 LitOf(float said)
{
    uint bits = uint(said * 255 + 0.5);
    return float4(bits & 1, (bits >> 1) & 1, (bits >> 2) & 1, (bits >> 3) & 1);
}

[numthreads(8, 8, 1)]
void FilterMain(uint3 id : SV_DispatchThreadID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    if (any(id.xy >= uint2(frame.TargetSize)))
    {
        return;
    }

    RWTexture2D<float4> visibility = RWTextures[Pass.Visibility];
    RWTexture2D<float4> history = RWTextures[Pass.History];
    int3 texel = int3(id.xy, 0);
    float depth = Textures[frame.Depth].Load(texel).r;
    if (depth >= 1)
    {
        visibility[id.xy] = 1;
        history[id.xy] = float4(1, 0, 0, 0);
        return;
    }

    float2 pixel = float2(id.xy) + 0.5;
    float3 position = WorldAtPixel(frame, pixel, depth);
    float viewDepth = dot(float4(position, 1), frame.DepthAxis);
    Texture2D raw = Textures[Pass.Raw];
    Texture2D rawOcclusion = Textures[Pass.RawOcclusion];
    int2 last = int2(frame.TargetSize) - 1;
    // The motion is without the jitter, and each frame's samples were moved by its own.
    float2 motion = Textures[frame.GBufferMotion].Load(texel).xy;
    float2 previousPixel = pixel + motion - frame.Jitter + frame.PreviousJitter;
    float depthThen = dot(float4(position, 1), Pass.PreviousDepthAxis);
    float4 previous;
    float previousOcclusion;
    float count;
    ReadHistory(frame, previousPixel, depthThen, previous, previousOcclusion, count);
    float occlusionReach = max(Reach * saturate(1 - count / OcclusionHistory), OcclusionNarrowest);

    // A tap as far off as the occlusion's mean reaches weighs nothing in it, so the taps end just short of there.
    float occlusionNeeds = occlusionReach + 0.49;

    // In a tile SortMain marked, the pixel's own sample stands for all of them and no other is fetched, and in one where the
    // occlusion's rays alone differ, those within its mean's reach: the loop's end is the tile's, so that a GPU, and a
    // processor drawing eight pixels at once, leaves it for the whole tile.
    float saids[33];
    float2 sorted = Textures[Pass.Tiles].Load(int3(id.xy / TileSize, 0)).rg;
    float4 follow = rawOcclusion.Load(texel);
    float ownSaid = follow.g;
    float ownOcclusion = follow.r;
    float4 ownLit = LitOf(ownSaid);
    float4 least = ownLit;
    float4 most = ownLit;
    float2 occlusionRange = ownOcclusion;
    uint fetched = 33;
    if (sorted.g > 0.5)
    {
        fetched = RingEnd[RingsWithin(occlusionNeeds) - 1];
    }

    if (sorted.r > 0.5)
    {
        fetched = 0;
    }

    for (uint first = 0; first < fetched; first++)
    {
        int2 at = clamp(int2(id.xy) + Taps[first], 0, last);
        float4 beside = rawOcclusion.Load(int3(at, 0));
        float there = beside.r;
        if (follow.b <= 0)
        {
            // The nearest pixel whose ray something moving blocked knows how the shadow moves; one it left has no blocker to ask.
            follow = beside;
        }

        saids[first] = beside.g;
        float4 lit = LitOf(beside.g);
        least = min(least, lit);
        most = max(most, lit);
        occlusionRange = float2(min(occlusionRange.x, there), max(occlusionRange.y, there));
    }

    // Where this frame's samples round the pixel all say the same, and the history says it too, nothing is left to filter.
    bool agreed = all(least == most) && occlusionRange.x == occlusionRange.y;
    bool settled = count <= 0 || (all(abs(previous - most) < Settled) && abs(previousOcclusion - occlusionRange.x) < Settled);
    if (agreed && settled)
    {
        visibility[id.xy] = most;
        history[id.xy] = float4(occlusionRange.x, MaxHistory, viewDepth, 0);
        return;
    }

    // A light whose rays all say the same comes out as they say however far its mean reaches, so only a light whose rays differ
    // asks how wide its half shadow is, and only a ray of it that was blocked knows: the samples are fetched there alone.
    float4 differing = most - least;
    float4 widths[33];
    float4 widestNear = 0;
    uint looked = fetched;
    if (!any(differing > 0))
    {
        looked = 0;
    }

    for (uint wide = 0; wide < looked; wide++)
    {
        float4 asked = differing * (1 - LitOf(saids[wide]));
        if (any(asked > 0))
        {
            int2 at = clamp(int2(id.xy) + Taps[wide], 0, last);
            float4 width = asked * raw.Load(int3(at, 0)) / WidthSteps;
            widths[wide] = width;
            widestNear = max(widestNear, width);
        }
    }

    float3 normal = DecodeNormal(Textures[frame.GBufferNormal].Load(texel).xy);
    float perPixel = max(distance(WorldAtPixel(frame, pixel + float2(1, 0), depth), position), 1e-5);

    // A shadow doesn't move with the surface it falls on: the followed light's history is read where its shadow's point lay on
    // the pixel's surface, by its caster's motion.
    if (follow.b > 0 && count > 0)
    {
        float2 slide = DecodeSlide(follow.ba);
        float2 shadowPixel = PixelBefore(frame, position) + slide + frame.PreviousJitter;
        float3 shown = WorldAtPixel(frame, pixel + slide, depth);
        float3 toCamera = ToCamera(frame, shown);
        float facing = dot(toCamera, normal);
        if (abs(facing) > 0.05)
        {
            float3 there = shown + toCamera * (dot(position - shown, normal) / facing);
            float depthThere = dot(float4(there, 1), Pass.PreviousDepthAxis);
            float4 followed;
            float followedOcclusion;
            float followedCount;
            ReadHistory(frame, shadowPixel, depthThere, followed, followedOcclusion, followedCount);
            uint light = (uint(follow.g * 255 + 0.5) >> 5) & 3;
            float4 lights = float4(light == 0, light == 1, light == 2, light == 3);
            previous = lerp(previous, followed, lights * step(0.5, followedCount));
        }
    }

    // Those on the pixel's own surface, and the widest half shadow any blocked ray among them tells of. A sample farther off
    // than the widest half shadow of them all and the occlusion's mean reach weighs nothing and is not looked at. A ring's taps
    // lie equally far off, so each ring keeps what its taps said together, and the means weigh the rings.
    float4 reachNear = min(widestNear * 0.5, Reach) + 1.5;
    float needed = max(max(max(reachNear.r, reachNear.g), max(reachNear.b, reachNear.a)), occlusionNeeds);
    uint rings = RingsWithin(needed);
    for (uint rest = fetched; rest < RingEnd[rings - 1]; rest++)
    {
        saids[rest] = ownSaid;
    }

    float4 ringLit[8];
    float4 ringLeast[8];
    float4 ringMost[8];
    float ringTaps[8];
    ringLit[0] = ownLit;
    ringLeast[0] = ownLit;
    ringMost[0] = ownLit;
    ringTaps[0] = 1;
    float4 widest = 0;
    if (any(differing * (1 - ownLit) > 0))
    {
        widest = widths[0];
    }

    float4 agreeing = 1;
    float occlusionFall = 1 / (occlusionReach + 0.5);
    float occlusionSum = ownOcclusion;
    float occlusionWeights = 1;
    uint tap = 1;
    for (uint ring = 1; ring < rings; ring++)
    {
        float far = RingFar[ring];
        float occlusionWeight = saturate(1 - far * occlusionFall);
        float nearby = step(far, 1.5);
        float4 lits = 0;
        float4 low = 1;
        float4 high = 0;
        float on = 0;
        for (; tap < RingEnd[ring]; tap++)
        {
            int2 at = int2(id.xy) + Taps[tap];
            if (any(at < 0) || any(at > last))
            {
                continue;
            }

            float depthThere = Textures[frame.Depth].Load(int3(at, 0)).r;
            float3 there = WorldAtPixel(frame, float2(at) + 0.5, depthThere);
            float3 normalThere = DecodeNormal(Textures[frame.GBufferNormal].Load(int3(at, 0)).xy);
            float off = abs(dot(there - position, normal));
            if (depthThere >= 1 || off > perPixel * (1 + far) * 0.5 + 0.002 * viewDepth || dot(normalThere, normal) < 0.9)
            {
                continue;
            }

            uint bits = uint(saids[tap] * 255 + 0.5);
            float4 lit = float4(bits & 1, (bits >> 1) & 1, (bits >> 2) & 1, (bits >> 3) & 1);
            if (any(differing * (1 - lit) > 0))
            {
                widest = max(widest, widths[tap]);
            }

            lits += lit;
            low = min(low, lit);
            high = max(high, lit);
            on += 1;
            agreeing += (1 - abs(lit - ownLit)) * nearby;
            occlusionSum += ((bits >> 4) & 1) * occlusionWeight;
            occlusionWeights += occlusionWeight;
        }

        ringLit[ring] = lits;
        ringLeast[ring] = low;
        ringMost[ring] = high;
        ringTaps[ring] = on;
    }

    // A mean draws in as the frames gather, so what stands still ends as sharp as its samples.
    float gathered = saturate((count - 1) / (MaxHistory - 1));
    float4 widthReach = min(widest * 0.5, Reach);
    float4 shadowReach = widthReach * lerp(1, 0.35, gathered);

    // The mean a history is measured against reaches a pixel farther under a half shadow of two pixels or more, to be of enough
    // samples there too.
    float4 wideReach = widthReach + saturate(widest - 1);
    float4 shadowFall = 1 / (shadowReach + 0.5);
    float4 wideFall = 1 / (wideReach + 0.5);
    least = 1;
    most = 0;
    float4 sum = 0;
    float4 sumWeights = 0;
    float4 wideSum = 0;
    float4 wideWeights = 0;
    for (uint ring = 0; ring < rings; ring++)
    {
        float far = RingFar[ring];
        float4 near = step(far, widthReach + 1.5);
        least = min(least, lerp(1, ringLeast[ring], near));
        most = max(most, ringMost[ring] * near);
        float4 weight = saturate(1 - far * shadowFall);
        sum += ringLit[ring] * weight;
        sumWeights += ringTaps[ring] * weight;
        float4 wideWeight = saturate(1 - far * wideFall);
        wideSum += ringLit[ring] * wideWeight;
        wideWeights += ringTaps[ring] * wideWeight;
    }

    float4 mean = sum / max(sumWeights, 1e-4);
    float occlusionMean = occlusionSum / max(occlusionWeights, 1e-4);
    if (count <= 0)
    {
        previous = mean;
        previousOcclusion = occlusionMean;
    }

    // A history is held to this frame's mean over the whole half shadow where that is of enough samples to know better: what
    // lies farther from it than the mean's own grains passes over into the mean.
    float4 wideMean = wideSum / max(wideWeights, 1e-4);
    float4 grains = 0.5 / sqrt(max(wideWeights, 1));
    float4 beyond = saturate((abs(previous - wideMean) - grains) / Leeway) * step(4, wideWeights);
    float4 held = lerp(previous, wideMean, beyond);
    held = clamp(held, least, most);
    float4 ownLeeway = saturate((9 - agreeing) * Disagreeing + max(widest - 1, 0) * 0.5);
    held = clamp(held, ownLit - ownLeeway, ownLit + ownLeeway);
    float occlusionLeeway = lerp(1, 0.15 + 0.6 / sqrt(max(occlusionWeights, 1)), step(4, occlusionWeights));
    float heldOcclusion = clamp(previousOcclusion, occlusionMean - occlusionLeeway, occlusionMean + occlusionLeeway);
    float4 gave = abs(previous - held);

    // Where a history gave way the frame's own mean is the wide one too, as on a first frame.
    mean = lerp(mean, wideMean, step(GaveWay, gave));
    float gaveMost = max(max(max(gave.r, gave.g), max(gave.b, gave.a)), abs(previousOcclusion - heldOcclusion));
    if (gaveMost > GaveWay)
    {
        count = min(count, 2);
    }

    count = min(count + 1, MaxHistory);
    visibility[id.xy] = lerp(held, mean, 1 / count);
    float occlusion = lerp(heldOcclusion, occlusionMean, 1 / min(count, OcclusionHistory));
    history[id.xy] = float4(occlusion, count, viewDepth, 0);
}
