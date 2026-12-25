// The Ground master: the Terrain extension's layers, blended by a tile's picture (TileMapBuilder.cs: its colour, its tone and damp,
// its layers, one band under the other, a texel a sample, and a last row with the colours the season gives the layers). A layer lies
// on the ground's plane, a metre of the world being a share of its painting; the paint that stands higher covers the lower where two
// meet (Mishustin, "Advanced Terrain Texture Splatting", 2013), and its relief tilts the normal.

#include "HexTiling.hlsli"

static const float MapWide = 65;
static const float MapHigh = 196;
static const int SeasonRow = 195;
static const float MapLast = 64;

// The bytes of a layer's values: its painting, its relief, its scale and whether it is scattered.
static const uint LayerStride = 16;

// How much more a layer's relief counts than its weight where two meet, so their border follows the strokes.
static const float HeightReach = 4;

// How far, in cells, the border between two layers wanders off the samples' lines, and over how many metres.
static const float WanderReach = 0.45;
static const float WanderAcross = 1.3;

// A layer's broad patches: how many metres across, for the warm and cool ones and for the light and dark ones.
static const float WarmthAcross = 11;
static const float LightAcross = 4.3;

// The patches the season comes in, in metres, and the most a colour of it gives back of its layer's light (TerrainSeason.MostShare).
static const float SeasonAcross = 5;
static const float SeasonShare = 16;

static const float LeastWeight = 0.004;

struct Layer
{
    uint Painting;
    uint Relief;
    float Scale;
    float Scatter;
};

// A layer at a pixel: its paint, how high it stands about its own middle, and its slope over the plane it lies on, a metre.
struct LayerPaint
{
    float4 Paint;
    float Height;
    float2 Slope;
};

// A plane a layer lies on: a place in metres and its change to the next pixels.
struct Plane
{
    float2 At;
    float2 X;
    float2 Y;
};

Layer LoadLayer(uint number, uint material)
{
    FrameData frame = LoadFrame(Scene.Frame);
    uint at = material * MaterialUnit + MasterParametersOffset + number * LayerStride;
    uint4 values = Buffers[frame.Materials].Load<uint4>(at);
    Layer layer;
    layer.Painting = values.x;
    layer.Relief = values.y;
    layer.Scale = max(asfloat(values.z), 0.01);
    layer.Scatter = asfloat(values.w);
    return layer;
}

Plane PlaneOf(float2 at)
{
    Plane plane;
    plane.At = at;
    plane.X = ddx(at);
    plane.Y = ddy(at);
    return plane;
}

// Smooth noise over a plane between -1 and 1, its blobs a unit across.
float PatchNoise(float2 place)
{
    int2 cell = int2(floor(place));
    float2 inside = place - cell;
    inside = inside * inside * (3 - 2 * inside);
    float near = lerp(HexHash(cell).x, HexHash(cell + int2(1, 0)).x, inside.x);
    float far = lerp(HexHash(cell + int2(0, 1)).x, HexHash(cell + int2(1, 1)).x, inside.x);
    return lerp(near, far, inside.y) * 2 - 1;
}

// What a layer's colour is multiplied by at a place, so no stretch of it is quite like the next: warmer and cooler, lighter and
// darker in broad patches, as a painter lays a field in.
float3 PatchesAt(float2 place, uint number, float variation)
{
    float2 apart = number * 37.7;
    float warmth = PatchNoise(place / WarmthAcross + apart);
    float light = 0.7 * PatchNoise(place / LightAcross + apart) + 0.3 * PatchNoise(place / (LightAcross * 0.43) - apart);
    float3 patches = 1 + warmth * float3(0.24, 0.05, -0.26);
    patches *= 1 + light * 0.32;
    return lerp(1, patches, variation);
}

HexTiles TilesOf(Layer layer, float2 place)
{
    if (layer.Scatter > 0.5)
    {
        return FindHexTiles(place);
    }

    HexTiles tiles = (HexTiles)0;
    tiles.Weights = float3(1, 0, 0);
    return tiles;
}

// The layer's paint in the colour of the season (TerrainSeason.cs), which takes it patch by patch as it comes.
float3 TurnWithSeason(Texture2D map, uint number, float2 place, float3 paint)
{
    float4 season = map.Load(int3(number, SeasonRow, 0));
    float gone = saturate(season.a * 1.6 - 0.6 * (0.5 + 0.5 * PatchNoise(place / SeasonAcross)));
    float value = dot(paint, float3(0.2126, 0.7152, 0.0722));
    return lerp(paint, season.rgb * season.rgb * (SeasonShare * value), gone);
}

