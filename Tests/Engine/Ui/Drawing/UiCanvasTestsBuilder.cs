using System.Numerics;
using System.Runtime.InteropServices;

using FlickerVoid.Engine.Graphics.Buffers;
using FlickerVoid.Engine.Graphics.Commands;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Graphics.Pipelines;
using FlickerVoid.Engine.Graphics.Textures;
using FlickerVoid.Engine.Graphics.Vulkan.Devices;
using FlickerVoid.Engine.Ui.Drawing;
using FlickerVoid.Engine.Ui.Text;
using FlickerVoid.Engine.Ui.Tests.Text;

using Microsoft.Extensions.Logging;

using SkiaSharp;

namespace FlickerVoid.Engine.Ui.Tests.Drawing;

/// <summary>
/// Builds a canvas on a Vulkan device with validation on, skipping the test without Vulkan 1.3, draws draw lists over a target
/// cleared to an opaque background and reads it back; paints the same background with Skia for the canvas to be compared with.
/// Pixels are Rgba8 packed red first, top row first.
/// </summary>
internal sealed class UiCanvasTestsBuilder : IDisposable
{
    public const int Width = 256;

    /// <summary>A difference of a channel that shows: smoothed edges drawn two ways may differ by less.</summary>
    public const int VisibleDifference = 24;
    public const int Height = 160;

    /// <summary>The scene's colour under the interface: an opaque dark blue-grey.</summary>
    public static SKColor Background { get; } = new(30, 34, 48);

    private readonly RecordingLoggerProvider _logs = new();
    private readonly ILoggerFactory _loggerFactory;
    private readonly List<IDisposable> _resources = [];
    private IGraphicsDevice? _device;
    private UiCanvas? _canvas;

    public UiCanvasTestsBuilder()
    {
        _loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
    }

    public UiCanvas Canvas => _canvas ?? BuildCanvas();

    public DrawList List { get; } = new();

    public IGraphicsDevice Device
    {
        get
        {
            _ = Canvas;
            return _device!;
        }
    }

    /// <summary>The pixel at a point of a frame, as Rgba8 packed red first.</summary>
    public static uint At(uint[] pixels, int x, int y) => pixels[(y * Width) + x];

    public static uint Pack(byte r, byte g, byte b, byte a = 255) => (uint)(r | (g << 8) | (b << 16) | (a << 24));

    public static uint BackgroundPixel => Pack(Background.Red, Background.Green, Background.Blue);

    /// <summary>A face of the game's fonts, disposed with the builder.</summary>
    public FontFace Font(Func<FontFace> open)
    {
        FontFace face = open();
        _resources.Add(face);
        return face;
    }

    /// <summary>A texture of straight-alpha Rgba8 display values, rows top first, disposed with the builder.</summary>
    public ITexture Texture(int width, int height, uint[] pixels)
    {
        TextureDescription description = new(width, height, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead) { Name = "Test image" };
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(pixels.AsSpan());
        ITexture texture = Device.CreateTexture(description, bytes);
        _resources.Add(texture);
        return texture;
    }

