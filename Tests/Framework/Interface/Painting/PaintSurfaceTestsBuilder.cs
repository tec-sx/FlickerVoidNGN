using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Painting.Outlines;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Painting.Tests;

/// <summary>
/// A surface painted on a device with validation on, and its pixels read back; skips the test without Vulkan 1.3. Disposing it fails
/// the test on any warning or error logged.
/// </summary>
internal sealed class PaintSurfaceTestsBuilder : IDisposable
{
    private readonly MemoryLogOutput _output = new MemoryLogOutput(64, 65536);
    private readonly Log _log;
    private readonly MemoryManager _memory;
    private readonly PaintRenderer _renderer;
    private readonly PaintSurface _surface;
    private int _slot;

    public PaintSurfaceTestsBuilder()
    {
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { _output };
        _log = new Log(options);
        GraphicsDeviceOptions device = new GraphicsDeviceOptions();
        device.Validation = true;
        device.PipelineCacheFolder = null;
        try
        {
            Device = new GraphicsDevice(device, _log.Category("Graphics"));
        }
        catch (GraphicsUnavailableException exception)
        {
            _log.Dispose();
            Assert.Skip(exception.Message);
            throw;
        }

        ResourceOptions resources = new ResourceOptions();
        resources.Sources = new IFileSource[] { new FolderSource(Path.Combine(AppContext.BaseDirectory, "Content")) };
        _memory = new MemoryManager(new MemoryOptions(), _log.Category("Memory"));
        ResourceManager files = new ResourceManager(resources, _log.Category("Resources"), _memory);
        ShaderLibrary shaders = new ShaderLibrary(files, PaintRenderer.ContentFolder);
        _renderer = new PaintRenderer(Device, shaders, Outlines);
        _surface = new PaintSurface(_renderer, "Test");
    }

    public GraphicsDevice Device { get; }

    public OutlineTable Outlines { get; } = new OutlineTable();

    public PaintList List { get; } = new PaintList();

    public PaintSurface Surface => _surface;

    /// <summary>A group whose units are pixels, solid, cut off nowhere.</summary>
    public int AddPlainGroup(bool isWhole = false)
    {
        return List.AddGroup(System.Numerics.Matrix3x2.Identity, 1, PaintList.None, isWhole);
    }

    public int AddOutline(string path)
    {
        Outline outline = new Outline();
        OutlineReader.Read(path, outline, 0.01f);
        return Outlines.Add(outline);
    }

    /// <summary>Draws the list at a size and reads the pixels, red in the lowest byte.</summary>
    public uint[] Draw(int width, int height) => Draw(width, height, PaintArea.None);

    /// <summary>Draws the list, and an area though nothing changed.</summary>
    public uint[] Draw(int width, int height, PaintArea live)
    {
        // Rows are copied 256 bytes apart.
        int pitch = ((width * 4) + 255) & ~255;
        using CommandList commands = Device.CreateCommandList();
        commands.Begin();
        GpuTexture texture = _surface.Draw(commands, width, height, List, live, _slot);
        _slot = (_slot + 1) % 2;
        BufferDescription description = new BufferDescription((long)pitch * height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer buffer = Device.CreateBuffer(description);
        commands.Barrier(texture, ResourceState.CopySource);
        commands.CopyTextureToBuffer(texture, buffer, 0);
        commands.Barrier(texture, ResourceState.ShaderRead);
        commands.End();
        Device.Submit(commands);
        Device.WaitIdle();
        uint[] pixels = new uint[width * height];
        for (int y = 0; y < height; y++)
        {
            buffer.Read(MemoryMarshal.AsBytes(pixels.AsSpan(y * width, width)), (long)y * pitch);
        }

        return pixels;
    }

    /// <summary>Gives a texture of one pixel another colour.</summary>
    public void Fill(GpuTexture texture, byte[] pixel)
    {
        BufferDescription description = new BufferDescription(256, BufferUsage.CopySource, MemoryLocation.Upload);
        using GpuBuffer buffer = Device.CreateBuffer(description);
        buffer.Write(pixel);
        using CommandList commands = Device.CreateCommandList();
        commands.Begin();
        commands.Barrier(texture, ResourceState.CopyDestination);
        commands.CopyBufferToTexture(buffer, 0, texture);
        commands.Barrier(texture, ResourceState.ShaderRead);
        commands.End();
        Device.Submit(commands);
        Device.WaitIdle();
    }

    public void Dispose()
    {
        _surface.Dispose();
        _renderer.Dispose();
        Device.Dispose();
        _memory.Dispose();
        _log.Flush();
        for (int i = 0; i < _output.Count; i++)
        {
            if (_output.GetLevel(i) >= LogLevel.Warning)
            {
                Assert.Fail(new string(_output.GetText(i)));
            }
        }

        _log.Dispose();
    }
}
