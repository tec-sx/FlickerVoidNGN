using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Textures;

namespace FlickerVoid.EngineLegacy.Ui.Drawing;

/// <summary>
/// Blends textures drawn on the GPU (the interface's drawing, stages) over a target with one triangle each, alpha premultiplied, in
/// display colours, made linear on an sRGB target.
/// </summary>
internal sealed class UiRenderer : IDisposable
{
    private readonly IPipeline _pipeline;
    private readonly bool _linearOutput;

    public UiRenderer(IGraphicsDevice device, ShaderLibrary shaders, PixelFormat targetFormat)
    {
        _linearOutput = targetFormat is PixelFormat.Bgra8UNormSrgb or PixelFormat.Rgba8UNormSrgb;
        GraphicsPipelineDescription description = new()
        {
            VertexShader = shaders.Load("GameUi", "VertexMain"),
            PixelShader = shaders.Load("GameUi", "PixelMain"),
            ColorFormats = [targetFormat],
            CullMode = CullMode.None,
            Blend = BlendMode.Premultiplied,
            Name = "Game UI",
        };
        _pipeline = device.CreateGraphicsPipeline(description);
    }

    /// <summary>Draws a readable texture over the target with its top left corner at a pixel of the target, alpha premultiplied in sRGB.</summary>
    public void DrawLayer(ICommandList commands, ITexture target, ITexture layer, int x, int y)
    {
        int left = Math.Max(x, 0);
        int top = Math.Max(y, 0);
        int right = Math.Min(x + layer.Description.Width, target.Description.Width);
        int bottom = Math.Min(y + layer.Description.Height, target.Description.Height);
        if (right <= left || bottom <= top)
        {
            return;
        }

        commands.Barrier(target, ResourceState.RenderTarget);
        commands.BeginRendering([new ColorTarget(target)]);
        commands.SetViewport(new Viewport(0, 0, target.Description.Width, target.Description.Height));
        commands.SetScissor(left, top, right - left, bottom - top);
        commands.SetPipeline(_pipeline);
        uint linear = _linearOutput ? 1u : 0u;
        uint srgb = layer.Description.Format is PixelFormat.Bgra8UNormSrgb or PixelFormat.Rgba8UNormSrgb ? 1u : 0u;
        commands.PushConstants(new GameUiConstants(layer.BindlessIndex, linear, x, y, srgb));
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose() => _pipeline.Dispose();
}
