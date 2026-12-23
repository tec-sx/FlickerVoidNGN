// Draws a water surface into the scene's depth and motion and into the water's own target, which WaterShading.hlsl lights once a
// pixel: where its waves move its vertices, which way it faces at each pixel under its waves, its painted ripples and the rain, and
// how much foam lies on it.

#include "GBuffer.hlsl"
#include "Noise.hlsl"
#include "Rain.hlsl"
#include "Water.hlsl"

[[vk::push_constant]] ConstantBuffer<WaterConstants> Pass : register(b0, space0);

// Painted ripples and foam are carried by the water for so many seconds before they are laid anew, half of them in turn.
static const float CarryTime = 2;

// How fast ripples run before a wind that raises the waves whole, in metres a second, and how wide the patches of ruffled and of
// smooth water are that a lighter wind leaves.
static const float RippleRun = 0.35;
static const float GustSize = 7;

static const float RippleSteep = 2.2;

// How deep the water left out at a shore is at most.
static const float RaggedDepth = 0.05;

// A river comes out of its source and is lost in what it runs into over so many metres.
static const float RibbonEnds = 3.5;

// How often a second foam breathes at the shore: whole turns in the time after which the waves come round.
static const float ShoreTurn = TwoPi * 1043 / 4096;

struct SurfaceVertex
{
    float4 Position : SV_Position;
    float4 PreviousClip : TEXCOORD0;
    float3 World : TEXCOORD1;
    float2 Rest : TEXCOORD2;
    float3 Course : TEXCOORD3;
};

// The first in WaterPass.SurfaceFormats' order: how much the ripples too small to see spread the highlights, how far the surface
// is folded, how much of it foam covers, and the surface's row and 1, below 0 where it is seen from under the water.
struct SurfaceTargets
{
    float4 Surface : SV_Target0;
    float2 Normal : SV_Target1;
    float ObjectDepth : SV_Target2;
    float2 Motion : SV_Target3;
};

SurfaceVertex VertexMain(uint vertex : SV_VertexID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    WaterFrame water = LoadWaterFrame(frame);
    WaterBody body = LoadWaterBody(frame, Pass.Row);
    WaterVertex moved = LoadWaterVertex(frame, water, body, vertex);
    SurfaceVertex output;
    output.Position = mul(float4(moved.World, 1), frame.ViewProjection);
    output.PreviousClip = mul(float4(moved.Before, 1), frame.PreviousViewProjection);
    output.World = moved.World;
    output.Rest = moved.Rest;
    output.Course = moved.Course;
    return output;
}

// One layer of a painting at a place in metres across the way the water runs and along it: laid twice, each carried by the flow and
// faded out before it is drawn too long, half a turn after the other (Waterways' way, after Valve's; MIT, see THIRD-PARTY-NOTICES.md).
float4 Carried(FrameData frame, WaterFrame water, uint map, float2 place, float2 flow, float scale, float shift)
{
    float4 sum = 0;
    float squares = 0;
    for (uint turn = 0; turn < 2; turn++)
    {
        float cycle = water.Time / CarryTime + shift + 0.5 * turn;
        float laid = floor(cycle);
        float phase = cycle - laid;
        float weight = 1 - abs(2 * phase - 1);
        float2 uv = (place - flow * (phase - 0.5) * CarryTime) / scale + frac(laid * float2(0.24, 0.2083)) + 0.5 * turn;
        sum += Textures[map].Sample(Samplers[frame.MaterialSampler], uv) * weight;
        squares += weight * weight;
    }

    // Two paintings half shown each tilt less than one whole.
    sum.xy /= sqrt(squares);
    return sum;
}

// The tilt of a layer of ripples across and along the way the water runs, and in z the tilt lost to the painting's coarser levels.
float3 Ripples(FrameData frame, WaterFrame water, WaterBody body, float2 place, float2 flow, float scale, float shift)
{
    if (body.NormalMap != None)
    {
        float4 painted = Carried(frame, water, body.NormalMap, place, flow, scale, shift);
        return float3(painted.xy * 2 - 1, 0);
    }

    float4 painted = Carried(frame, water, water.Paint, place, flow, scale, shift);
    return float3(painted.xy, max(painted.z - dot(painted.xy, painted.xy), 0));
}

float FoamPaint(FrameData frame, WaterFrame water, WaterBody body, float2 place, float2 flow, float shift)
{
    float scale = body.Look.FoamScale;
    if (body.FoamMap != None)
    {
        return Carried(frame, water, body.FoamMap, place, flow, scale, shift).r;
    }

    return Carried(frame, water, water.Paint, place, flow, scale, shift).a;
}

