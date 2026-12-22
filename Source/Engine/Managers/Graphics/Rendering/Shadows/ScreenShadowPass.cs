using System;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>Works out contact shadows and ambient occlusion from the scene's depth and normals into the screen shadows target, a pixel a thread.</summary>
internal sealed class ScreenShadowPass : IDisposable
{
    private const int GroupSize = 8;

    private readonly GpuPipeline _pipeline;

    public ScreenShadowPass(GraphicsDevice device, ShaderLibrary shaders)
    {
        ShaderBytecode shader = shaders.Load("ScreenShadows", "ComputeMain");
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = "Screen shadows";
        _pipeline = device.CreateComputePipeline(description);
    }

    public void Execute(RenderContext context)
    {
        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(targets.GBuffer.Normal, ResourceState.ShaderRead);
        commands.Barrier(targets.ScreenShadows, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline);
        ScreenShadowConstants constants = new ScreenShadowConstants(context.FrameBuffer, targets.ScreenShadows.BindlessIndex);
        commands.PushConstants(constants);
        int groupsX = (context.RenderWidth + GroupSize - 1) / GroupSize;
        int groupsY = (context.RenderHeight + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(targets.ScreenShadows, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        _pipeline.Dispose();
    }
}
