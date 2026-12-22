using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Debug;

/// <summary>
/// Draws textures made on the GPU, such as an interface's drawing or a scene rendered for it, over a target with one triangle
/// each: alpha premultiplied in display colours, made linear on a target that stores linear values, only where the texture lies.
/// </summary>
public sealed class TextureOverlay : IDisposable
{
    private readonly GpuPipeline _pipeline;
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private readonly PixelFormat _targetFormat;
    private readonly uint _linearOutput;

    public TextureOverlay(GraphicsDevice device, ShaderLibrary shaders, PixelFormat targetFormat)
    {
        ShaderBytecode vertexShader = shaders.Load("Overlay", "VertexMain");
        ShaderBytecode pixelShader = shaders.Load("Overlay", "PixelMain");
        PixelFormat[] formats = new PixelFormat[] { targetFormat };
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        description.CullMode = CullMode.None;
        description.Blend = BlendMode.Premultiplied;
        description.Name = "Texture overlay";
        _pipeline = device.CreateGraphicsPipeline(description);
        _targetFormat = targetFormat;
        _linearOutput = 0;
        if (targetFormat.IsSrgb())
        {
            _linearOutput = 1;
        }
    }

    /// <summary>Draws the texture over the target with its top left corner at a pixel of the target, which may lie off it.</summary>
    public void Draw(CommandList commands, GpuTexture target, GpuTexture texture, int x, int y)
    {
        Draw(commands, target, texture, x, y, texture.Description.Width, texture.Description.Height);
    }

    /// <summary>Draws the texture stretched over a width and a height in pixels of the target, each taking its nearest pixel.</summary>
    public void Draw(CommandList commands, GpuTexture target, GpuTexture texture, int x, int y, int width, int height)
    {
        if (target.Description.Format != _targetFormat)
        {
            throw new ArgumentException("The overlay was made for " + _targetFormat + " targets.", nameof(target));
        }

        int targetWidth = target.Description.Width;
        int targetHeight = target.Description.Height;
        int left = Math.Max(x, 0);
        int top = Math.Max(y, 0);
        int right = Math.Min(x + width, targetWidth);
        int bottom = Math.Min(y + height, targetHeight);
        if (right <= left || bottom <= top)
        {
            return;
        }

        if (texture.State != ResourceState.ShaderRead)
        {
            commands.Barrier(texture, ResourceState.ShaderRead);
        }

        commands.Barrier(target, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(target, LoadAction.Load);
        commands.BeginRendering(_target);
        Viewport viewport = new Viewport(0, 0, targetWidth, targetHeight);
        commands.SetViewport(viewport);
        commands.SetScissor(left, top, right - left, bottom - top);
        commands.SetPipeline(_pipeline);
        uint srgbTexture = 0;
        if (texture.Description.Format.IsSrgb())
        {
            srgbTexture = 1;
        }

        Vector2 scale = new Vector2((float)texture.Description.Width / width, (float)texture.Description.Height / height);
        OverlayConstants constants = new OverlayConstants(texture.BindlessIndex, _linearOutput, x, y, scale, srgbTexture);
        commands.PushConstants(constants);
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose()
    {
        _pipeline.Dispose();
    }
}
