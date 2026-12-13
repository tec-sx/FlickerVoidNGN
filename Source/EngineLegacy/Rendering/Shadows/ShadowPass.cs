using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;

namespace FlickerVoid.EngineLegacy.Rendering.Shadows;

/// <summary>Draws the depth of the sun and of every shadow-casting light into its tile of the shadow atlas.</summary>
internal sealed class ShadowPass : IRenderPass
{
    private readonly ShadowRenderer _shadows;

    public ShadowPass(IGraphicsDevice device, ShaderLibrary shaders)
    {
        _shadows = new ShadowRenderer(device, shaders);
    }

    public void Prepare(RenderContext context)
    {
        context.ShadowAtlas = _shadows.Atlas.BindlessIndex;
    }

    public void Execute(RenderContext context)
    {
        _shadows.Draw(context.Commands, context.FrameBuffer, context.ShadowViews, context.Draws, context.Statistics);
    }

    public void Dispose()
    {
        _shadows.Dispose();
    }
}
