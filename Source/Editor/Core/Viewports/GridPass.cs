using System.Numerics;

using Straylight.Editor.Core.Overlays;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Core.Viewports;

/// <summary>
/// Draws the ground grid through the origin over the finished image, hidden by the scene in front of it, whose depth it reads at
/// the render size; add it after the post-processing pass.
/// </summary>
public sealed class GridPass : IRenderPass
{
    private readonly GpuPipeline _pipeline;
    private readonly ColorTarget[] _target = new ColorTarget[1];

    public GridPass(GraphicsDevice device, ResourceManager resources, PixelFormat colorFormat)
    {
        ShaderLibrary shaders = new ShaderLibrary(resources, OverlayPass.Folder);
        ShaderBytecode vertex = shaders.Load("Grid", "VertexMain");
        ShaderBytecode pixel = shaders.Load("Grid", "PixelMain");
        PixelFormat[] formats = new PixelFormat[] { colorFormat };
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertex, pixel, formats);
        description.CullMode = CullMode.None;
        description.Blend = BlendMode.AlphaBlend;
        description.Name = "Grid";
        _pipeline = device.CreateGraphicsPipeline(description);
    }

    public string Name
    {
        get { return "Grid"; }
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

        CommandList commands = context.Commands;
        GpuTexture depth = context.Targets.Depth;
        commands.Barrier(depth, ResourceState.ShaderRead);
        commands.Barrier(context.ColorTarget, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(context.ColorTarget, LoadAction.Load);
        commands.BeginRendering(_target);
        Viewport viewport = new Viewport(0, 0, context.Width, context.Height);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.Width, context.Height);
        commands.SetPipeline(_pipeline);
        Matrix4x4 viewProjection = context.View.ViewProjection;
        Matrix4x4.Invert(viewProjection, out Matrix4x4 inverse);
        Vector4 depthColumn = new(viewProjection.M13, viewProjection.M23, viewProjection.M33, viewProjection.M43);
        Vector4 wColumn = new(viewProjection.M14, viewProjection.M24, viewProjection.M34, viewProjection.M44);
        Vector2 depthScale = new Vector2(context.RenderWidth, context.RenderHeight) / new Vector2(context.Width, context.Height);
        GridConstants constants = new(inverse, depthColumn, wColumn, CellSize, MajorCellSize, Opacity, depth.BindlessIndex, depthScale);
        commands.PushConstants(constants);
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose()
    {
        _pipeline.Dispose();
    }
}
