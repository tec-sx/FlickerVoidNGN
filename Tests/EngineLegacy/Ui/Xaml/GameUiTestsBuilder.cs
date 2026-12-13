using System.Numerics;
using System.Runtime.InteropServices;

using Rectangle = System.Drawing.Rectangle;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Platform.Windowing;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Ui.Stages;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Silk.NET.Maths;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>
/// Builds a Noesis game interface holding a red panel at the top left over a fake window and a Vulkan device with validation on, skipping
/// the test without Vulkan 1.3, and draws it over a target cleared to the scene's colour, read back as Rgba8 pixels; with a stage, a
/// view of it 80 by 60 at (200, 100) shows a scene without a camera, which the renderer clears to opaque black.
/// </summary>
internal sealed class GameUiTestsBuilder : IDisposable
{
    public const int Width = 320;
    public const int Height = 200;

    /// <summary>The colour the target is cleared to, standing in for the scene: opaque blue.</summary>
    public const uint Scene = 0xFFFF0000;

    private readonly RecordingLoggerProvider _logs = new();
    private readonly ILoggerFactory _loggerFactory;
    private readonly InputState _input = new();
    private readonly IGameWindow _window = Substitute.For<IGameWindow>();
    private IGraphicsDevice? _device;
    private Ui.Xaml.GameUi? _ui;
    private string? _stageFolder;
    private Game? _game;
    private StageSystem? _stages;

    public GameUiTestsBuilder()
    {
        _loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
        _window.Input.Returns(_input);
        _window.Size.Returns(new Vector2D<int>(Width, Height));

        // Noesis makes no element before it starts.
        NoesisRuntime.Start(_loggerFactory.CreateLogger("Noesis"));
        Panel = new Noesis.Border
        {
            Width = 100,
            Height = 60,
            Background = Noesis.Brushes.Red,
            HorizontalAlignment = Noesis.HorizontalAlignment.Left,
            VerticalAlignment = Noesis.VerticalAlignment.Top,
        };
    }

    public Ui.Xaml.GameUi Ui => _ui ?? BuildUi();

    /// <summary>The red panel at the top left.</summary>
    public Noesis.Border Panel { get; }

    /// <summary>Where the stage's view sits.</summary>
    public static Rectangle StageArea { get; } = new(200, 100, 80, 60);

    /// <summary>Adds the stage and its view to the interface.</summary>
    public GameUiTestsBuilder WithStage()
    {
        _stageFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_stageFolder);
        string scene = """{ "entities": [] }""";
        File.WriteAllText(Path.Combine(_stageFolder, "Stage.fvscene"), scene);
        return this;
    }

    public void MoveMouse(Vector2 position) => _input.MoveMouse(position);

    public void ResizeWindow(int width, int height) => _window.Size.Returns(new Vector2D<int>(width, height));

    /// <summary>The pixel at a point of a frame, as Rgba8 packed little end first.</summary>
    public static uint At(uint[] pixels, int x, int y) => pixels[(y * Width) + x];

    /// <summary>Runs one frame of the interface, drawn over the cleared target, and reads the target back, top row first.</summary>
    public uint[] RenderFrame()
    {
        Ui.Xaml.GameUi ui = Ui;
        IGraphicsDevice device = _device!;
        ui.Update(1f / 60);

        TextureDescription description = new(Width, Height, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopySource);
        using ITexture color = device.CreateTexture(description);
        int pitch = PixelFormat.Rgba8UNorm.GetCopyRowPitch(Width);
        BufferDescription readbackDescription = new(pitch * Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using IBuffer readback = device.CreateBuffer(readbackDescription);
        using ICommandList commands = device.CreateCommandList();

        commands.Begin();
        DrawOverScene(commands, color);
        commands.Barrier(color, ResourceState.CopySource);
        commands.CopyTextureToBuffer(color, readback, 0);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        _input.EndFrame();

        uint[] pixels = new uint[Width * Height];
        byte[] row = new byte[Width * 4];
        for (int y = 0; y < Height; y++)
        {
            readback.Read(row, (long)y * pitch);
            MemoryMarshal.Cast<byte, uint>(row).CopyTo(pixels.AsSpan(y * Width, Width));
        }

        return pixels;
    }

    /// <summary>
    /// Runs one frame of the interface drawn inside an Overlay timer, as the host's renderer times its overlays, and gives the GPU
    /// timings the frame recorded; skips the test where the GPU writes no timestamps.
    /// </summary>
    public IReadOnlyList<GpuTiming> RenderTimedFrame()
    {
        Ui.Xaml.GameUi ui = Ui;
        IGraphicsDevice device = _device!;
        if (!device.Features.HasFlag(GraphicsFeatures.Timestamps))
        {
            Assert.Skip($"{device.AdapterName} writes no timestamps.");
        }

        ui.Update(1f / 60);
        TextureDescription description = new(Width, Height, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget);
        using ITexture color = device.CreateTexture(description);
        using ICommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.BeginTimer("Overlay");
        DrawOverScene(commands, color);
        commands.EndTimer();
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        _input.EndFrame();

        // A command list reads the timings of its last submission as it begins again.
        commands.Begin();
        GpuTiming[] timings = [.. commands.Timings];
        commands.End();
        return timings;
    }

    public void Dispose()
    {
        _ui?.Dispose();
        _stages?.Dispose();
        _game?.Dispose();
        _device?.Dispose();
        if (_stageFolder is not null)
        {
            Directory.Delete(_stageFolder, recursive: true);
        }

        _loggerFactory.Dispose();
        _logs.Errors.Should().BeEmpty("the device logged no errors");
    }

    /// <summary>Clears the target to the scene's colour and draws the interface over it.</summary>
    private void DrawOverScene(ICommandList commands, ITexture color)
    {
        commands.Barrier(color, ResourceState.RenderTarget);
        commands.BeginRendering([new ColorTarget(color, LoadAction.Clear, new Vector4(0, 0, 1, 1))]);
        commands.EndRendering();
        Ui.Draw(commands, color);
    }

    private Ui.Xaml.GameUi BuildUi()
    {
        IGraphicsDevice device = BuildDevice();
        Noesis.Grid root = new();
        root.Children.Add(Panel);
        _ui = new Ui.Xaml.GameUi(device, _window, PixelFormat.Rgba8UNorm, root);
        if (_stageFolder is not null)
        {
            _game = new Game(_loggerFactory);
            _game.AddRendering();
            ContentManager content = new(_stageFolder);
            _stages = _game.AddStages(device, content);
            Stage stage = _stages.Create("Stage.fvscene");
            Ui.Xaml.StageView view = new()
            {
                Stage = stage,
                Width = StageArea.Width,
                Height = StageArea.Height,
                Margin = new Noesis.Thickness(StageArea.X, StageArea.Y, 0, 0),
                HorizontalAlignment = Noesis.HorizontalAlignment.Left,
                VerticalAlignment = Noesis.VerticalAlignment.Top,
            };
            root.Children.Add(view);
            _ui.Stages = _stages;
        }

        return _ui;
    }

    private IGraphicsDevice BuildDevice()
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

        return _device;
    }
}
