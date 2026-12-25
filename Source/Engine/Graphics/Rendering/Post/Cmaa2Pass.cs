using System;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Rendering.Post;

/// <summary>
/// Smooths the staircases of the graded picture with CMAA2 (Cmaa2.hlsl) on its way into the output: the post pass grades into the
/// picture <see cref="Prepare"/> gives, two compute steps find the edges and blend their shapes, and one draw writes the output and
/// leaves it in the RenderTarget state. The picture and the working memory exist only from <see cref="Prepare"/> to <see cref="Release"/>,
/// and the pipelines from the first of them on.
/// </summary>
internal sealed class Cmaa2Pass : IDisposable
{
    /// <summary>The control words before the quads: the dispatch's three group counts, the two list counts and room to eight.</summary>
    private const int ControlSize = 32;

    /// <summary>The quads a group of Cmaa2.hlsl's EdgesMain keeps of its sixteen across.</summary>
    private const int QuadsAGroup = 14;

    private readonly GraphicsDevice _device;
    private readonly ShaderLibrary _shaders;
    private readonly PixelFormat _format;
    private readonly ColorTarget[] _output = new ColorTarget[1];
    private GpuPipeline? _clear;
    private GpuPipeline? _edges;
    private GpuPipeline? _shapes;
    private GpuPipeline? _apply;
    private GpuTexture? _graded;
    private GpuBuffer? _work;
    private Cmaa2Constants _constants;

    public Cmaa2Pass(GraphicsDevice device, ShaderLibrary shaders, PixelFormat outputFormat)
    {
        _device = device;
        _shaders = shaders;
        _format = outputFormat;
    }

    /// <summary>The bytes of GPU memory held now.</summary>
    public long Memory
    {
        get
        {
            GpuTexture? graded = _graded;
            GpuBuffer? work = _work;
            if (graded == null || work == null)
            {
                return 0;
            }

            long picture = (long)graded.Description.Width * graded.Description.Height * 4;
            return picture + work.Description.Size;
        }
    }

    /// <summary>The picture of the output's size and format to grade into, made with the working memory when there is none of that size.</summary>
    public GpuTexture Prepare(int width, int height)
    {
        GpuTexture? graded = _graded;
        if (graded != null && graded.Description.Width == width && graded.Description.Height == height)
        {
            return graded;
        }

        Release();
        MakePipelines();
        TextureDescription picture = new TextureDescription(width, height, _format, TextureUsage.RenderTarget | TextureUsage.ShaderRead);
        picture.Name = "Graded";
        graded = _device.CreateTexture(picture);
        int quadsX = (width + 1) / 2;
        int quadsY = (height + 1) / 2;
        long quads = (long)quadsX * quadsY;
        long pixels = (long)width * height;
        long candidateLimit = Math.Max(pixels / 4, 1);
        long itemLimit = Math.Max(pixels / 2, 1);
        long candidates = ControlSize + (quads * 8);
        long items = candidates + (candidateLimit * 4);
        long size = items + (itemLimit * 8);
        BufferUsage usage = BufferUsage.ShaderRead | BufferUsage.ShaderWrite | BufferUsage.Indirect;
        BufferDescription memory = new BufferDescription(size, usage);
        memory.Name = "CMAA2 work";
        GpuBuffer work = _device.CreateBuffer(memory);
        Cmaa2Constants constants = new Cmaa2Constants();
        constants.Source = graded.BindlessIndex;
        constants.Work = work.BindlessIndex;
        constants.Width = (uint)width;
        constants.Height = (uint)height;
        constants.Candidates = (uint)candidates;
        constants.CandidateLimit = (uint)candidateLimit;
        constants.Items = (uint)items;
        constants.ItemLimit = (uint)itemLimit;
        _constants = constants;
        _graded = graded;
        _work = work;
        return graded;
    }

    /// <summary>Smooths the picture graded since <see cref="Prepare"/> into the output.</summary>
    public void Execute(CommandList commands, GpuTexture output)
    {
        GpuTexture graded = _graded!;
        GpuBuffer work = _work!;
        int width = graded.Description.Width;
        int height = graded.Description.Height;
        int quadsX = (width + 1) / 2;
        int quadsY = (height + 1) / 2;
        int groupsX = (quadsX + QuadsAGroup - 1) / QuadsAGroup;
        int groupsY = (quadsY + QuadsAGroup - 1) / QuadsAGroup;
        commands.Barrier(graded, ResourceState.ShaderRead);
        commands.Barrier(work, ResourceState.ShaderWrite);
        commands.SetPipeline(_clear!);
        commands.PushConstants(_constants);
        commands.Dispatch(1);
        commands.Barrier(ResourceState.ShaderWrite, ResourceState.ShaderWrite);
        commands.SetPipeline(_edges!);
        commands.PushConstants(_constants);
        commands.Dispatch(groupsX, groupsY);
        commands.Barrier(ResourceState.ShaderWrite, ResourceState.ShaderWrite);
        commands.Barrier(ResourceState.ShaderWrite, ResourceState.IndirectArgument);
        commands.SetPipeline(_shapes!);
        commands.PushConstants(_constants);
        commands.DispatchIndirect(work);
        commands.Barrier(work, ResourceState.ShaderRead);
        commands.Barrier(output, ResourceState.RenderTarget);
        _output[0] = new ColorTarget(output, LoadAction.DontCare);
        commands.BeginRendering(_output);
        Viewport viewport = new Viewport(0, 0, width, height);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, width, height);
        commands.SetPipeline(_apply!);
        commands.PushConstants(_constants);
        commands.Draw(3);
        commands.EndRendering();
    }

    /// <summary>Gives the picture and the working memory back, when there are any.</summary>
    public void Release()
    {
        GpuTexture? graded = _graded;
        if (graded != null)
        {
            graded.Dispose();
            _graded = null;
        }

        GpuBuffer? work = _work;
        if (work != null)
        {
            work.Dispose();
            _work = null;
        }
    }

    public void Dispose()
    {
        Release();
        _apply?.Dispose();
        _shapes?.Dispose();
        _edges?.Dispose();
        _clear?.Dispose();
    }

    private void MakePipelines()
    {
        if (_apply != null)
        {
            return;
        }

        _clear = CreateCompute("ClearMain", "CMAA2 clear");
        _edges = CreateCompute("EdgesMain", "CMAA2 edges");
        _shapes = CreateCompute("ShapesMain", "CMAA2 shapes");
        ShaderBytecode vertexShader = _shaders.Load("Cmaa2", "VertexMain");
        ShaderBytecode pixelShader = _shaders.Load("Cmaa2", "ApplyMain");
        PixelFormat[] formats = new PixelFormat[] { _format };
        GraphicsPipelineDescription apply = new GraphicsPipelineDescription(vertexShader, pixelShader, formats);
        apply.CullMode = CullMode.None;
        apply.Name = "CMAA2 apply";
        _apply = _device.CreateGraphicsPipeline(apply);
    }

    private GpuPipeline CreateCompute(string entry, string name)
    {
        ShaderBytecode shader = _shaders.Load("Cmaa2", entry);
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = name;
        return _device.CreateComputePipeline(description);
    }
}