LayerPaint ReadLayer(Layer layer, Plane plane, SamplerState sampler)
{
    LayerPaint read;
    read.Paint = float4(0.5, 0.5, 0.5, 1);
    read.Height = 0;
    read.Slope = 0;
    if (layer.Painting == None)
    {
        return read;
    }

    Texture2D painting = Textures[NonUniformResourceIndex(layer.Painting)];
    float2 place = plane.At / layer.Scale;
    float2 placeX = plane.X / layer.Scale;
    float2 placeY = plane.Y / layer.Scale;
    HexTiles tiles = TilesOf(layer, place);
    float4 paint = 0;
    float3 relief = 0;
    float total = 0;
    float middle = 0.5;
    float2 step = 1;
    if (layer.Relief != None)
    {
        Texture2D heights = Textures[NonUniformResourceIndex(layer.Relief)];
        float width;
        float height;
        heights.GetDimensions(width, height);
        float2 size = float2(width, height);
        float2 texelsX = placeX * size;
        float2 texelsY = placeY * size;
        float level = max(0.5 * log2(max(min(dot(texelsX, texelsX), dot(texelsY, texelsY)), 1e-6)), 0);
        step = exp2(level) / size;
        middle = heights.SampleLevel(sampler, 0, 16).r;
    }

    for (int tile = 0; tile < 3; tile++)
    {
        float weight = tiles.Weights[tile];
        if (weight < 0.02)
        {
            continue;
        }

        float2 from = place + tiles.Offsets[tile];
        float4 color = painting.SampleGrad(sampler, from, placeX, placeY);
        float3 stands = middle;
        if (layer.Relief != None)
        {
            Texture2D heights = Textures[NonUniformResourceIndex(layer.Relief)];
            stands.x = heights.SampleGrad(sampler, from, placeX, placeY).r;
            stands.y = heights.SampleGrad(sampler, from + float2(step.x, 0), placeX, placeY).r;
            stands.z = heights.SampleGrad(sampler, from + float2(0, step.y), placeX, placeY).r;
        }

        weight *= lerp(1, stands.x, 0.6);
        paint += color * weight;
        relief += stands * weight;
        total += weight;
    }

    relief /= total;
    read.Paint = paint / total;
    read.Height = relief.x - middle;
    read.Slope = (relief.yz - relief.x) / (step * layer.Scale);
    return read;
}

// The shares of two layers, or three, where they meet: the highest has the place, and those within the depth of it a part. A layer
// that hardly weighs hardly stands, so none begins with an edge.
float3 ShareByHeight(float3 heights, float3 weights, float depth)
{
    float3 stands = heights * HeightReach * saturate(weights * 5) + weights;
    stands = select(weights > LeastWeight, stands, -1000);
    float top = max(stands.x, max(stands.y, stands.z));
    float3 shares = max(stands - top + depth, 0);
    return shares / (shares.x + shares.y + shares.z);
}

// The three heaviest layers round a pixel and their weights, from the four samples about it, each a base and what lies over it.
void FindLayers(Texture2D map, float2 at, out uint3 layers, out float3 weights)
{
    int2 corner = clamp(int2(floor(at)), 0, int(MapLast) - 1);
    float2 inside = saturate(at - corner);
    uint numbers[8];
    float shares[8];
    for (int index = 0; index < 4; index++)
    {
        int2 aside = int2(index & 1, index >> 1);
        float4 control = map.Load(int3(corner + aside + int2(0, MapWide * 2), 0));
        float2 near = select(aside == 1, inside, 1 - inside);
        float share = near.x * near.y;
        numbers[index * 2] = uint(control.r * 255 + 0.5);
        shares[index * 2] = share * (1 - control.b);
        numbers[index * 2 + 1] = uint(control.g * 255 + 0.5);
        shares[index * 2 + 1] = share * control.b;
    }

    for (int later = 1; later < 8; later++)
    {
        for (int earlier = 0; earlier < later; earlier++)
        {
            if (numbers[earlier] == numbers[later])
            {
                shares[earlier] += shares[later];
                shares[later] = 0;
            }
        }
    }

    layers = 0;
    weights = 0;
    for (int place = 0; place < 3; place++)
    {
        int heaviest = 0;
        for (int other = 1; other < 8; other++)
        {
            if (shares[other] > shares[heaviest])
            {
                heaviest = other;
            }
        }

        layers[place] = min(numbers[heaviest], 15u);
        weights[place] = shares[heaviest];
        shares[heaviest] = 0;
    }

    weights /= weights.x + weights.y + weights.z;
}

