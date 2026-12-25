// What an eye in the water sees (Underwater.cs). NearVertex and NearPixel draw the water over the eye from straight above, as high as
// its waves lift it there; UnderMain then lays the water over every pixel whose place before the lens lies under it: the light's
// colours lost on the way through it, the water's own lit into it, darker the deeper, the net of light on what lies in it, sheets of
// sunlight, and where the surface crosses the lens its dark edge.

#include "Caustics.hlsl"
#include "Shading.hlsl"
#include "Water.hlsl"

[[vk::push_constant]] ConstantBuffer<WaterConstants> Pass : register(b0, space0);

// How far the eye sees through the clearest water with nothing in it.
static const float FarthestWater = 120;

// The surface's edge across the lens, as a share of the picture's height.
static const float EdgeWidth = 0.005;

static const uint ShadeSteps = 6;

// The sheets of sunlight: eight ripples as Caustics.hlsl has them, longer ones, for the light of small ones mixes a little way down.
static const float4 SheetX[2] = { float4(4.07, -4.38, 3.63, -11.18), float4(-0.6, 8.44, -5.59, 3.47) };
static const float4 SheetZ[2] = { float4(0.5, 7.75, 4.65, 3.1), float4(4.86, 4.78, 4.37, 12.53) };

struct NearFragment
{
    float4 Position : SV_Position;
    float Height : TEXCOORD0;
    float2 Rest : TEXCOORD1;
};

NearFragment NearVertex(uint vertex : SV_VertexID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    WaterFrame water = LoadWaterFrame(frame);
    WaterBody body = LoadWaterBody(frame, Pass.Row);
    WaterVertex moved = LoadWaterVertex(frame, water, body, vertex);
    float2 share = (moved.World.xz - water.NearMin) / water.NearSize;
    NearFragment output;
    output.Position = float4(share.x * 2 - 1, 1 - share.y * 2, 0.5, 1);
    output.Height = moved.World.y;
    output.Rest = moved.Rest;
    return output;
}

// How high the water stands there and its row and 1, but for dry ground and water with its bed over the eye.
float4 NearPixel(NearFragment input) : SV_Target0
{
    FrameData frame = LoadFrame(Pass.Frame);
    WaterFrame water = LoadWaterFrame(frame);
    WaterBody body = LoadWaterBody(frame, Pass.Row);
    float height = input.Height - water.NearLevel;
    float depth = MapAt(frame, body, input.Rest).a;
    if (depth <= 0 || height - depth > 0.5)
    {
        discard;
    }

    return float4(height, Pass.Row + 1, 0, 0);
}

// How much brighter or darker the sun's sheets make a ray through the water, from -1 to 1 about. Each ripple of the surface brightens
// and darkens the light in even sheets that lean as the sun does; what a ray gathers of a sheet, the water taking `lost` of it a metre,
// is a known integral, so there are no steps to see.
float Sheets(float3 origin, float3 direction, float reach, float height, float3 toSun, float lost, float time)
{
    float2 lean = toSun.xz / toSun.y;
    float2 entered = origin.xz + lean * height;
    float2 moved = direction.xz - lean * direction.y;
    float left = exp(-lost * reach);
    float sum = 0;
    for (uint half = 0; half < 2; half++)
    {
        float4 number = sqrt(SheetX[half] * SheetX[half] + SheetZ[half] * SheetZ[half]);
        float4 turn = SheetX[half] * entered.x + SheetZ[half] * entered.y - 0.9 * sqrt(number) * time;
        float4 run = SheetX[half] * moved.x + SheetZ[half] * moved.y;
        float4 last = turn + run * reach;
        float4 gathered = lost * sin(turn) + run * cos(turn) - left * (lost * sin(last) + run * cos(last));
        sum += dot(gathered / (lost * lost + run * run), 1);
    }

    return sum * lost / max(1 - left, 1e-4) / 1.4;
}