// How much of a ribbon there is at a place: all of it but at its two ends, which are torn, not cut.
float RibbonShown(WaterBody body, float3 position, float along)
{
    float share = (along - body.MapPlace.x) * body.MapPlace.z;
    float ends = min(share, 1 - share) / max(body.MapPlace.z, 1e-6);
    return smoothstep(0, 1, ends / RibbonEnds + 0.5 * (ValueNoise(float3(position.xz * 1.4, 5)) - 0.5) * saturate(2 - ends / RibbonEnds));
}

// Another share for every pixel each frame, which the upscaler blends to a soft edge.
float Dither(FrameData frame, float2 pixel)
{
    float2 moved = pixel + frame.Jitter * 61;
    return frac(52.9829189 * frac(dot(moved, float2(0.06711056, 0.00583715))));
}

SurfaceTargets PixelMain(SurfaceVertex input, bool front : SV_IsFrontFace)
{
    FrameData frame = LoadFrame(Pass.Frame);
    WaterFrame water = LoadWaterFrame(frame);
    WaterBody body = LoadWaterBody(frame, Pass.Row);
    WaterLook look = body.Look;
    float3 position = input.World;
    if (body.Type == WaterRibbon)
    {
        // Whole where it is whole: no share of a pixel reaches past 1.
        clip(RibbonShown(body, position, input.Rest.x) * 1.002 - Dither(frame, input.Position.xy) - 1e-3);
    }

    float2 stepX = ddx(position.xz);
    float2 stepY = ddy(position.xz);
    float footprint = max(length(stepX), length(stepY));
    float4 map = MapAt(frame, body, input.Rest);
    float share = body.Share * DepthShare(map.a, look.DampDepth);
    float time = water.Time;

    // The big waves, whole at each pixel whatever the mesh could move, and the way the water runs.
    float3 normal = float3(0, 1, 0);
    float lost = 0;
    float fold = 0;
    float crest = 0;
    float2 along = float2(body.Waves.DirectionX[0].x, body.Waves.DirectionZ[0].x);
    if (dot(along, along) == 0)
    {
        along = float2(0, -1);
    }

    float2 across = float2(-along.y, along.x);
    float2 place = float2(dot(input.Rest, across), dot(input.Rest, along));
    float2 carried = map.xy + body.Drift;
    float ruffle = 1;
    if (body.Type == WaterRibbon)
    {
        // Downstream on x and z: the way the distance along the course grows fastest over the picture.
        float2 grown = float2(ddx(input.Rest.x), ddy(input.Rest.x));
        float area = stepX.x * stepY.y - stepX.y * stepY.x;
        float2 downstream = float2(grown.x * stepY.y - grown.y * stepX.y, grown.y * stepX.x - grown.x * stepY.x) * sign(area);
        along = downstream / max(length(downstream), 1e-12);
        across = float2(-along.y, along.x);
        place = float2(input.Course.x, input.Rest.x);
        normal = float3(-along.x * input.Course.y, 1, -along.y * input.Course.y);
        ruffle = 1 + min(length(map.xy) / 3, 1);
    }
    else
    {
        WaveShares shares = SeenShares(body.Waves, share, ddx(input.Rest), ddy(input.Rest), lost);
        WavePoint moved = MoveWaves(body.Waves, shares, input.Rest, time);
        normal = moved.Normal;
        fold = saturate(1 - moved.Area);
        // A crest that folds breaks, and leaves its foam on the water it ran over.
        if (look.FoamCrest > 0)
        {
            float broken = moved.Area;
            for (uint past = 1; past <= 3; past++)
            {
                WavePoint earlier = MoveWaves(body.Waves, shares, input.Rest, time - past * 0.45);
                broken = min(broken, earlier.Area + past * 0.09);
            }

            // Not all along it at once.
            float torn = 0.6 * ValueNoise(float3(input.Rest / 9, 0.3 * time)) + 0.4 * ValueNoise(float3(input.Rest / 2.6, 0.4 * time));
            crest = min(look.FoamCrest * saturate((0.6 + 0.32 * torn - broken) / 0.4), 0.85);
        }

        // A light wind ruffles a lake in patches.
        float2 blown = (place - float2(0, time * RippleRun)) / GustSize;
        float gust = 0.65 * ValueNoise(float3(blown, 0)) + 0.35 * ValueNoise(float3(blown * 2.7, 9));
        float patches = lerp(0.3, 1.25, smoothstep(0.3, 0.62, gust));
        ruffle = (0.55 + 0.45 * share) * lerp(patches, 1, saturate(share * 1.4 - 0.3));
        carried += along * RippleRun * (0.35 + 0.65 * share);
    }

    float2 flow = float2(dot(carried, across), dot(carried, along));

    // The painted ripples, broad ones and across them finer ones, each a turn apart so no tile shows.
    float shift = ValueNoise(float3(position.xz / 2, 0));
    float strength = look.DetailStrength * ruffle;
    float3 broad = Ripples(frame, water, body, place, flow, look.DetailScale, shift);
    static const float2 Turned = float2(0.8829, 0.4695);
    float2 fineFlow = float2(dot(flow, Turned), dot(flow, float2(-Turned.y, Turned.x)));
    float2 finePlace = float2(dot(place, Turned), dot(place, float2(-Turned.y, Turned.x)));
    float3 fine = Ripples(frame, water, body, finePlace, fineFlow, look.DetailScale / 2.7, 1 - shift);
    fine.xy = float2(fine.x * Turned.x - fine.y * Turned.y, fine.x * Turned.y + fine.y * Turned.x);
    float2 tilt = (broad.xy + 0.45 * fine.xy) * strength;
    lost += (broad.z + 0.2 * fine.z) * strength * strength;
    normal.xz += across * tilt.x + along * tilt.y;
    if (frame.Rain > 0 && !IsIndoors(frame, position))
    {
        float seen = saturate(2 - footprint / 0.02);
        float rain = saturate(frame.Rain);
        normal.xz += RippleTilt(position.xz, rain, time) * 0.35 * seen;
        lost += rain * 0.004 * (1 - seen * seen);
    }

    // What whoever touches the water leaves on it, drawn steeper than it stands so that it shows from high above too.
    float texel = WindowSize / WindowTexels;
    float4 ripple = RippleAt(frame, water, position.xz);
    if (water.Ripples != None)
    {
        float2 step = float2(texel, 0);
        float rise = RippleAt(frame, water, position.xz + step.xy).r - RippleAt(frame, water, position.xz - step.xy).r;
        float climb = RippleAt(frame, water, position.xz + step.yx).r - RippleAt(frame, water, position.xz - step.yx).r;
        normal.xz -= clamp(float2(rise, climb) / (2 * texel) * RippleSteep, -0.8, 0.8);
    }

    normal = normalize(normal);

    // Foam: on folded crests, round whatever cuts the surface, and where the flow whips it up, shown through its painting.
    // Seen from under it the surface has the air behind it, not its bed.
    float3 bed = BedAt(frame, water, int2(input.Position.xy), position);
    float deep = front || water.Near == None ? max(position.y - bed.y, 0) : DeepWater;
    // The line on a shore is a brush's, not a ruler's: here and there the thinnest water is left out.
    // A fall hangs before its rock, where depth straight down says nothing.
    float level = body.Type == WaterRibbon ? saturate(1 - 4 * abs(input.Course.y)) : 1;
    clip(deep - level * RaggedDepth * saturate(1.8 * ValueNoise(float3(position.xz * 2.2, 11)) - 0.5));
    float shallow = deep / max(look.FoamShore, 1e-3);
    float shore = 0;
    if (shallow < 1)
    {
        float lap = 0.6 + 0.4 * sin(6 * shallow + ShoreTurn * time + 6 * ValueNoise(float3(position.xz, 3)));
        float gathered = smoothstep(0.2, 0.7, ValueNoise(float3(position.xz / 2.3, 0.1 * time)));
        shore = (1 - shallow) * lap * lerp(gathered, 1, saturate(share * 2));
    }

    float mask = min(max(max(crest, shore), look.FoamFlow * max(map.b, ripple.b)), 0.9);
    float foam = 0;
    if (mask > 0)
    {
        float paint = FoamPaint(frame, water, body, place, flow, shift);
        // Thick in the middle, thin at its torn edge.
        float over = paint + mask - 1;
        foam = smoothstep(0, 0.12, over) * lerp(0.62, 1, saturate(over / 0.7));
    }

    float row = Pass.Row + 1;
    SurfaceTargets output;
    output.Surface = float4(lost, fold, foam, front ? row : -row);
    output.Normal = EncodeNormal(normal);
    output.ObjectDepth = dot(float4(position, 1), frame.DepthAxis);
    float2 previous = ClipToPixel(frame, input.PreviousClip);
    output.Motion = previous - (input.Position.xy - frame.Jitter);
    return output;
}
