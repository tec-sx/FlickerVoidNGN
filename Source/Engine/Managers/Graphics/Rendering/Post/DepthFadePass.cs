using System;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>
/// Lays the camera's depth tone (<see cref="RenderContext.DepthFade"/>) on the lit scene before the grade, by each object's depth:
/// what stands nearer than the focus is burned and what lies farther loses its colour (the near shadow is the lighting's); and lays
/// the mood's haze, melting what lies beyond its start into its colour. Skipped when neither changes the picture.
/// </summary>
internal sealed class DepthFadePass : IDisposable
{
    private const int GroupSize = 8;

    private readonly GpuPipeline _pipeline;

    public DepthFadePass(GraphicsDevice device, ShaderLibrary shaders)
    {
        ShaderBytecode shader = shaders.Load("DepthFade", "ComputeMain");
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = "Depth fade";
        _pipeline = device.CreateComputePipeline(description);
    }

    public void Execute(RenderContext context)
    {
        if (!context.DepthFade.IsVisible && context.Mood.HazeDensity <= 0)
        {
            return;
        }

        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(targets.GBuffer.ObjectDepth, ResourceState.ShaderRead);
        commands.Barrier(targets.Hdr, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline);
        Grading grade = Grading.From(context.Mood);
        DepthFadeConstants constants = new DepthFadeConstants(grade, context.FrameBuffer, targets.Hdr.BindlessIndex);
        commands.PushConstants(constants);
        int groupsX = (context.RenderWidth + GroupSize - 1) / GroupSize;
        int groupsY = (context.RenderHeight + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        _pipeline.Dispose();
    }
}
