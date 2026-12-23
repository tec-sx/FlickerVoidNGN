// The scene shader (SceneSurface.hlsl): the geometry pass of the materials without a master, which read their surface as the
// Painted master does, and the vertex and outline stages every master shares.

#include "SceneSurface.hlsl"

Surface SurfaceAt(FrameData frame, VertexOutput input, Draw draw, Material material)
{
    return ReadSurface(input, draw, material);
}

#include "Geometry.hlsl"

// Where Vulkan puts the four samples of a pixel, from its centre.
static const float2 SampleOffsets[4] = { float2(-0.125, -0.375), float2(0.375, -0.125), float2(-0.375, 0.125), float2(0.125, 0.375) };

// The coverage pass (CoveragePass.cs) draws the scene's depth once more at four samples a pixel and writes nothing else: the
// mask is the samples the paint covers, all of them but for a cutout whose edge may cross the pixel (its paint at the centre is
// nearer to the cutoff than it changes over a pixel): there the paint is asked at each sample's own place, so a leaf's edge is cut
// four times as finely as the G-buffer cuts it. What the cutaway cuts away is left out as there.
uint CoverageMain(VertexOutput input) : SV_Coverage
{
    FrameData frame = LoadFrame(Scene.Frame);
    Draw draw = LoadDraw(frame, input.Draw);
    Material material = LoadMaterial(frame, draw.Material);
    float2 uv = input.Uv;
    uint texture = PaintTexture(draw, material, uv);
    float2 right = ddx(uv);
    float2 down = ddy(uv);
    float paint = 1;
    if (material.Cutoff > 0)
    {
        paint = Textures[texture].SampleGrad(Samplers[draw.Sampler], uv, right, down).a * draw.BaseColor.a;
    }

    float change = abs(ddx(paint)) + abs(ddy(paint));
    if (IsCut(frame, draw, input.WorldPosition, input.Position.xy) || paint < material.Cutoff - change)
    {
        discard;
    }

    if (paint >= material.Cutoff + change)
    {
        return 15;
    }

    uint mask = 0;
    for (uint index = 0; index < 4; index++)
    {
        float2 at = uv + right * SampleOffsets[index].x + down * SampleOffsets[index].y;
        float there = Textures[texture].SampleGrad(Samplers[draw.Sampler], at, right, down).a * draw.BaseColor.a;
        if (there >= material.Cutoff)
        {
            mask |= 1u << index;
        }
    }

    return mask;
}