    /// <summary>Draws the list with the canvas over a target cleared to the background and reads the target back.</summary>
    public uint[] Render()
    {
        UiCanvas canvas = Canvas;
        IGraphicsDevice device = _device!;
        TextureDescription description = new(Width, Height, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopySource);
        using ITexture target = device.CreateTexture(description);
        int pitch = PixelFormat.Rgba8UNorm.GetCopyRowPitch(Width);
        BufferDescription readbackDescription = new(pitch * Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using IBuffer readback = device.CreateBuffer(readbackDescription);
        using ICommandList commands = device.CreateCommandList();
        Vector4 background = new(Background.Red / 255f, Background.Green / 255f, Background.Blue / 255f, 1);

        commands.Begin();
        commands.Barrier(target, ResourceState.RenderTarget);
        commands.BeginRendering([new ColorTarget(target, LoadAction.Clear, background)]);
        commands.EndRendering();
        canvas.Draw(commands, target, List);
        commands.Barrier(target, ResourceState.CopySource);
        commands.CopyTextureToBuffer(target, readback, 0);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();

        uint[] pixels = new uint[Width * Height];
        byte[] row = new byte[Width * 4];
        for (int y = 0; y < Height; y++)
        {
            readback.Read(row, (long)y * pitch);
            MemoryMarshal.Cast<byte, uint>(row).CopyTo(pixels.AsSpan(y * Width, Width));
        }

        return pixels;
    }

    /// <summary>Paints with Skia over the background, smoothed, and returns the pixels as the canvas's are packed.</summary>
    public static uint[] Paint(Action<SKCanvas> paint)
    {
        SKImageInfo info = new(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using SKBitmap bitmap = new(info);
        using (SKCanvas canvas = new(bitmap))
        {
            canvas.Clear(Background);
            paint(canvas);
        }

        uint[] pixels = new uint[Width * Height];
        ReadOnlySpan<byte> bytes = bitmap.GetPixelSpan();
        for (int y = 0; y < Height; y++)
        {
            ReadOnlySpan<byte> row = bytes.Slice(y * bitmap.RowBytes, Width * 4);
            MemoryMarshal.Cast<byte, uint>(row).CopyTo(pixels.AsSpan(y * Width, Width));
        }

        return pixels;
    }

    public static SKPaint Fill(UiColor color) => new() { Color = ToSkia(color), IsAntialias = true, Style = SKPaintStyle.Fill };

    public static SKPaint Stroke(UiColor color, float width) => new() { Color = ToSkia(color), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width };

    public static SKColor ToSkia(UiColor color) => new(color.R, color.G, color.B, color.A);

    /// <summary>Writes both frames as PNG files to a folder named by UI_TEST_FRAMES, to look at a failure.</summary>
    public static void Save(string name, uint[] actual, uint[] expected)
    {
        string? folder = Environment.GetEnvironmentVariable("UI_TEST_FRAMES");
        if (folder is null)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        SaveFrame(Path.Combine(folder, $"{name}-actual.png"), actual);
        SaveFrame(Path.Combine(folder, $"{name}-expected.png"), expected);
    }

    private static void SaveFrame(string path, uint[] pixels)
    {
        SKImageInfo info = new(Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using SKBitmap bitmap = new(info);
        Span<byte> bytes = bitmap.GetPixelSpan();
        ReadOnlySpan<byte> source = MemoryMarshal.AsBytes(pixels.AsSpan());
        source.CopyTo(bytes);
        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream file = File.Create(path);
        data.SaveTo(file);
    }

    /// <summary>How far two frames are apart: the largest difference of a channel, and how many pixels differ visibly.</summary>
    public static FrameDifference Compare(uint[] actual, uint[] expected)
    {
        int largest = 0;
        int differing = 0;
        long actualTotal = 0;
        long expectedTotal = 0;
        for (int index = 0; index < actual.Length; index++)
        {
            int pixel = 0;
            for (int shift = 0; shift < 32; shift += 8)
            {
                int a = (int)((actual[index] >> shift) & 255);
                int e = (int)((expected[index] >> shift) & 255);
                pixel = Math.Max(pixel, Math.Abs(a - e));
                actualTotal += a;
                expectedTotal += e;
            }

            largest = Math.Max(largest, pixel);
            if (pixel > VisibleDifference)
            {
                differing++;
            }
        }

        return new FrameDifference(largest, differing, (double)actualTotal / expectedTotal);
    }

    public void Dispose()
    {
        foreach (IDisposable resource in _resources)
        {
            resource.Dispose();
        }

        _canvas?.Dispose();
        _device?.Dispose();
        _loggerFactory.Dispose();
        _logs.Errors.Should().BeEmpty("the device logged no errors");
    }

    private UiCanvas BuildCanvas()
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

        ShaderLibrary shaders = ShaderLibrary.ForEngine("Ui");
        _canvas = new UiCanvas(_device, shaders, PixelFormat.Rgba8UNorm);
        return _canvas;
    }
}
