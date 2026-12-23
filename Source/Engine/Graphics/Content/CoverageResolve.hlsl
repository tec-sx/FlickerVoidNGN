// MSAA 4x for a picture lit once a pixel (CoveragePass.cs): the solid scene's depth was drawn once more at four samples a pixel,
// and each pixel on an edge becomes the mean of four lit colours, a sample's the colour of the pixel, among its own and the eight
// around, whose depth is the sample's. A pixel whose four samples lie on the plane through its own depth is inside a surface and
// is copied, so paint is never filtered, and so is one whose samples agree with each other and not with it. A sample no neighbour
// is four times nearer to than the pixel itself keeps the pixel's colour: a thing that covers no pixel centre nearby, or a hole
// a master cut that the coverage does not know. A thread a pixel.

#include "Frame.hlsl"

// The bindless textures once more, read sample by sample.
Texture2DMS<float4> SampledTextures[] : register(t0, space1);

struct CoverageConstants
{
    uint Scene;
    uint Depth;
    uint Coverage;
    uint Output;
};

[[vk::push_constant]] ConstantBuffer<CoverageConstants> Pass : register(b0, space0);

// Where Vulkan puts the four samples, from the pixel's centre.
static const float2 SampleOffsets[4] = { float2(-0.125, -0.375), float2(0.375, -0.125), float2(-0.375, 0.125), float2(0.125, 0.375) };
static const int2 Around[8] = { int2(-1, -1), int2(0, -1), int2(1, -1), int2(-1, 0), int2(1, 0), int2(-1, 1), int2(0, 1), int2(1, 1) };

[numthreads(8, 8, 1)]
void ResolveMain(uint3 id : SV_DispatchThreadID)
{
    RWTexture2D<float4> output = RWTextures[Pass.Output];
    uint width;
    uint height;
    output.GetDimensions(width, height);
    if (any(id.xy >= uint2(width, height)))
    {
        return;
    }

    int2 pixel = int2(id.xy);
    int2 last = int2(width, height) - 1;
    Texture2D scene = Textures[Pass.Scene];
    Texture2D depths = Textures[Pass.Depth];
    float4 own = scene.Load(int3(pixel, 0));
    float center = depths.Load(int3(pixel, 0)).r;
    float samples[4];
    float2 slope = 0;
    float least = 1;
    float most = 0;
    float gap = 1;
    for (uint index = 0; index < 4; index++)
    {
        samples[index] = SampledTextures[Pass.Coverage].Load(pixel, index).r;
        slope += (samples[index] - center) * SampleOffsets[index];
        least = min(least, samples[index]);
        most = max(most, samples[index]);
        gap = min(gap, abs(samples[index] - center));
    }

    // The least squares plane through the centre: the offsets' squares sum to 0.3125 on each axis, their products to nothing.
    slope /= 0.3125;
    float fine = 1e-4 * center + 1e-6;
    float bound = 0.05 * (abs(slope.x) + abs(slope.y)) + fine;
    float worst = 0;
    for (uint index = 0; index < 4; index++)
    {
        worst = max(worst, abs(samples[index] - center - dot(slope, SampleOffsets[index])));
    }

    // Inside a surface; or the four samples agree with each other and not with the pixel, which then shows what the coverage
    // does not know: water over its bed, a plant a master thinned pixel by pixel. Both keep the pixel as it was lit.
    if (worst <= bound || gap > 2 * (most - least) + fine)
    {
        output[pixel] = own;
        return;
    }

    float around[8];
    for (uint place = 0; place < 8; place++)
    {
        int2 at = clamp(pixel + Around[place], 0, last);
        around[place] = depths.Load(int3(at, 0)).r;
    }

    float4 sum = 0;
    float weights = 0;
    for (uint index = 0; index < 4; index++)
    {
        float nearest = abs(samples[index] - center) * 0.25;
        int2 from = pixel;
        for (uint place = 0; place < 8; place++)
        {
            float off = abs(around[place] - samples[index]);
            if (off < nearest)
            {
                nearest = off;
                from = clamp(pixel + Around[place], 0, last);
            }
        }

        // Weighed against its brightness, so that one bright sample does not eat the edge before the tone curve.
        float4 color = scene.Load(int3(from, 0));
        float weight = 1 / (1 + dot(color.rgb, float3(0.2126, 0.7152, 0.0722)));
        sum += color * weight;
        weights += weight;
    }

    output[pixel] = sum / weights;
}