// The share of the sun that comes through whatever stands over the water, along a ray from under so much of it: each place takes what
// falls where its light came through the surface.
float SunAlong(FrameData frame, float3 origin, float3 direction, float reach, float height, float3 toSun, uint2 pixel)
{
    if (frame.SunShadow == None)
    {
        return 1;
    }

    static const float Pattern[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    float offset = (Pattern[(pixel.y & 3) * 4 + (pixel.x & 3)] + 0.5) / 16;
    float lit = 0;
    for (uint index = 0; index < ShadeSteps; index++)
    {
        float share = (index + offset) / ShadeSteps;
        float3 place = origin + direction * reach * share * share;
        float under = max(origin.y + height - place.y, 0);
        lit += SampleShadow(frame, frame.SunShadow, place + toSun * (under / toSun.y), 0, 0);
    }

    return lit / ShadeSteps;
}

[numthreads(8, 8, 1)]
void UnderMain(uint3 id : SV_DispatchThreadID)
{
    FrameData frame = LoadFrame(Pass.Frame);
    if (any(id.xy >= uint2(frame.TargetSize)))
    {
        return;
    }

    WaterFrame water = LoadWaterFrame(frame);
    float2 pixel = float2(id.xy) + 0.5;
    float3 lens = WorldAtPixel(frame, pixel, 0);
    float2 uv = (lens.xz - water.NearMin) / water.NearSize;
    float4 over = Textures[water.Near].SampleLevel(Samplers[frame.ClampSampler], uv, 0);
    float height = over.r + water.NearLevel - lens.y;
    if (over.g < 1)
    {
        return;
    }

    // How many pixels the surface lies over the pixel's place on the lens.
    float2 climb = float2(WorldAtPixel(frame, pixel + float2(1, 0), 0).y, WorldAtPixel(frame, pixel + float2(0, 1), 0).y) - lens.y;
    float pixels = height / max(length(climb), 1e-7);
    float width = EdgeWidth * frame.TargetSize.y + 0.5;
    if (pixels < -width)
    {
        return;
    }

    RWTexture2D<float4> output = RWTextures[Pass.Output];
    float4 color = output[id.xy];
    WaterBody body = LoadWaterBody(frame, uint(over.g + 0.5) - 1);
    WaterLook look = body.Look;
    float depth = Textures[frame.Depth].Load(int3(id.xy, 0)).r;
    float3 end = WorldAtPixel(frame, pixel, depth);
    float3 direction = normalize(WorldAtPixel(frame, pixel, 1) - lens);
    float reach = depth < 1 ? min(distance(end, lens), FarthestWater) : FarthestWater;

    // The light at the middle of what the eye sees of the water, that came down to there.
    float3 toSun = -normalize(frame.SunDirection);
    float3 bent = SunInWater(toSun);
    float3 lost = look.Absorption + look.Murk;
    float mean = max(dot(lost, 1.0 / 3), 0.02);
    float seen = (1 - exp(-mean * reach)) / mean;
    float3 middle = lens + direction * seen * 0.6;
    float down = max(height + lens.y - middle.y, 0);
    float3 indoorPoint = IndoorPoint(lens, 0);
    float3 ambient = frame.Ambient * IndoorAmbient(frame, indoorPoint) + SampleProbes(frame, lens, 0, -direction);
    float3 sunLight = frame.SunLight * (1 - frame.Ambient);
    if (any(sunLight > 0))
    {
        sunLight *= SunAlong(frame, lens, direction, min(reach, 24), height, bent, id.xy);
    }

    float3 lamps = 0;
    ByteAddressBuffer buffer = Buffers[ClusterBufferIndex(frame)];
    uint2 range = buffer.Load<uint2>(frame.ClustersOffset + FindCluster(frame, pixel, middle) * 8);
    for (uint index = 0; index < range.y; index++)
    {
        Light lamp = LoadLight(frame, buffer.Load<uint>(frame.IndicesOffset + (range.x + index) * 4));
        float3 toLamp;
        lamps += IncomingLight(frame, lamp, middle, 0, 0, false, toLamp);
    }

    float sheets = Sheets(lens, direction, min(reach, 24), height, bent, max(0.6 * mean, 0.1), water.Time);
    float shafts = pow(saturate(0.5 + 0.8 * sheets), 3) * look.Shafts;
    float toward = Phase(dot(direction, bent), 0.55);
    float3 light = ambient + lamps + sunLight * (0.45 + 0.2 * toward + 1.5 * shafts * (0.4 + 0.6 * toward));
    light *= exp(-(look.Absorption + 0.5 * look.Murk) * down);

    // What lies in the water stands in its net of light, unless it is the surface itself.
    float drawn = Textures[water.Surface].Load(int3(id.xy, 0)).a;
    float deep = height + lens.y - end.y;
    if (drawn == 0 && depth < 1)
    {
        color.rgb *= NetOn(frame, water, body, end, deep, toSun, sunLight, ambient + lamps);
    }

    // Where nothing stands in the water it goes on without end.
    float3 kept = depth < 1 ? exp(-lost * reach) : 0;
    float hidden = depth < 1 ? 1 - exp(-(look.Murk + 0.25 * mean) * reach) : 1;
    float3 under = color.rgb * kept + look.Scatter * light * hidden;

    // The surface climbs the lens a little: a dark edge, and light caught under it.
    float edge = 1 - smoothstep(0, width, abs(pixels));
    float lip = saturate(pixels / width - 0.5) * exp(-pixels / (4 * width));
    color.rgb = pixels > 0 ? under + look.Scatter * light * 2 * lip : color.rgb;
    color.rgb *= 1 - 0.65 * edge;
    color.a = pixels > 0 ? max(color.a, hidden) : color.a;
    output[id.xy] = color;
}
