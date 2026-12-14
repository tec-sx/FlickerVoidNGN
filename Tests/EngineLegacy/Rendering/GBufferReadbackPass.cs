using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;

namespace FlickerVoid.EngineLegacy.Rendering.Tests;

/// <summary>Copies one of the G-buffer's targets into a readback buffer once the passes before it drew the frame.</summary>
internal sealed class GBufferReadbackPass(Func<GBuffer, ITexture> target, IBuffer readback) : IRenderPass
{
    /// <summary>The format of the target it copied, known once it ran.</summary>
    public PixelFormat Format { get; private set; }

    /// <summary>The target it copied, known once it ran.</summary>
    public ITexture? Texture { get; private set; }

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        ITexture texture = target(context.GBuffer);
        Texture = texture;
        Format = texture.Description.Format;
        context.Commands.Barrier(texture, ResourceState.CopySource);
        context.Commands.CopyTextureToBuffer(texture, readback, 0);
    }

    public void Dispose()
    {
    }
}
