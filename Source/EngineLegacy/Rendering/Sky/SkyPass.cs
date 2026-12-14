using System.Runtime.InteropServices;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Rendering.PostProcessing;

namespace FlickerVoid.EngineLegacy.Rendering.Sky;

/// <summary>
/// Fills what the scene left empty in the lit scene with the mood's sky, before the depth fade, the upscale and the grade, while
/// the renderer's <see cref="SceneRenderer.Sky"/> is on: a gradient from the ground through the horizon to the zenith, which looks
/// on screen as its colours were picked whatever the mood's grade (over a mood's canvas a thin wash the paper shows through), and
/// over it the sun's and moon's discs as light, which bloom.
/// </summary>
public sealed class SkyPass : IRenderPass
{
    private const int GroupSize = 8;

    private readonly IPipeline _pipeline;
    private readonly FrameBufferRing _data;

    public SkyPass(IGraphicsDevice device, ShaderLibrary shaders, int framesInFlight)
    {
        ComputePipelineDescription description = new() { ComputeShader = shaders.Load("Sky", "ComputeMain"), Name = "Sky" };
        _pipeline = device.CreateComputePipeline(description);
        _data = new FrameBufferRing(device, framesInFlight);
    }

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        if (!context.Sky)
        {
            return;
        }

        ICommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(targets.Hdr, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline);
        uint canvas = GpuLight.None;
        if (context.Canvas.Image is { } image)
        {
            canvas = image.BindlessIndex;
        }

        float orthographic = 0;
        if (context.View.Projection.M34 == 0)
        {
            orthographic = 1;
        }

        uint mask = GpuLight.None;
        float north = 0;
        if (context.Scene.Sky is { } painted)
        {
            ITexture maskTexture = context.Textures.Get(painted.Mask);
            mask = maskTexture.BindlessIndex;
            north = painted.North;
        }

        GpuSky sky = GpuSky.From(context.Mood, north);
        _data.Advance();
        IBuffer data = _data.Get(Marshal.SizeOf<GpuSky>());
        data.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<GpuSky>(in sky)));
        Grading grade = Grading.From(context.Mood);
        SkyConstants constants = new(grade, context.Canvas.File.Tint, canvas, context.FrameBuffer, targets.Hdr.BindlessIndex, context.Sampler.BindlessIndex, orthographic, data.BindlessIndex, mask);
        commands.PushConstants(constants);
        commands.Dispatch((targets.Width + GroupSize - 1) / GroupSize, (targets.Height + GroupSize - 1) / GroupSize);
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        _pipeline.Dispose();
        _data.Dispose();
    }
}
