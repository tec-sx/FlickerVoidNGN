using System;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Textures;

namespace Straylight.Framework.UI.Drawing;

/// <summary>
/// Draws the interface's Noesis view on the GPU into a texture of its size that it keeps, transparent where no view lies (alpha
/// premultiplied, in display colours), through the Engine's opening for libraries with their own Vulkan code. The texture is drawn
/// again only in frames where Noesis says the views look different, inside the frame's own commands.
/// </summary>
internal sealed class UISurface : IDisposable
{
    public const PixelFormat Format = PixelFormat.Rgba8UNorm;

    private readonly GraphicsDevice _device;
    private readonly Noesis.RenderDevice _renderDevice;
    private readonly ExternalPass _pass;
    private readonly Noesis.Renderer _renderer;
    private GpuTexture? _texture;
    private GpuTexture? _stencil;
    private bool _drawn;
    private bool _disposed;

    public UISurface(GraphicsDevice device, Noesis.View view)
    {
        _device = device;
        NativeDevice native = ExternalPass.GetDevice(device);
        Noesis.RenderDeviceVK.InstanceInfo info = new Noesis.RenderDeviceVK.InstanceInfo();
        info.Instance = native.Instance;
        info.PhysicalDevice = native.PhysicalDevice;
        info.Device = native.Device;
        info.QueueFamilyIndex = native.QueueFamily;
        info.GetInstanceProcAddr = NoesisMemory.GetInstanceProcAddr(native.GetInstanceProcAddr);
        _renderDevice = NoesisVulkan.Create(ref info, false);
        _pass = new ExternalPass(device, Format, device.StencilFormat);
        _renderer = view.Renderer;
        _renderer.Init(_renderDevice);
    }

    /// <summary>The last drawing, or null before the first.</summary>
    public GpuTexture? Texture
    {
        get
        {
            return _texture;
        }
    }

    /// <summary>Whether the last <see cref="Draw"/> drew the views again.</summary>
    public bool Redrew { get; private set; }

    /// <summary>Whether the pipelines of the views' own pass are made.</summary>
    public bool IsWarm { get; private set; }

    /// <summary>
    /// Makes the pipelines of the views' own pass, which takes a while; what is drawn apart first (an element's opacity, a mask) has
    /// its own made as one first shows.
    /// </summary>
    public void WarmUp()
    {
        NoesisVulkan.WarmUpRenderPass(_renderDevice, _pass.RenderPass, 1);
        IsWarm = true;
    }

    /// <summary>
    /// Draws the views into <see cref="Texture"/> at the size when they look different from the last drawing, or the size changed,
    /// in the frame's commands, and leaves the texture readable by shaders.
    /// </summary>
    public GpuTexture Draw(CommandList commands, int width, int height)
    {
        bool changed = _renderer.UpdateRenderTree();
        bool resized = EnsureTextures(width, height);
        Redrew = changed || resized || !_drawn;
        if (!Redrew)
        {
            return _texture!;
        }

        Noesis.RenderDeviceVK.RecordingInfo recording = new Noesis.RenderDeviceVK.RecordingInfo();
        recording.CommandBuffer = ExternalPass.GetCommandBuffer(commands);
        recording.FrameNumber = ExternalPass.GetNumber(commands);
        recording.SafeFrameNumber = _pass.FinishedLists;
        NoesisVulkan.SetCommandBuffer(_renderDevice, ref recording);
        _renderer.RenderOffscreen();

        // Noesis's offscreen work (opacity groups, masks) leaves it with no render pass, so it is told ours again each time.
        NoesisVulkan.SetRenderPass(_renderDevice, _pass.RenderPass, 1);
        _pass.Begin(commands, _texture!, _stencil!);
        _renderer.Render(false, true);
        _pass.End(commands);
        commands.Barrier(_texture!, ResourceState.ShaderRead);
        _drawn = true;
        return _texture!;
    }

    /// <summary>Waits for the GPU, as Noesis lets go of what it made at once, then shuts Noesis's renderer down.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _device.WaitIdle();
        _renderer.Shutdown();
        _pass.Dispose();
        _renderDevice.Dispose();
        if (_texture is not null)
        {
            _texture.Dispose();
        }

        if (_stencil is not null)
        {
            _stencil.Dispose();
        }
    }

    /// <summary>Makes the texture and its stencil again when the size changed; returns whether it did.</summary>
    private bool EnsureTextures(int width, int height)
    {
        width = Math.Max(width, 1);
        height = Math.Max(height, 1);
        if (_texture is not null && _texture.Description.Width == width && _texture.Description.Height == height)
        {
            return false;
        }

        if (_texture is not null)
        {
            _texture.Dispose();
        }

        if (_stencil is not null)
        {
            _stencil.Dispose();
        }

        TextureUsage colorUsage = TextureUsage.RenderTarget | TextureUsage.ShaderRead | TextureUsage.CopySource;
        TextureDescription color = new TextureDescription(width, height, Format, colorUsage);
        color.Name = "Interface";
        TextureDescription stencil = new TextureDescription(width, height, _device.StencilFormat, TextureUsage.DepthStencil);
        stencil.Name = "Interface stencil";
        _texture = _device.CreateTexture(color);
        _stencil = _device.CreateTexture(stencil);
        return true;
    }
}
