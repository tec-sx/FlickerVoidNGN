using System.Runtime.InteropServices;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>
/// Builds a XAML surface 320 by 200 holding a red panel 100 by 60 at the top left on a Vulkan device with validation on, skipping the
/// test without Vulkan 1.3, and reads its drawing back as Rgba8 pixels.
/// </summary>
internal sealed class XamlSurfaceTestsBuilder : IDisposable
{
    public const int Width = 320;
    public const int Height = 200;

    public const string Xaml = """
        <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
              xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Border x:Name="Panel" Width="100" Height="60" Background="Red" HorizontalAlignment="Left" VerticalAlignment="Top" />
        </Grid>
        """;

    private readonly RecordingLoggerProvider _logs = new();
    private readonly ILoggerFactory _loggerFactory;
    private IGraphicsDevice? _device;
    private XamlSurface? _surface;
    private string? _xaml = Xaml;

    public XamlSurfaceTestsBuilder()
    {
        _loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
    }

    public InputState Input { get; } = new();

    public XamlSurface Surface => _surface ?? BuildSurface();

    public Noesis.Border Panel => (Noesis.Border)Surface.View.Content.FindName("Panel");

    public Noesis.Image Picture => (Noesis.Image)Surface.View.Content.FindName("Picture");

    public static uint At(uint[] pixels, int x, int y) => pixels[(y * Width) + x];

    /// <summary>Hands the input over, draws the surface and reads its texture back, top row first.</summary>
    public uint[] RenderFrame()
    {
        XamlSurface surface = Surface;
        IGraphicsDevice device = _device!;
        XamlView view = surface.View;
        view.Update(Input, 1f / 60);
        int pitch = PixelFormat.Rgba8UNorm.GetCopyRowPitch(view.Width);
        BufferDescription readbackDescription = new(pitch * view.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using IBuffer readback = device.CreateBuffer(readbackDescription);
        using ICommandList commands = device.CreateCommandList();
        commands.Begin();
        ITexture texture = surface.Draw(commands);
        commands.Barrier(texture, ResourceState.CopySource);
        commands.CopyTextureToBuffer(texture, readback, 0);
        commands.Barrier(texture, ResourceState.ShaderRead);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        Input.EndFrame();

        uint[] pixels = new uint[view.Width * view.Height];
        byte[] row = new byte[view.Width * 4];
        for (int y = 0; y < view.Height; y++)
        {
            readback.Read(row, (long)y * pitch);
            MemoryMarshal.Cast<byte, uint>(row).CopyTo(pixels.AsSpan(y * view.Width, view.Width));
        }

        return pixels;
    }

    public void Dispose()
    {
        _surface?.Dispose();
        _surface?.View.Dispose();
        _device?.Dispose();
        _loggerFactory.Dispose();
        _logs.Errors.Should().BeEmpty("the device logged no errors");
    }

    /// <summary>Holds the test assembly's <c>Views/Shapes.xaml</c> (an image and a text in Rajdhani) in place of the red panel.</summary>
    public XamlSurfaceTestsBuilder WithShapes()
    {
        _xaml = null;
        return this;
    }

    private XamlSurface BuildSurface()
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

        NoesisRuntime.Start(_loggerFactory.CreateLogger("Noesis"));
        AssemblyResources.Use(typeof(XamlSurfaceTestsBuilder).Assembly);
        Noesis.FrameworkElement content = LoadContent();
        XamlView view = new(content, Width, Height);
        _surface = new XamlSurface(_device, view);
        return _surface;
    }

    private Noesis.FrameworkElement LoadContent()
    {
        if (_xaml is not null)
        {
            return (Noesis.FrameworkElement)Noesis.GUI.ParseXaml(_xaml);
        }

        return (Noesis.FrameworkElement)Noesis.GUI.LoadXaml("Views/Shapes.xaml");
    }
}
