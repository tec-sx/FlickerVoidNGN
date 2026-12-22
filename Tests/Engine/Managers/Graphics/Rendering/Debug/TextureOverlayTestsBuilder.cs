using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Debug;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Debug;

/// <summary>
/// Builds the overlay under test on a device with validation on, over the engine's shaders built beside the tests, with targets
/// and layers of a few pixels to draw and read back.
/// </summary>
internal sealed class TextureOverlayTestsBuilder : IDisposable
{
    private readonly GraphicsDeviceTestsBuilder _devices = new GraphicsDeviceTestsBuilder();
    private readonly Log _log = new Log(new LogOptions());
    private readonly MemoryManager _memory;
    private readonly ResourceManager _resources;
    private PixelFormat _targetFormat = PixelFormat.Rgba8UNorm;
    private GraphicsDevice? _device;

    public TextureOverlayTestsBuilder()
    {
        _memory = new MemoryManager(new MemoryOptions(), _log.Category("Memory"));
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        ResourceOptions options = new ResourceOptions();
        options.Sources = new IFileSource[] { new FolderSource(content) };
        _resources = new ResourceManager(options, _log.Category("Resources"), _memory);
    }

    public GraphicsDevice Device
    {
        get
        {
            if (_device == null)
            {
                _device = _devices.Build();
            }

            return _device;
        }
    }

    public ShaderLibrary Shaders
    {
        get { return new ShaderLibrary(_resources, ShaderLibrary.EngineFolder); }
    }

    public TextureOverlayTestsBuilder WithTargetFormat(PixelFormat format)
    {
        _targetFormat = format;
        return this;
    }

    public TextureOverlay Build()
    {
        return new TextureOverlay(Device, Shaders, _targetFormat);
    }

    /// <summary>A target of the builder's format cleared to the color.</summary>
    public GpuTexture CreateTarget(int width, int height, Vector4 color)
    {
        TextureDescription description = new TextureDescription(width, height, _targetFormat, TextureUsage.RenderTarget | TextureUsage.CopySource);
        GpuTexture target = Device.CreateTexture(description);
        using CommandList commands = Device.CreateCommandList();
        commands.Begin();
        commands.Barrier(target, ResourceState.RenderTarget);
        ColorTarget[] colors = new ColorTarget[] { new ColorTarget(target, LoadAction.Clear, color) };
        commands.BeginRendering(colors);
        commands.EndRendering();
        commands.End();
        Device.Submit(commands);
        Device.WaitIdle();
        return target;
    }

    /// <summary>A layer every pixel of which holds the four bytes.</summary>
    public GpuTexture CreateLayer(int width, int height, PixelFormat format, byte r, byte g, byte b, byte a)
    {
        byte[] pixels = new byte[width * height * 4];
        for (int index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = r;
            pixels[index + 1] = g;
            pixels[index + 2] = b;
            pixels[index + 3] = a;
        }

        TextureDescription description = new TextureDescription(width, height, format, TextureUsage.ShaderRead);
        return Device.CreateTexture(description, pixels);
    }

    /// <summary>Draws the layer over the target at the place and waits for the GPU.</summary>
    public void Draw(TextureOverlay overlay, GpuTexture target, GpuTexture layer, int x, int y)
    {
        using CommandList commands = Device.CreateCommandList();
        commands.Begin();
        overlay.Draw(commands, target, layer, x, y);
        commands.End();
        Device.Submit(commands);
        Device.WaitIdle();
    }

    public uint[] Read(GpuTexture target)
    {
        return GraphicsDeviceTestsBuilder.ReadPixels(Device, target);
    }

    public void Dispose()
    {
        if (_device != null)
        {
            _device.Dispose();
        }

        _resources.Dispose();
        _memory.Dispose();
        _log.Dispose();
        _devices.Dispose();
    }
}
