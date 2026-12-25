using System;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering.Frame;
using Straylight.Engine.Graphics.Rendering.Skinning;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Rendering.Geometry;

/// <summary>
/// MSAA 4x for a picture lit once a pixel: <see cref="Draw"/> draws what the geometry pass drew (the draws that pass sorted, so it
/// follows it at once) once more, its depth alone at four samples a pixel (Scene.hlsl's CoverageMain, the same vertices, swaying
/// and posed as there), and <see cref="Resolve"/> mixes the lit picture's pixels on edges by it into the screen targets' upscaled
/// picture (CoverageResolve.hlsl). Whole surfaces are drawn first and without a pixel shader, the fastest a GPU draws; only a
/// cutout's pixels, and all while a house is cut open, are asked.
/// The depth exists only from the first <see cref="Draw"/> to <see cref="Release"/>, and the pipelines from the first draw on.
/// </summary>
internal sealed class CoveragePass : IDisposable
{
    private const int GroupSize = 8;
    private const int Sways = 1;
    private const int TwoSided = 2;
    private const int Holed = 4;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly MaterialTable _materials;
    private readonly ColorTarget[] _noColors = Array.Empty<ColorTarget>();
    private readonly GpuPipeline?[] _pipelines = new GpuPipeline?[8];
    private GpuPipeline? _resolve;
    private GpuTexture? _depth;

    public CoveragePass(GraphicsDevice device, ShaderLibrary shaders, MaterialTable materials)
    {
        _device = device;
        _shaders = shaders;
        _materials = materials;
    }

    /// <summary>The bytes of GPU memory held now.</summary>
    public long Memory
    {
        get
        {
            GpuTexture? depth = _depth;
            if (depth == null)
            {
                return 0;
            }

            return (long)depth.Description.Width * depth.Description.Height * 16;
        }
    }

    /// <summary>Draws the frame's solid parts into the depth of four samples, made here when there is none of the frame's size.</summary>
    public void Draw(RenderContext context)
    {
        GpuTexture depth = Ensure(context.RenderWidth, context.RenderHeight);
        int seen = Sort(context);
        CommandList commands = context.Commands;
        commands.Barrier(depth, ResourceState.DepthWrite);
        DepthTarget clearDepth = new DepthTarget(depth, LoadAction.Clear);
        commands.BeginRendering(_noColors, clearDepth);
        Viewport viewport = new Viewport(0, 0, context.RenderWidth, context.RenderHeight);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.RenderWidth, context.RenderHeight);
        for (int kind = 0; kind < _pipelines.Length; kind++)
        {
            if ((seen & (1 << kind)) != 0)
            {
                GpuPipeline pipeline = GetPipeline(kind);
                commands.SetPipeline(pipeline);
                context.Runs.SendGroup(context, kind);
            }
        }

