using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;

namespace FlickerVoid.EngineLegacy.Rendering.PostProcessing;

/// <summary>
/// Lays the camera's depth tone (<see cref="RenderContext.DepthFade"/>) on the lit scene before the upscale and the grade, by each
/// object's depth: what stands nearer than the focus is burned and what lies farther loses its colour (the near shadow is
/// Lighting.hlsl's); and lays the mood's haze: what lies beyond its start melts into its colour.
/// </summary>
internal sealed class DepthFadePass : IRenderPass
{
    private const int GroupSize = 8;

    private readonly IPipeline _pipeline;

    public DepthFadePass(IGraphicsDevice device, ShaderLibrary shaders)
    {
        ComputePipelineDescription description = new() { ComputeShader = shaders.Load("DepthFade", "ComputeMain"), Name = "Depth fade" };
        _pipeline = device.CreateComputePipeline(description);
    }

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        if (!context.DepthFade.IsVisible && context.Mood.HazeDensity <= 0)
        {
            return;
        }

        ICommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(context.GBuffer.ObjectDepth, ResourceState.ShaderRead);
        commands.Barrier(targets.Hdr, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline);
        Grading grade = Grading.From(context.Mood);
        DepthFadeConstants constants = new(grade, context.FrameBuffer, targets.Hdr.BindlessIndex);
        commands.PushConstants(constants);
        commands.Dispatch((targets.Width + GroupSize - 1) / GroupSize, (targets.Height + GroupSize - 1) / GroupSize);
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        _pipeline.Dispose();
    }
}
