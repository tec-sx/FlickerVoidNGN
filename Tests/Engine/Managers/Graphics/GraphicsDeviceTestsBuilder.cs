using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Tools.ShaderCompiler;

namespace Straylight.Engine.Managers.Graphics.Tests;

/// <summary>
/// Creates the Vulkan device under test with validation on, skipping the test when the machine can't run Vulkan 1.3, and
/// compiles shaders and reads textures back for it. Disposing it fails the test on any error the device logged.
/// </summary>
internal sealed class GraphicsDeviceTestsBuilder : IDisposable
{
    public const int TargetSize = 4;

    private readonly MemoryLogOutput _output = new MemoryLogOutput(256, 65536);
    private readonly Log _log;
    private readonly DxcShaderCompiler _compiler = new DxcShaderCompiler();
    private GraphicsFeatures _features = GraphicsFeatures.RayQueries;
    private bool _withoutAnisotropy;
    private bool _failsLate;
    private string _adapter = "";
    private string? _pipelineCacheFolder;

    public GraphicsDeviceTestsBuilder()
    {
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { _output };
        _log = new Log(options);
    }

    public LogCategory Log => _log.Category("Graphics");

    public GraphicsDeviceTestsBuilder WithFeatures(GraphicsFeatures features)
    {
        _features = features;
        return this;
    }

    /// <summary>Makes the device as on a GPU that cannot filter along a slant.</summary>
    public GraphicsDeviceTestsBuilder WithAdapter(string name)
    {
        _adapter = name;
        return this;
    }

    /// <summary>A device whose constructor fails once all is made, as a driver that fails late does.</summary>
    public GraphicsDeviceTestsBuilder FailingLate()
    {
        _failsLate = true;
        return this;
    }

    public GraphicsDeviceTestsBuilder WithoutAnisotropy()
    {
        _withoutAnisotropy = true;
        return this;
    }

    /// <summary>
    /// Keeps the compiled pipelines in a file in the folder; without it the device keeps none. The cache's bytes stand in for a
    /// driver's, as lavapipe's cache holds nothing to write.
    /// </summary>
    public GraphicsDeviceTestsBuilder WithPipelineCache(string? folder)
    {
        _pipelineCacheFolder = folder;
        return this;
    }

