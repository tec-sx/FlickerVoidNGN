using System.Numerics;

using FlickerVoid.Engine.Graphics.Commands;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Graphics.Textures;
using FlickerVoid.Engine.Graphics.Vulkan.External;
using FlickerVoid.Engine.Platform.Input;

using MouseButton = Silk.NET.Input.MouseButton;

namespace FlickerVoid.Engine.Ui.Xaml;

/// <summary>
/// XAML controls drawn by NoesisGUI on the GPU into a texture its size that it keeps, transparent where there are no controls
/// (Rgba8, alpha premultiplied, blended in display colours as the scene's interface always was). The texture is drawn again only on
/// frames where Noesis says the controls look different, inside the frame's own commands. Start <see cref="NoesisRuntime"/> first.
/// </summary>
public sealed class XamlSurface : IDisposable
{
    public const PixelFormat Format = PixelFormat.Rgba8UNorm;

    private const PixelFormat StencilFormat = PixelFormat.Depth24UNormStencil8;

    private static readonly MouseButton[] Buttons = [MouseButton.Left, MouseButton.Right, MouseButton.Middle];

    private readonly IGraphicsDevice _device;
    private readonly Noesis.RenderDevice _renderDevice;
    private readonly VulkanExternalPass _pass;
    private readonly Noesis.View _view;
    private readonly Noesis.Renderer _renderer;
    private ITexture? _texture;
    private ITexture? _stencil;
    private bool _drawn;
    private Vector2 _pointer = new(float.NaN);
    private double _time;

    public XamlSurface(IGraphicsDevice device, Noesis.FrameworkElement content, int width, int height)
    {
        _device = device;
        VulkanNativeDevice native = VulkanExternalPass.GetDevice(device);
        Noesis.RenderDeviceVK.InstanceInfo info = new()
        {
            Instance = native.Instance,
            PhysicalDevice = native.PhysicalDevice,
            Device = native.Device,
            QueueFamilyIndex = native.QueueFamily,
            GetInstanceProcAddr = native.GetInstanceProcAddr,
        };
        _renderDevice = NoesisVulkan.Create(ref info, srgb: false);
        _pass = new VulkanExternalPass(device, Format, StencilFormat);
        NoesisVulkan.SetRenderPass(_renderDevice, _pass.RenderPass, 1);
        Content = content;
        _view = Noesis.GUI.CreateView(content);
        _view.SetFlags(Noesis.RenderFlags.PPAA);
        Width = Math.Max(width, 1);
        Height = Math.Max(height, 1);
        _view.SetSize(Width, Height);
        _renderer = _view.Renderer;
        _renderer.Init(_renderDevice);
        _view.Activate();
    }

    public Noesis.FrameworkElement Content { get; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Whether the pointer was over a control that takes hits when the input was last handed over.</summary>
    public bool CapturesPointer { get; private set; }

    /// <summary>Whether the last <see cref="Draw"/> drew the controls again.</summary>
    public bool Redrew { get; private set; }

    public void Resize(int width, int height)
    {
        if (width == Width && height == Height)
        {
            return;
        }

        Width = width;
        Height = height;
        _view.SetSize(width, height);
    }

    /// <summary>Hands the frame's mouse, keys and typed text to the controls and moves their time on (animations, layout).</summary>
    public void Update(IInputState input, float deltaSeconds)
    {
        int x = (int)input.MousePosition.X;
        int y = (int)input.MousePosition.Y;
        if (input.MousePosition != _pointer)
        {
            _pointer = input.MousePosition;
            _view.MouseMove(x, y);
        }

        foreach (MouseButton button in Buttons)
        {
            Noesis.MouseButton noesisButton = ToNoesis(button);
            if (input.WasPressed(button))
            {
                _view.MouseButtonDown(x, y, noesisButton);
            }

            if (input.WasReleased(button))
            {
                _view.MouseButtonUp(x, y, noesisButton);
            }
        }

        if (input.ScrollDelta != 0)
        {
            _view.MouseWheel(x, y, (int)(input.ScrollDelta * 120));
        }

        foreach ((Silk.NET.Input.Key key, Noesis.Key noesisKey) in XamlKeys.Map)
        {
            if (input.WasPressed(key))
            {
                _view.KeyDown(noesisKey);
            }

            if (input.WasReleased(key))
            {
                _view.KeyUp(noesisKey);
            }
        }

        foreach (char character in input.TypedText)
        {
            _view.Char(character);
        }

        _time += deltaSeconds;
        _view.Update(_time);
        CapturesPointer = IsOverControl(x, y);
    }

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

        _pass.Begin(commands, _texture!, _stencil!);
        _renderer.Render(flipY: false, clear: true);
        _pass.End(commands);
        commands.Barrier(_texture!, ResourceState.ShaderRead);
        _drawn = true;
        return _texture!;
    }

    /// <summary>The last drawing, or null before the first.</summary>
    public ITexture? Texture => _texture;

    public void Dispose()
    {
        _view.Deactivate();
        _renderer.Shutdown();
        _pass.Dispose();
        _renderDevice.Dispose();
        _texture?.Dispose();
        _stencil?.Dispose();
    }

    private static Noesis.MouseButton ToNoesis(MouseButton button)
    {
        switch (button)
        {
            case MouseButton.Right:
                return Noesis.MouseButton.Right;
            case MouseButton.Middle:
                return Noesis.MouseButton.Middle;
            default:
                return Noesis.MouseButton.Left;
        }
    }

    private bool IsOverControl(int x, int y)
    {
        Noesis.Point point = new(x, y);
        Noesis.HitTestResult hit = Noesis.VisualTreeHelper.HitTest(Content, point);
        return hit.VisualHit is not null;
    }

    /// <summary>Makes the texture and its stencil again when the size changed; returns whether it did.</summary>
    private bool EnsureTextures()
    {
        if (_texture is not null && _texture.Description.Width == Width && _texture.Description.Height == Height)
        {
            return false;
        }

        _texture?.Dispose();
        _stencil?.Dispose();
        TextureDescription color = new(Width, Height, Format, TextureUsage.RenderTarget | TextureUsage.ShaderRead | TextureUsage.CopySource) { Name = "Game UI" };
        TextureDescription stencil = new(Width, Height, StencilFormat, TextureUsage.DepthStencil) { Name = "Game UI stencil" };
        _texture = _device.CreateTexture(color);
        _stencil = _device.CreateTexture(stencil);
        return true;
    }
}
