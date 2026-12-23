// The water near the view on a window of the world that moves with it (WaterSimulation.cs). InfoVertex and InfoPixel draw every surface
// there from straight above, the lowest first: how high it lies, how deep it is and how fast it runs on x and z. TouchVertex and
// TouchPixel press what touches the water into its ripples, and StepMain lets them run: a height that is drawn toward its neighbours'
// mean, thrown back by the banks and carried by the flow, with the foam it whips up.

#include "Water.hlsl"

[[vk::push_constant]] ConstantBuffer<WaterConstants> Pass : register(b0, space0);

// How fast ripples run, in metres a second, how fast they lose their speed and their height, and how near the window's edge, in
// texels, they die so that nothing comes back from it.
static const float RippleRun = 1.2;
static const float RippleDrag = 0.7;
static const float RippleRest = 0.25;
static const float RippleEdge = 24;

// How many metres under a ripple the light it bends is gathered or spread by a metre (0.25 is what water bends light by; more shows the rings on the bed).
static const float FocusReach = 0.6;

// A mover in the water presses it so far under its bow at most, in metres; a thing that falls or rises, so much of its way.
static const float MostBow = 0.09;
static const float Splash = 0.2;

struct InfoTargets
{
    float4 Info : SV_Target0;
};

struct InfoFragment
{
    float4 Position : SV_Position;
    float Level : TEXCOORD0;
    float2 Rest : TEXCOORD1;
};

struct TouchFragment
{
    float4 Position : SV_Position;
    float2 Place : TEXCOORD0;
    nointerpolation uint Touch : TEXCOORD1;
};

float4 OverWindow(float2 place, float2 windowMin)
{
    float2 share = (place - windowMin) / WindowSize;
    return float4(share.x * 2 - 1, 1 - share.y * 2, 0.5, 1);
}

InfoFragment InfoVertex(uint vertex : SV_VertexID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    WaterFrame water = LoadWaterFrame(frame);
    WaterBody body = LoadWaterBody(frame, Pass.Row);
    float3 normal;
    float2 uv;
    InfoFragment output;
    float3 place = RestAt(body, vertex, normal, uv, output.Rest);
    output.Position = OverWindow(place.xz, water.WindowMin);
    output.Level = place.y;
    return output;
}

InfoTargets InfoPixel(InfoFragment input)
{
    FrameData frame = LoadFrame(Pass.Frame);
    WaterBody body = LoadWaterBody(frame, Pass.Row);
    float4 map = MapAt(frame, body, input.Rest);
    InfoTargets output;
    output.Info = float4(input.Level, map.a, map.xy + body.Drift);
    return output;
}

struct Touch
{
    float3 Position;
    float Radius;
    float3 Velocity;
    float Padding;
};

Touch LoadTouch(FrameData frame, WaterFrame water, uint index)
{
    return Buffers[frame.Water].Load<Touch>(water.Touches + index * 32);
}

// How far round a touch the water moves with it.
float TouchReach(Touch touch)
{
    return max(touch.Radius * 1.5, WindowSize / WindowTexels * 2);
}

