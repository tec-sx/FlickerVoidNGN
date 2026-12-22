using System;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Rendering.Post;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Rendering.Sky;

/// <summary>
/// Fills what the scene left empty in the lit scene with the mood's sky, before the depth fade and the grade, while the renderer's
/// sky is on: a gradient from the ground through the horizon to the zenith, which looks on screen as its colours were picked
/// whatever the mood's grade (over a mood's canvas a thin wash the paper shows through), and over it the sun's and moon's discs as
/// light, which bloom; a scene's painted mask lays its clouds and band over the gradient.
/// </summary>
internal sealed class SkyPass : IDisposable
{
    private const int GroupSize = 8;

    private readonly GpuPipeline _pipeline;
    private readonly FrameBufferRing _data;

    public SkyPass(GraphicsDevice device, ShaderLibrary shaders, int framesInFlight)
    {
        ShaderBytecode shader = shaders.Load("Sky", "ComputeMain");
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = "Sky";
        _pipeline = device.CreateComputePipeline(description);
        _data = new FrameBufferRing(device, framesInFlight, BufferUsage.ShaderRead, "Sky");
    }

    public void Execute(RenderContext context)
    {
        if (!context.Sky)
        {
            return;
        }

        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        LightingMood mood = context.Mood;
        RenderScene scene = context.Scene;
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(targets.Hdr, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline);
        float orthographic = 0;
        if (context.View.Projection.M34 == 0)
        {
            orthographic = 1;
        }

        uint mask = GpuLight.None;
        float north = 0;
        if (scene.HasSky)
        {
            mask = LightGatherPass.GetIndexOrNone(context.Textures, scene.Sky.Mask);
            north = scene.Sky.North;
        }

        GpuSky sky = GpuSky.From(mood, north);
        _data.Advance();
        GpuBuffer data = _data.Get(GpuSky.Size);
        ReadOnlySpan<GpuSky> skySpan = new ReadOnlySpan<GpuSky>(in sky);
        ReadOnlySpan<byte> skyBytes = MemoryMarshal.AsBytes(skySpan);
        data.Write(skyBytes);
        SkyConstants constants = new SkyConstants();
        constants.Grade = Grading.From(mood);
        constants.CanvasTint = mood.CanvasTint;
        constants.Canvas = LightGatherPass.GetIndexOrNone(context.Textures, context.Canvas);
        constants.Frame = context.FrameBuffer;
        constants.Output = targets.Hdr.BindlessIndex;
        constants.WrapSampler = context.Sampler.BindlessIndex;
        constants.Orthographic = orthographic;
        constants.Data = data.BindlessIndex;
        constants.Mask = mask;
        commands.PushConstants(constants);
        int groupsX = (targets.Width + GroupSize - 1) / GroupSize;
        int groupsY = (targets.Height + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        _data.Dispose();
        _pipeline.Dispose();
    }
}
