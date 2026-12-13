using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Hosting.Tests;

/// <summary>
/// Builds a readback of frames on a Vulkan device with validation on, skipping the test without Vulkan 1.3, for a frame 8 by 4 in
/// Bgra8 drawn by two command lists in flight. Disposing it fails the test on any error the device logged.
/// </summary>
internal sealed class FrameReadbackTestsBuilder : IDisposable
{
    public const int Width = 8;
    public const int Height = 4;
    public const int FramesInFlight = 2;

    private readonly RecordingLoggerProvider _logs = new();
    private readonly ILoggerFactory _loggerFactory;
    private readonly List<ICommandList> _lists = [];
    private IGraphicsDevice? _device;
    private ITexture? _frame;
    private FrameReadback? _readback;

    public FrameReadbackTestsBuilder()
    {
        _loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
    }

    public ITexture Frame => _frame!;

    public FrameReadback Build()
    {
        GraphicsDeviceOptions options = new() { Validation = true };
        try
        {
            _device = new VulkanGraphicsDevice(options, _loggerFactory);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        TextureDescription description = new(Width, Height, PixelFormat.Bgra8UNormSrgb, TextureUsage.RenderTarget | TextureUsage.CopySource) { Name = "Frame" };
        _frame = _device.CreateTexture(description);
        for (int index = 0; index < FramesInFlight; index++)
        {
            ICommandList commands = _device.CreateCommandList();
            _lists.Add(commands);
        }

        _readback = new FrameReadback(_device, FramesInFlight);
        return _readback;
    }

    /// <summary>Begins the slot's command list, which waits for its last submission, and hands over the copy recorded in it.</summary>
    public ICommandList Begin(int slot)
    {
        ICommandList commands = _lists[slot];
        commands.Begin();
        _readback!.Finish(slot);
        return commands;
    }

    /// <summary>Clears the frame to the colour as a scene draws it, leaving it in the RenderTarget state.</summary>
    public void Clear(ICommandList commands, Vector4 color)
    {
        commands.Barrier(Frame, ResourceState.RenderTarget);
        ColorTarget target = new(Frame, LoadAction.Clear, color);
        commands.BeginRendering([target]);
        commands.EndRendering();
    }

    /// <summary>Draws over the frame as an interface does, on what is there, with no barrier of its own.</summary>
    public void DrawOver(ICommandList commands)
    {
        ColorTarget target = new(Frame, LoadAction.Load);
        commands.BeginRendering([target]);
        commands.EndRendering();
    }

    public void Submit(ICommandList commands)
    {
        commands.End();
        _device!.Submit(commands);
    }

    public void WaitIdle() => _device!.WaitIdle();

    public void Dispose()
    {
        _device?.WaitIdle();
        _readback?.Dispose();
        foreach (ICommandList commands in _lists)
        {
            commands.Dispose();
        }

        _frame?.Dispose();
        _device?.Dispose();
        _loggerFactory.Dispose();
        _logs.Errors.Should().BeEmpty("the device logged no errors");
    }
}