        commands.EndRendering();
    }

    /// <summary>Writes the lit picture, its edges mixed by the samples' depths, into the targets' upscaled picture.</summary>
    public void Resolve(RenderContext context)
    {
        CommandList commands = context.Commands;
        ScreenTargets targets = context.Targets;
        GpuTexture output = targets.Upscaled!;
        GpuTexture depth = _depth!;
        commands.Barrier(targets.Hdr, ResourceState.ShaderRead);
        commands.Barrier(targets.Depth, ResourceState.ShaderRead);
        commands.Barrier(depth, ResourceState.ShaderRead);
        commands.Barrier(output, ResourceState.ShaderWrite);
        commands.SetPipeline(_resolve!);
        CoverageConstants constants = new CoverageConstants();
        constants.Scene = targets.Hdr.BindlessIndex;
        constants.Depth = targets.Depth.BindlessIndex;
        constants.Coverage = depth.BindlessIndex;
        constants.Output = output.BindlessIndex;
        commands.PushConstants(constants);
        int groupsX = (targets.Width + GroupSize - 1) / GroupSize;
        int groupsY = (targets.Height + GroupSize - 1) / GroupSize;
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(output, ResourceState.ShaderRead);
    }

    /// <summary>Drops the depth of four samples; the device releases it once the GPU is done with it.</summary>
    public void Release()
    {
        if (_depth != null)
        {
            _depth.Dispose();
            _depth = null;
        }
    }

    public void Dispose()
    {
        Release();
        for (int kind = 0; kind < _pipelines.Length; kind++)
        {
            GpuPipeline? pipeline = _pipelines[kind];
            if (pipeline != null)
            {
                pipeline.Dispose();
            }
        }

        if (_resolve != null)
        {
            _resolve.Dispose();
        }
    }

    private GpuTexture Ensure(int width, int height)
    {
        GpuTexture? depth = _depth;
        if (depth != null && depth.Description.Width == width && depth.Description.Height == height)
        {
            return depth;
        }

        Release();
        if (_resolve == null)
        {
            ShaderBytecode resolve = _shaders.Load("CoverageResolve", "ResolveMain");
            ComputePipelineDescription description = new ComputePipelineDescription(resolve);
            description.Name = "Coverage resolve";
            _resolve = _device.CreateComputePipeline(description);
        }

        TextureDescription samples = new TextureDescription(width, height, ScreenTargets.DepthFormat, TextureUsage.DepthStencil | TextureUsage.ShaderRead);
        samples.Samples = 4;
        samples.Name = "Coverage depth";
        depth = _device.CreateTexture(samples);
        _depth = depth;
        return depth;
    }

    /// <summary>A pipeline by whether its vertices sway, both sides are drawn and its pixels are asked, made the first time one is drawn.</summary>
    private GpuPipeline GetPipeline(int kind)
    {
        GpuPipeline? made = _pipelines[kind];
        if (made != null)
        {
            return made;
        }

        string entry = "CoverageVertexMain";
        if ((kind & Sways) != 0)
        {
            entry = "CoverageSwayVertexMain";
        }

        ShaderBytecode vertexShader = _shaders.Load("Scene", entry);
        ShaderBytecode? pixelShader = null;
        if ((kind & Holed) != 0)
        {
            pixelShader = _shaders.Load("Scene", "CoverageMain");
        }

        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertexShader, pixelShader, Array.Empty<PixelFormat>());
        description.DepthFormat = ScreenTargets.DepthFormat;
        description.Depth = new DepthState(true, true);
        description.CullMode = CullMode.Back;
        if ((kind & TwoSided) != 0)
        {
            description.CullMode = CullMode.None;
        }

        description.Samples = 4;
        description.Name = "Coverage";
        made = _device.CreateGraphicsPipeline(description);
        _pipelines[kind] = made;
        return made;
    }

    /// <summary>Sorts each draw the geometry pass drew into its kind in that pass's place, and says which kinds there are, a bit each.</summary>
    private int Sort(RenderContext context)
    {
        DrawList draws = context.Draws;
        int[] groups = draws.Group;
        Cutaway cut = context.Scene.Cutaway;
        bool cuts = cut.OpensRoom || cut.OpensHouse;
        int seen = 0;
        for (int draw = 0; draw < draws.Count; draw++)
        {
            if (groups[draw] == DrawList.Left)
            {
                continue;
            }

            MaterialFlags flags = draws.MaterialFlags[draw];
            int kind = 0;
            int master = draws.Master[draw];
            if (master != MaterialTable.NoMaster)
            {
                MasterFile file = _materials.GetMasterFile(master);
                if (file.Sways)
                {
                    kind = Sways;
                }
            }

            if ((flags & MaterialFlags.TwoSided) != 0)
            {
                kind |= TwoSided;
            }

            if (cuts || (flags & MaterialFlags.Cutout) != 0)
            {
                kind |= Holed;
            }

            groups[draw] = kind;
            seen |= 1 << kind;
        }

        return seen;
    }
}