TouchFragment TouchVertex(uint vertex : SV_VertexID, uint index : SV_InstanceID)
{
    static const float2 Corners[6] = { float2(-1, -1), float2(1, -1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(-1, 1) };
    FrameData frame = LoadFrame(Pass.Frame);
    WaterFrame water = LoadWaterFrame(frame);
    Touch touch = LoadTouch(frame, water, index);
    float reach = TouchReach(touch) + length(touch.Velocity.xz) * water.RippleSeconds;
    TouchFragment output;
    output.Place = touch.Position.xz + Corners[vertex] * reach;
    output.Position = OverWindow(output.Place, water.RipplesMin);
    output.Touch = index;
    return output;
}

float Bump(float2 away, float reach)
{
    float share = saturate(1 - length(away) / reach);
    return share * share * (3 - 2 * share);
}

float4 TouchPixel(TouchFragment input) : SV_Target0
{
    FrameData frame = LoadFrame(Pass.Frame);
    WaterFrame water = LoadWaterFrame(frame);
    Touch touch = LoadTouch(frame, water, input.Touch);
    float2 texel = (input.Place - water.WindowMin) / WindowSize * WindowTexels;
    float level = Textures[water.Info].Load(int3(texel, 0)).r;
    if (any(texel < 0) || any(texel >= WindowTexels) || abs(touch.Position.y - level) > touch.Radius + 0.4)
    {
        return 0;
    }

    float reach = TouchReach(touch);
    float2 away = input.Place - touch.Position.xz;
    float2 moved = touch.Velocity.xz * water.RippleSeconds;
    float speed = length(touch.Velocity.xz);
    float now = Bump(away, reach);
    // Water piles up before a mover and sinks behind it, which leaves a bow wave and a wake.
    float bow = min(0.06 * speed, MostBow);
    float height = (now - Bump(away + moved, reach)) * bow;
    height += touch.Velocity.y * water.RippleSeconds * now * Splash;
    float foam = now * water.RippleSeconds * (saturate(speed / 3) * 1.5 + saturate(abs(touch.Velocity.y) / 3 - 0.2) * 3);
    return float4(height, 0, foam, 0);
}

float4 BeforeAt(FrameData frame, WaterFrame water, float2 place)
{
    float2 uv = (place - water.RipplesMin) / WindowSize;
    if (any(saturate(uv) != uv))
    {
        return 0;
    }

    return Textures[water.RipplesBefore].SampleLevel(Samplers[frame.ClampSampler], uv, 0);
}

// The height a neighbour draws a place toward: its own where a bank stands there, which throws the ripples back.
float NeighbourAt(FrameData frame, WaterFrame water, int2 texel, float2 from, int2 way, float own)
{
    float depth = Textures[water.Info].Load(int3(clamp(texel + way, 0, int(WindowTexels) - 1), 0)).g;
    return depth > 0 ? BeforeAt(frame, water, from + float2(way) * WindowSize / WindowTexels).r : own;
}

[numthreads(8, 8, 1)]
void StepMain(uint3 id : SV_DispatchThreadID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    WaterFrame water = LoadWaterFrame(frame);
    RWTexture2D<float4> output = RWTextures[Pass.Output];
    int2 texel = int2(id.xy);
    float4 here = Textures[water.Info].Load(int3(texel, 0));
    if (here.r < NoWater || here.g <= 0)
    {
        output[id.xy] = float4(0, 0, 0, 1);
        return;
    }

    float size = WindowSize / WindowTexels;
    float seconds = water.RippleSeconds;
    float2 from = water.WindowMin + (float2(id.xy) + 0.5) * size - here.ba * seconds;
    float4 before = BeforeAt(frame, water, from);
    float left = NeighbourAt(frame, water, texel, from, int2(-1, 0), before.r);
    float right = NeighbourAt(frame, water, texel, from, int2(1, 0), before.r);
    float back = NeighbourAt(frame, water, texel, from, int2(0, -1), before.r);
    float ahead = NeighbourAt(frame, water, texel, from, int2(0, 1), before.r);
    float2 bends = float2(left + right, back + ahead) - 2 * before.r;
    float run = RippleRun / size;
    float speed = (before.g + (bends.x + bends.y) * run * run * seconds) * exp(-RippleDrag * seconds);
    float height = (before.r + speed * seconds) * exp(-RippleRest * seconds);
    float2 inside = min(float2(id.xy) + 0.5, WindowTexels - 0.5 - float2(id.xy));
    height *= smoothstep(0, RippleEdge, min(inside.x, inside.y));
    float foam = max(before.b * exp(-seconds / water.FoamLife), saturate((abs(height) - 0.08) * 6));
    float2 gathered = 1 + FocusReach * bends / (size * size);
    output[id.xy] = float4(height, speed, min(foam, 0.75), 1 / max(gathered.x * gathered.y, 0.3));
}
