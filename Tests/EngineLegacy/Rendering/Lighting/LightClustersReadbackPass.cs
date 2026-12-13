using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Lighting;

/// <summary>
/// Copies the light clusters the GPU built into a readback buffer once the passes before it ran, and keeps the camera, view and
/// lights they were built from, so the CPU can build the same clusters to compare.
/// </summary>
internal sealed class LightClustersReadbackPass(IBuffer readback) : IRenderPass
{
    public bool Copied { get; private set; }

    public Camera Camera { get; private set; }

    public CameraView View { get; private set; }

    public LightBounds[] Lights { get; private set; } = [];

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        Camera = context.Camera;
        View = context.View;
        Lights = [.. context.LightBounds];
        Copied = context.LightClusterBuffer is not null;
        if (context.LightClusterBuffer is not { } clusters)
        {
            return;
        }

        context.Commands.Barrier(clusters, ResourceState.CopySource);
        context.Commands.CopyBuffer(clusters, 0, readback, 0, LightCullPass.BufferSize);
        context.Commands.Barrier(clusters, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
    }
}
