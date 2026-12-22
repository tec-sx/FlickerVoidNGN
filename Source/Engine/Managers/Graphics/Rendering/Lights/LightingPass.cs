using System;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>Lights the G-buffer into the HDR target, a pixel a thread, leaving it transparent where nothing was drawn.</summary>
internal sealed class LightingPass : IDisposable
{
    private const int GroupSize = 8;

    private readonly GpuPipeline _pipeline;

    public LightingPass(GraphicsDevice device, ShaderLibrary shaders)
    {
        ShaderBytecode shader = shaders.Load("Lighting", "ComputeMain");
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = "Lighting";
        _pipeline = device.CreateComputePipeline(description);
    }

    public void Execute(RenderContext context)
    {
        CommandList commands = context.Commands;
        GpuTexture[] gBuffer = context.GBuffer.Targets;
        for (int index = 0; index < gBuffer.Length; index++)
        {
            commands.Barrier(gBuffer[index], ResourceState.ShaderRead);
        }

        ScreenTargets targets = context.Targets;
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(targets.Hdr, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline);
        LightingConstants constants = new LightingConstants(context.FrameBuffer, targets.Hdr.BindlessIndex, context.Time, context.FlatLook);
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
