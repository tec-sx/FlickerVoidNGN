using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;
using Straylight.Engine.Managers.Graphics.Rendering.Geometry;
using Straylight.Engine.Managers.Graphics.Rendering.Skinning;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>
/// Draws the outlines of meshes with an outline colour over the output, like a custom depth stencil: their silhouettes in their
/// colours into a mask, whatever stands in front of them, then a line <see cref="Renderer.OutlineWidth"/> pixels wide around them.
/// The mask exists from the first frame with an outline.
/// </summary>
internal sealed class OutlinePass : IDisposable
{
    private const PixelFormat MaskFormat = PixelFormat.Rgba8UNorm;

    private readonly GraphicsDevice _device;
    private readonly GpuPipeline _silhouettes;
    private readonly GpuPipeline _line;
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private GpuTexture? _mask;

    public OutlinePass(GraphicsDevice device, ShaderLibrary shaders, PixelFormat outputFormat)
    {
        _device = device;
        ShaderBytecode silhouetteVertex = shaders.Load("Scene", "SilhouetteVertexMain");
        ShaderBytecode silhouettePixel = shaders.Load("Scene", "OutlineMain");
        PixelFormat[] maskFormats = new PixelFormat[] { MaskFormat };
        GraphicsPipelineDescription silhouettes = new GraphicsPipelineDescription(silhouetteVertex, silhouettePixel, maskFormats);
        silhouettes.CullMode = CullMode.None;
        silhouettes.Name = "Outline silhouettes";
        _silhouettes = device.CreateGraphicsPipeline(silhouettes);
        ShaderBytecode lineVertex = shaders.Load("Outline", "VertexMain");
        ShaderBytecode linePixel = shaders.Load("Outline", "PixelMain");
        PixelFormat[] outputFormats = new PixelFormat[] { outputFormat };
        GraphicsPipelineDescription line = new GraphicsPipelineDescription(lineVertex, linePixel, outputFormats);
        line.CullMode = CullMode.None;
        line.Name = "Outline";
        _line = device.CreateGraphicsPipeline(line);
    }

    public void Execute(RenderContext context, int width)
    {
        if (!HasOutlines(context))
        {
            return;
        }

        GpuTexture mask = EnsureMask(context.Width, context.Height);
        CommandList commands = context.Commands;
        Viewport viewport = new Viewport(0, 0, context.Width, context.Height);
        commands.Barrier(mask, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(mask, LoadAction.Clear, Vector4.Zero);
        commands.BeginRendering(_target);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.Width, context.Height);
        commands.SetPipeline(_silhouettes);
        DrawSilhouettes(context);
        commands.EndRendering();

        commands.Barrier(mask, ResourceState.ShaderRead);
        commands.Barrier(context.ColorTarget, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(context.ColorTarget, LoadAction.Load);
        commands.BeginRendering(_target);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.Width, context.Height);
        commands.SetPipeline(_line);
        OutlineConstants constants = new OutlineConstants(mask.BindlessIndex, (uint)width);
        commands.PushConstants(constants);
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose()
    {
        if (_mask != null)
        {
            _mask.Dispose();
        }

        _line.Dispose();
        _silhouettes.Dispose();
    }

    private static bool HasOutlines(RenderContext context)
    {
        DrawList draws = context.Draws;
        Vector4[] outlines = context.Scene.Meshes.Outline;
        for (int draw = 0; draw < draws.Count; draw++)
        {
            int row = draws.Row[draw];
            if (row >= 0 && draws.InView[draw] && outlines[row].W > 0)
            {
                return true;
            }
        }

        ReadOnlySpan<SkinnedCopyDraw> skinned = context.SkinnedCopies;
        for (int index = 0; index < skinned.Length; index++)
        {
            if (skinned[index].InView > 0 && skinned[index].Outline.W > 0)
            {
                return true;
            }
        }

        return false;
    }

    // The silhouette carries the outline's colour from the draw's record, so the line takes the colour of the mesh it surrounds.
    private static void DrawSilhouettes(RenderContext context)
    {
        CommandList commands = context.Commands;
        DrawList draws = context.Draws;
        Vector4[] outlines = context.Scene.Meshes.Outline;
        GpuBuffer? boundIndices = null;
        for (int draw = 0; draw < draws.Count; draw++)
        {
            int row = draws.Row[draw];
            GpuBuffer? indices = draws.Indices[draw];
            if (!draws.InView[draw] || indices == null)
            {
                continue;
            }

            SceneConstants constants = new SceneConstants(context.FrameBuffer, (uint)draw);
            int instances = 1;
            SkinnedCopyDraw skinned;
            if (context.TryGetSkinnedCopies(draw, out skinned))
            {
                if (skinned.Outline.W <= 0)
                {
                    continue;
                }

                constants.Copies = skinned.Copies.BindlessIndex;
                instances = skinned.InView;
            }
            else if (row < 0 || outlines[row].W <= 0)
            {
                continue;
            }

            if (!ReferenceEquals(indices, boundIndices))
            {
                commands.SetIndexBuffer(indices, IndexFormat.UInt32);
                boundIndices = indices;
            }

            commands.PushConstants(constants);
            commands.DrawIndexed(draws.IndexCount[draw], instances, draws.FirstIndex[draw]);
        }
    }

    /// <summary>Remakes the mask when the size changes; the device releases the old one once the GPU is done with it.</summary>
    private GpuTexture EnsureMask(int width, int height)
    {
        GpuTexture? mask = _mask;
        if (mask != null && mask.Description.Width == width && mask.Description.Height == height)
        {
            return mask;
        }

        if (mask != null)
        {
            mask.Dispose();
        }

        TextureUsage usage = TextureUsage.RenderTarget | TextureUsage.ShaderRead;
        TextureDescription description = new TextureDescription(width, height, MaskFormat, usage);
        description.Name = "Outline mask";
        mask = _device.CreateTexture(description);
        _mask = mask;
        return mask;
    }
}
