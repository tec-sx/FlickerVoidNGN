using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Xunit;

namespace Straylight.Extensions.Water.Tests.Waves;

/// <summary>
/// Runs Waves.hlsl on the GPU for the places given, skipping the test when the machine has none. Disposing it fails the test on any
/// error the device logged.
/// </summary>
internal sealed class WaveShaderTestsBuilder : IDisposable
{
    private readonly MemoryLogOutput _output = new MemoryLogOutput(64, 16384);
    private readonly Log _log;
    private GraphicsDevice? _device;

    public WaveShaderTestsBuilder()
    {
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { _output };
        _log = new Log(options);
    }

    /// <summary>
    /// Two rows a place: where its water rests (x, z), the time and the share, then the river's distance along, share across, speed
    /// and ripple. The answer's two rows are the offset and the area, then the normal and the river's height.
    /// </summary>
    public Vector4[] Run(in WaterWaves waves, Vector4[] places)
    {
        GraphicsDevice device = Open();
        int size = places.Length * 16;
        byte[] bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "WaveProbe.ComputeMain.spv"));
        using GpuPipeline pipeline = device.CreateComputePipeline(new ComputePipelineDescription(new ShaderBytecode(bytes, "ComputeMain")));
        using GpuBuffer input = device.CreateBuffer(new BufferDescription(256 + size, BufferUsage.ShaderRead, MemoryLocation.Upload));
        input.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<WaterWaves>(in waves)));
        input.Write(MemoryMarshal.AsBytes<Vector4>(places), 256);
        using GpuBuffer output = device.CreateBuffer(new BufferDescription(size, BufferUsage.ShaderWrite | BufferUsage.CopySource, MemoryLocation.Gpu));
        using GpuBuffer read = device.CreateBuffer(new BufferDescription(size, BufferUsage.CopyDestination, MemoryLocation.Readback));
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(output, ResourceState.ShaderWrite);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new Vector2Uint(input.BindlessIndex, output.BindlessIndex));
        commands.Dispatch(places.Length / 2, 1);
        commands.Barrier(output, ResourceState.CopySource);
        commands.CopyBuffer(output, 0, read, 0, size);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        Vector4[] results = new Vector4[places.Length];
        read.Read(MemoryMarshal.AsBytes(results.AsSpan()), 0);
        return results;
    }

    public void Dispose()
    {
        _device?.Dispose();
        _log.Flush();
        for (int index = 0; index < _output.Count; index++)
        {
            Assert.False(_output.GetLevel(index) >= Microsoft.Extensions.Logging.LogLevel.Error, new string(_output.GetText(index)));
        }
    }

    private GraphicsDevice Open()
    {
        GraphicsDeviceOptions options = new GraphicsDeviceOptions();
        options.Validation = true;
        options.PipelineCacheFolder = null;
        try
        {
            _device = new GraphicsDevice(options, _log.Category("Graphics"));
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
        }

        return _device!;
    }

    private readonly record struct Vector2Uint(uint X, uint Y);
}