Surface SurfaceOf(VertexOutput input, Draw draw, Material material, MasterParameters parameters)
{
    SamplerState sampler = Samplers[draw.Sampler];
    Texture2D map = Textures[draw.Texture];
    float3 world = input.WorldPosition;
    float3 normal = normalize(input.Normal);
    Plane ground = PlaneOf(world.xz);
    Plane sideX = PlaneOf(float2(world.z, -world.y));
    Plane sideZ = PlaneOf(float2(world.x, -world.y));

    // The borders wander, but not at the tile's own edge, beyond which its picture says nothing.
    float2 at = input.Uv * float2(MapWide, MapHigh) - 0.5;
    float2 wander = float2(PatchNoise(world.xz / WanderAcross), PatchNoise(world.xz / WanderAcross + 91.3));
    float2 within = saturate(min(at, MapLast - at));
    at += wander * within * WanderReach;
    uint3 numbers;
    float3 weights;
    FindLayers(map, at, numbers, weights);
    LayerPaint paints[3];
    for (int index = 0; index < 3; index++)
    {
        paints[index] = (LayerPaint)0;
        if (weights[index] > LeastWeight)
        {
            Layer layer = LoadLayer(numbers[index], draw.Material);
            paints[index] = ReadLayer(layer, ground, sampler);
            paints[index].Paint.rgb = TurnWithSeason(map, numbers[index], world.xz, paints[index].Paint.rgb);
            paints[index].Paint.rgb *= PatchesAt(world.xz, numbers[index], parameters.Variation);
        }
    }

    float3 heights = float3(paints[0].Height, paints[1].Height, paints[2].Height);
    float3 shares = ShareByHeight(heights, weights, parameters.BlendDepth);
    float4 paint = paints[0].Paint * shares.x + paints[1].Paint * shares.y + paints[2].Paint * shares.z;
    float height = dot(heights, shares);
    float2 slope = paints[0].Slope * shares.x + paints[1].Slope * shares.y + paints[2].Slope * shares.z;
    float3 rise = float3(slope.x, 0, slope.y);

    float startY = cos(radians(parameters.CliffStart));
    float endY = cos(radians(parameters.CliffEnd));
    float steep = saturate((startY - normal.y) / max(startY - endY, 0.001));
    if (parameters.Cliff >= 0 && steep > LeastWeight)
    {
        uint number = min(uint(parameters.Cliff + 0.5), 15u);
        Layer layer = LoadLayer(number, draw.Material);
        LayerPaint fromX = ReadLayer(layer, sideX, sampler);
        LayerPaint fromZ = ReadLayer(layer, sideZ, sampler);
        float2 facing = normal.xz * normal.xz;
        float towardX = facing.x / max(facing.x + facing.y, 1e-4);
        float2 sides = ShareByHeight(float3(fromX.Height, fromZ.Height, 0), float3(towardX, 1 - towardX, 0), parameters.BlendDepth).xy;
        float4 cliffPaint = fromX.Paint * sides.x + fromZ.Paint * sides.y;
        float cliffHeight = fromX.Height * sides.x + fromZ.Height * sides.y;
        float3 cliffRise = float3(0, -fromX.Slope.y, fromX.Slope.x) * sides.x + float3(fromZ.Slope.x, -fromZ.Slope.y, 0) * sides.y;
        float2 over = ShareByHeight(float3(height, cliffHeight, 0), float3(1 - steep, steep, 0), parameters.BlendDepth).xy;
        cliffPaint.rgb = TurnWithSeason(map, number, world.xz, cliffPaint.rgb);
        cliffPaint.rgb *= PatchesAt(world.xz + world.y * 0.7, number, parameters.Variation);
        paint = paint * over.x + cliffPaint * over.y;
        height = height * over.x + cliffHeight * over.y;
        rise = rise * over.x + cliffRise * over.y;
    }

    // The painted tone multiplies, its middle changing nothing; damp darkens as rain does and lays the paint flat.
    float2 toneUv = input.Uv + float2(0, MapWide / MapHigh);
    float4 tone = map.SampleLevel(sampler, toneUv, 0);
    float damp = tone.a;
    float standing = 1 - 0.7 * damp;
    paint.rgb *= tone.rgb * (255.0 / 128.0);
    paint.rgb *= 1 - 0.45 * damp;

    Surface surface = (Surface)0;
    surface.Albedo = paint * draw.BaseColor;
    surface.Albedo.rgb *= material.Tint;
    rise *= standing;
    float3 across = rise - normal * dot(rise, normal);
    surface.Normal = normalize(normal - across * material.ReliefDepth);
    surface.Height = saturate(height + 0.5);
    surface.Impasto = saturate((height + 0.5) * standing / ImpastoCover);
    return surface;
}
