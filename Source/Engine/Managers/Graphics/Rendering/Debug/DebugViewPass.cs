using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Debug;

/// <summary>
/// Draws one of the G-buffer's targets or the depth over the output in place of the lit frame, black where nothing was drawn, while
/// <see cref="Renderer.DebugView"/> asks for one; outlines and added passes still draw over it.
/// </summary>
internal sealed class DebugViewPass : IDisposable
{
    private readonly GpuPipeline _pipeline;
    private readonly ColorTarget[] _target = new ColorTarget[1];

    public DebugViewPass(GraphicsDevice device, ShaderLibrary shaders, PixelFormat colorFormat)
    {
        ShaderBytecode vertexShader = shaders.Load("DebugView", "VertexMain");
        ShaderBytecode pixelShader = shaders.Load("DebugView", "PixelMain");
        PixelFormat[] formats = new PixelFormat[] { colorFormat };
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        description.CullMode = CullMode.None;
        description.Name = "Debug view";
        _pipeline = device.CreateGraphicsPipeline(description);
    }

    public void Execute(RenderContext context, DebugView view)
    {
        if (view == DebugView.Lit)
        {
            return;
        }

        CommandList commands = context.Commands;
        GpuTexture[] gBuffer = context.GBuffer.Targets;
        for (int index = 0; index < gBuffer.Length; index++)
        {
            commands.Barrier(gBuffer[index], ResourceState.ShaderRead);
        }

        commands.Barrier(context.Depth, ResourceState.ShaderRead);
        commands.Barrier(context.ColorTarget, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(context.ColorTarget, LoadAction.Load);
        commands.BeginRendering(_target);
        Viewport viewport = new Viewport(0, 0, context.Width, context.Height);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.Width, context.Height);
        commands.SetPipeline(_pipeline);
        Vector2 renderSize = new Vector2(context.RenderWidth, context.RenderHeight);
        Vector2 outputSize = new Vector2(context.Width, context.Height);
        DebugViewConstants constants = new DebugViewConstants(context.FrameBuffer, view, renderSize / outputSize);
        commands.PushConstants(constants);
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose()
    {
        _pipeline.Dispose();
    }
}
