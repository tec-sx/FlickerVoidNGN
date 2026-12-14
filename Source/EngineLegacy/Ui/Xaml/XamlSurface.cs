using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.External;

namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>
/// Draws a <see cref="XamlView"/> with NoesisGUI on the GPU into a texture its size that it keeps, transparent where there are no
/// controls (Rgba8, alpha premultiplied, blended in display colours as the scene's interface always was). The texture is drawn again
/// only on frames where Noesis says the controls look different, inside the frame's own commands.
/// </summary>
public sealed class XamlSurface : IDisposable
{
    public const PixelFormat Format = PixelFormat.Rgba8UNorm;

    private const PixelFormat StencilFormat = PixelFormat.Depth24UNormStencil8;

    private readonly IGraphicsDevice _device;
    private readonly Noesis.RenderDevice _renderDevice;
    private readonly VulkanExternalPass _pass;
    private readonly Noesis.Renderer _renderer;
    private ITexture? _texture;
    private ITexture? _stencil;
    private bool _drawn;

    public XamlSurface(IGraphicsDevice device, XamlView view)
    {
        _device = device;
        View = view;
        VulkanNativeDevice native = VulkanExternalPass.GetDevice(device);
        Noesis.RenderDeviceVK.InstanceInfo info = new()
        {
            Instance = native.Instance,
            PhysicalDevice = native.PhysicalDevice,
            Device = native.Device,
            QueueFamilyIndex = native.QueueFamily,
            GetInstanceProcAddr = NoesisMemory.GetInstanceProcAddr(native.GetInstanceProcAddr),
        };
        _renderDevice = NoesisVulkan.Create(ref info, srgb: false);
        _pass = new VulkanExternalPass(device, Format, StencilFormat);
        _renderer = view.View.Renderer;
        _renderer.Init(_renderDevice);
    }

    public XamlView View { get; }

    /// <summary>Whether the last <see cref="Draw"/> drew the controls again.</summary>
    public bool Redrew { get; private set; }

    /// <summary>The last drawing, or null before the first.</summary>
    public ITexture? Texture => _texture;

    /// <summary>
    /// Draws the controls into <see cref="Texture"/> when they look different from the last drawing, in the frame's commands;
    /// leaves the texture readable by shaders.
    /// </summary>
    public ITexture Draw(ICommandList commands)
    {
        bool changed = _renderer.UpdateRenderTree();
        bool resized = EnsureTextures();
        Redrew = changed || resized || !_drawn;
        if (!Redrew)
        {
            return _texture!;
        }

        Noesis.RenderDeviceVK.RecordingInfo recording = new()
        {
            CommandBuffer = VulkanExternalPass.GetCommandBuffer(commands),
            FrameNumber = _pass.NextSubmission,
            SafeFrameNumber = _pass.CompletedSubmission,
        };
        NoesisVulkan.SetCommandBuffer(_renderDevice, ref recording);
        _renderer.RenderOffscreen();

        // Noesis's offscreen passes (opacity groups, masks) leave it with no render pass, so it is told ours again each time.
        NoesisVulkan.SetRenderPass(_renderDevice, _pass.RenderPass, 1);
        _pass.Begin(commands, _texture!, _stencil!);
        _renderer.Render(flipY: false, clear: true);
        _pass.End(commands);
        commands.Barrier(_texture!, ResourceState.ShaderRead);
        _drawn = true;
        return _texture!;
    }

    public void Dispose()
    {
        _renderer.Shutdown();
        _pass.Dispose();
        _renderDevice.Dispose();
        _texture?.Dispose();
        _stencil?.Dispose();
    }

    /// <summary>Makes the texture and its stencil again when the view's size changed; returns whether it did.</summary>
    private bool EnsureTextures()
    {
        int width = View.Width;
        int height = View.Height;
        if (_texture is not null && _texture.Description.Width == width && _texture.Description.Height == height)
        {
            return false;
        }

        _texture?.Dispose();
        _stencil?.Dispose();
        TextureUsage colorUsage = TextureUsage.RenderTarget | TextureUsage.ShaderRead | TextureUsage.CopySource;
        TextureDescription color = new(width, height, Format, colorUsage) { Name = "Game UI" };
        TextureDescription stencil = new(width, height, StencilFormat, TextureUsage.DepthStencil) { Name = "Game UI stencil" };
        _texture = _device.CreateTexture(color);
        _stencil = _device.CreateTexture(stencil);
        return true;
    }
}
