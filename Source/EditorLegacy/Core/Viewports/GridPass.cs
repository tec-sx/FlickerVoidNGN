using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;

namespace FlickerVoid.EditorLegacy.Core.Viewports;

/// <summary>
/// Draws the ground grid through the origin over the finished image, hidden by the scene in front of it, whose depth it reads at
/// the render size; add it after the post-processing pass.
/// </summary>
public sealed class GridPass : IRenderPass
{
    private readonly IPipeline _pipeline;

    public GridPass(IGraphicsDevice device, ShaderLibrary shaders, PixelFormat colorFormat)
    {
        GraphicsPipelineDescription description = new()
        {
            VertexShader = shaders.Load("Grid", "VertexMain"),
            PixelShader = shaders.Load("Grid", "PixelMain"),
            ColorFormats = [colorFormat],
            CullMode = CullMode.None,
            Blend = BlendMode.AlphaBlend,
            Name = "Grid",
        };
        _pipeline = device.CreateGraphicsPipeline(description);
    }

    /// <summary>World units between the thin lines.</summary>
    public float CellSize { get; set; } = 1;

    /// <summary>World units between the strong lines.</summary>
    public float MajorCellSize { get; set; } = 10;

    public float Opacity { get; set; } = 1;

    public bool Visible { get; set; } = true;

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        if (!Visible)
        {
            return;
        }

        ICommandList commands = context.Commands;
        commands.Barrier(context.Depth, ResourceState.ShaderRead);
        commands.Barrier(context.ColorTarget, ResourceState.RenderTarget);
        ColorTarget color = new(context.ColorTarget, LoadAction.Load);
        commands.BeginRendering([color]);
        commands.SetViewport(new Viewport(0, 0, context.Width, context.Height));
        commands.SetScissor(0, 0, context.Width, context.Height);
        commands.SetPipeline(_pipeline);
        Matrix4x4 viewProjection = context.View.ViewProjection;
        Matrix4x4.Invert(viewProjection, out Matrix4x4 inverse);
        Vector4 depthColumn = new(viewProjection.M13, viewProjection.M23, viewProjection.M33, viewProjection.M43);
        Vector4 wColumn = new(viewProjection.M14, viewProjection.M24, viewProjection.M34, viewProjection.M44);
        Vector2 depthScale = new Vector2(context.RenderWidth, context.RenderHeight) / new Vector2(context.Width, context.Height);
        GridConstants constants = new(inverse, depthColumn, wColumn, CellSize, MajorCellSize, Opacity, context.Depth.BindlessIndex, depthScale);
        commands.PushConstants(constants);
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose()
    {
        _pipeline.Dispose();
    }
}
