using System;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>
/// Lays the view's transition over its picture after the outlines and before any pass added after them, so never over an interface:
/// keeps a copy of the picture when asked, dissolves it away over the next pictures and fades a colour over them. It records
/// nothing while there is no transition, and lets the copy go once no dissolve needs it.
/// </summary>
internal sealed class TransitionPass : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly GpuPipeline _pipeline;
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private readonly uint _linearOutput;
    private GpuTexture? _held;
    private bool _holds;

    public TransitionPass(GraphicsDevice device, ShaderLibrary shaders, PixelFormat outputFormat)
    {
        _device = device;
        ShaderBytecode vertexShader = shaders.Load("Transition", "VertexMain");
        ShaderBytecode pixelShader = shaders.Load("Transition", "PixelMain");
        PixelFormat[] formats = new PixelFormat[] { outputFormat };
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        description.CullMode = CullMode.None;
        description.Blend = BlendMode.Premultiplied;
        description.Name = "Transition";
        _pipeline = device.CreateGraphicsPipeline(description);
        if (outputFormat.IsSrgb())
        {
            _linearOutput = 1;
        }
    }

    /// <summary>Whether a picture is held for a dissolve.</summary>
    public bool Holds
    {
        get
        {
            return _held is not null;
        }
    }

    /// <summary>Keeps the next picture drawn, before this frame's transition lies over it.</summary>
    public void Hold()
    {
        _holds = true;
    }

    public void Execute(RenderContext context, in ScreenTransition transition)
    {
        CommandList commands = context.Commands;
        GpuTexture output = context.ColorTarget;
        bool dissolves = transition.Dissolve > 0 && _held is not null;
        if (_holds)
        {
            _holds = false;
            Keep(commands, output);
            dissolves = false;
        }
        else if (transition.Dissolve <= 0 && _held is not null)
        {
            _held.Dispose();
            _held = null;
        }

        if (!dissolves && transition.Fade <= 0)
        {
            return;
        }

        TransitionConstants constants = new TransitionConstants();
        constants.FadeColor = transition.FadeColor;
        constants.Fade = Math.Clamp(transition.Fade, 0, 1);
        constants.Held = GpuLight.None;
        if (dissolves)
        {
            GpuTexture held = _held!;
            if (held.State != ResourceState.ShaderRead)
            {
                commands.Barrier(held, ResourceState.ShaderRead);
            }

            constants.Held = held.BindlessIndex;
            constants.Dissolve = Math.Clamp(transition.Dissolve, 0, 1);
        }

        constants.LinearOutput = _linearOutput;
        commands.Barrier(output, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(output, LoadAction.Load);
        commands.BeginRendering(_target);
        int width = output.Description.Width;
        int height = output.Description.Height;
        Viewport viewport = new Viewport(0, 0, width, height);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, width, height);
        commands.SetPipeline(_pipeline);
        commands.PushConstants(constants);
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose()
    {
        if (_held is not null)
        {
            _held.Dispose();
            _held = null;
        }

        _pipeline.Dispose();
    }

    // The copy is made anew when the picture's size or format changed since the last one.
    private void Keep(CommandList commands, GpuTexture output)
    {
        TextureDescription wanted = output.Description;
        if (_held is not null)
        {
            TextureDescription kept = _held.Description;
            if (kept.Width != wanted.Width || kept.Height != wanted.Height || kept.Format != wanted.Format)
            {
                _held.Dispose();
                _held = null;
            }
        }

        if (_held is null)
        {
            TextureDescription description = new TextureDescription(wanted.Width, wanted.Height, wanted.Format, TextureUsage.ShaderRead | TextureUsage.CopyDestination);
            description.Name = "Transition picture held";
            _held = _device.CreateTexture(description);
        }

        commands.Barrier(output, ResourceState.CopySource);
        commands.Barrier(_held, ResourceState.CopyDestination);
        commands.CopyTexture(output, _held);
        commands.Barrier(output, ResourceState.RenderTarget);
    }
}