    /// <summary>How many lines of that level or above hold the text.</summary>
    public int CountLogged(LogLevel level, string text)
    {
        _log.Flush();
        int count = 0;
        for (int index = 0; index < _output.Count; index++)
        {
            string line = new string(_output.GetText(index));
            if (_output.GetLevel(index) >= level && line.Contains(text, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    public GraphicsDevice Build()
    {
        try
        {
            return BuildOrThrow();
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }
    }

    /// <summary>As <see cref="Build"/>, but a device that can't be made throws instead of skipping the test.</summary>
    public GraphicsDevice BuildOrThrow()
    {
        GraphicsDeviceOptions options = new GraphicsDeviceOptions();
        options.Validation = true;
        options.Features = _features;
        options.WithoutAnisotropy = _withoutAnisotropy;
        options.StandInFailure = _failsLate;
        options.Adapter = _adapter;
        options.PipelineCacheFolder = _pipelineCacheFolder;
        options.StandInPipelineCache = true;
        return new GraphicsDevice(options, Log);
    }

    public ShaderBytecode Compile(string source, ShaderStage stage)
    {
        ShaderSource shader = new ShaderSource(source, "main", stage);
        ShaderCompileResult result = _compiler.Compile(shader);
        result.Succeeded.Should().BeTrue(result.Messages);
        return new ShaderBytecode(result.Bytecode);
    }

    /// <summary>The buffers and textures that hold memory, for tests of what is let go.</summary>
    public static int CountObjects(GraphicsDevice device)
    {
        GpuMemoryStatistics statistics = new GpuMemoryStatistics();
        device.GetMemory(ref statistics);
        return statistics.Objects;
    }

    public static GpuTexture CreateTarget(GraphicsDevice device)
    {
        TextureDescription description = new TextureDescription(TargetSize, TargetSize, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopySource);
        return device.CreateTexture(description);
    }

    public GpuPipeline CreatePipeline(GraphicsDevice device, string vertexSource, string pixelSource)
    {
        ShaderBytecode vertex = Compile(vertexSource, ShaderStage.Vertex);
        ShaderBytecode pixel = Compile(pixelSource, ShaderStage.Pixel);
        GraphicsPipelineDescription description = new GraphicsPipelineDescription(vertex, pixel, new PixelFormat[] { PixelFormat.Rgba8UNorm });
        description.CullMode = CullMode.None;
        return device.CreateGraphicsPipeline(description);
    }

    public GpuPipeline CreateComputePipeline(GraphicsDevice device, string source)
    {
        ShaderBytecode compute = Compile(source, ShaderStage.Compute);
        ComputePipelineDescription description = new ComputePipelineDescription(compute);
        return device.CreateComputePipeline(description);
    }

    /// <summary>Starts rendering to the target, cleared to the color, with the viewport and scissor covering it.</summary>
    public static void BeginRendering(CommandList commands, GpuTexture target, Vector4 clearColor)
    {
        commands.Barrier(target, ResourceState.RenderTarget);
        ColorTarget[] colors = new ColorTarget[] { new ColorTarget(target, LoadAction.Clear, clearColor) };
        commands.BeginRendering(colors);
        commands.SetViewport(new Viewport(0, 0, TargetSize, TargetSize));
        commands.SetScissor(0, 0, TargetSize, TargetSize);
    }

    /// <summary>Copies a mip level of the texture to the CPU as tightly packed rows of 4-byte pixels.</summary>
    public static uint[] ReadPixels(GraphicsDevice device, GpuTexture texture, int mipLevel = 0)
    {
        TextureDescription description = texture.Description.GetMipDescription(mipLevel);
        int pitch = description.Format.GetCopyRowPitch(description.Width);
        BufferDescription readbackDescription = new BufferDescription((long)pitch * description.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(readbackDescription);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        commands.Barrier(texture, ResourceState.CopySource);
        commands.CopyTextureToBuffer(texture, readback, 0, mipLevel);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();

        return ReadRows(readback, description);
    }

    /// <summary>Reads a texture copied into the buffer, with rows at the copy row pitch, as tightly packed rows of 4-byte pixels.</summary>
    public static uint[] ReadRows(GpuBuffer readback, TextureDescription description)
    {
        int pitch = description.Format.GetCopyRowPitch(description.Width);
        uint[] pixels = new uint[description.Width * description.Height];
        byte[] row = new byte[description.Width * 4];
        for (int y = 0; y < description.Height; y++)
        {
            readback.Read(row, (long)y * pitch);
            Span<uint> destination = pixels.AsSpan(y * description.Width, description.Width);
            MemoryMarshal.Cast<byte, uint>(row).CopyTo(destination);
        }

        return pixels;
    }

    /// <summary>A pixel as Rgba8UNorm bytes read back little-endian.</summary>
    public static uint Rgba(byte r, byte g, byte b, byte a)
    {
        return (uint)(r | g << 8 | b << 16 | a << 24);
    }

    /// <summary>The errors the device logged, one line each.</summary>
    public List<string> GetErrors()
    {
        _log.Flush();
        List<string> errors = new List<string>();
        for (int index = 0; index < _output.Count; index++)
        {
            if (_output.GetLevel(index) >= LogLevel.Error)
            {
                errors.Add(new string(_output.GetText(index)));
            }
        }

        return errors;
    }

    public void Dispose()
    {
        _compiler.Dispose();
        List<string> errors = GetErrors();
        _log.Dispose();
        errors.Should().BeEmpty("the device logged no errors");
    }
}
