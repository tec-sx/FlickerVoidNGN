using Avalonia;

using FlickerVoid.Engine.Graphics.Buffers;
using FlickerVoid.Engine.Graphics.Commands;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Graphics.Pipelines;
using FlickerVoid.Engine.Graphics.Textures;
using FlickerVoid.Engine.Ui.Surfaces;

namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>
/// Draws a surface over a target: when the surface's drawing changed, the pixels of the part that changed go into the upload buffer
/// of the next slot and from there into the one texture it keeps (made again when the surface's size changes), and one triangle
/// blends the texture over the target. Unchanged frames upload nothing, and a minimap turning uploads only the minimap; the slots
/// keep a buffer the GPU may still copy from being written. Layers drawn on the GPU, such as stages, go over it inside their areas.
/// </summary>
internal sealed class UiRenderer : IDisposable
{
    public const int FramesInFlight = 3;

    private const PixelFormat Format = PixelFormat.Bgra8UNorm;

    private readonly IGraphicsDevice _device;
    private readonly IPipeline _pipeline;
    private readonly bool _linearOutput;
    private readonly IBuffer?[] _uploads = new IBuffer?[FramesInFlight];
    private ITexture? _texture;
    private int _slot;

    public UiRenderer(IGraphicsDevice device, ShaderLibrary shaders, PixelFormat targetFormat)
    {
        _device = device;
        _linearOutput = targetFormat is PixelFormat.Bgra8UNormSrgb or PixelFormat.Rgba8UNormSrgb;
        GraphicsPipelineDescription description = new()
        {
            VertexShader = shaders.Load("GameUi", "VertexMain"),
            PixelShader = shaders.Load("GameUi", "PixelMain"),
            ColorFormats = [targetFormat],
            CullMode = CullMode.None,
            Blend = BlendMode.Premultiplied,
            Name = "Game UI",
        };
        _pipeline = device.CreateGraphicsPipeline(description);
    }

    /// <summary>Draws the surface over the target, which keeps what it shows; leaves it in the RenderTarget state.</summary>
    public void Draw(ICommandList commands, ITexture target, UiSurface surface)
    {
        if (surface.Draw())
        {
            _slot = (_slot + 1) % FramesInFlight;
            Upload(commands, surface);
        }

        ITexture texture = _texture!;

        int width = Math.Min(target.Description.Width, surface.Width);
        int height = Math.Min(target.Description.Height, surface.Height);
        commands.Barrier(target, ResourceState.RenderTarget);
        commands.BeginRendering([new ColorTarget(target)]);
        commands.SetViewport(new Viewport(0, 0, surface.Width, surface.Height));
        commands.SetScissor(0, 0, width, height);
        commands.SetPipeline(_pipeline);
        uint linear = _linearOutput ? 1u : 0u;
        commands.PushConstants(new GameUiConstants(texture.BindlessIndex, linear, 0, 0, 0));
        commands.Draw(3);
        commands.EndRendering();
    }

    /// <summary>Draws a readable texture over the target inside an area of it (pixels of the surface), alpha premultiplied in sRGB.</summary>
    public void DrawLayer(ICommandList commands, ITexture target, ITexture layer, int x, int y)
    {
        int left = Math.Max(x, 0);
        int top = Math.Max(y, 0);
        int right = Math.Min(x + layer.Description.Width, target.Description.Width);
        int bottom = Math.Min(y + layer.Description.Height, target.Description.Height);
        if (right <= left || bottom <= top)
        {
            return;
        }

        commands.Barrier(target, ResourceState.RenderTarget);
        commands.BeginRendering([new ColorTarget(target)]);
        commands.SetViewport(new Viewport(0, 0, target.Description.Width, target.Description.Height));
        commands.SetScissor(left, top, right - left, bottom - top);
        commands.SetPipeline(_pipeline);
        uint linear = _linearOutput ? 1u : 0u;
        uint srgb = layer.Description.Format is PixelFormat.Bgra8UNormSrgb or PixelFormat.Rgba8UNormSrgb ? 1u : 0u;
        commands.PushConstants(new GameUiConstants(layer.BindlessIndex, linear, x, y, srgb));
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose()
    {
        foreach (IBuffer? upload in _uploads)
        {
            upload?.Dispose();
        }

        _texture?.Dispose();
        _pipeline.Dispose();
    }

    private void Upload(ICommandList commands, UiSurface surface)
    {
        PixelRect area = surface.Changed;
        ITexture texture = Texture(surface.Width, surface.Height);
        if (!ReferenceEquals(texture, _texture))
        {
            // A new texture holds nothing yet, so all of the drawing goes into it.
            _texture = texture;
            area = new PixelRect(0, 0, surface.Width, surface.Height);
        }

        int rowPitch = Format.GetCopyRowPitch(area.Width);
        int rowBytes = area.Width * 4;
        int surfaceRowBytes = surface.Width * 4;
        IBuffer upload = UploadBuffer(Format.GetCopyRowPitch(surface.Width) * surface.Height);
        ReadOnlySpan<byte> pixels = surface.Pixels;
        if (rowPitch == rowBytes && rowBytes == surfaceRowBytes)
        {
            int start = area.Y * surfaceRowBytes;
            ReadOnlySpan<byte> rows = pixels.Slice(start, rowBytes * area.Height);
            upload.Write(rows);
        }
        else
        {
            for (int y = 0; y < area.Height; y++)
            {
                int start = ((area.Y + y) * surfaceRowBytes) + (area.X * 4);
                ReadOnlySpan<byte> row = pixels.Slice(start, rowBytes);
                upload.Write(row, (long)y * rowPitch);
            }
        }

        commands.Barrier(texture, ResourceState.CopyDestination);
        commands.CopyBufferToTexture(upload, 0, texture, area.X, area.Y, area.Width, area.Height);
        commands.Barrier(texture, ResourceState.ShaderRead);
    }

    private IBuffer UploadBuffer(int size)
    {
        IBuffer? upload = _uploads[_slot];
        if (upload is not null && upload.Description.Size == size)
        {
            return upload;
        }

        upload?.Dispose();
        BufferDescription description = new(size, BufferUsage.CopySource, MemoryLocation.Upload) { Name = $"Game UI pixels {_slot}" };
        upload = _device.CreateBuffer(description);
        _uploads[_slot] = upload;
        return upload;
    }

    /// <summary>The texture the surface is drawn from, made again when the surface's size changes.</summary>
    private ITexture Texture(int width, int height)
    {
        ITexture? texture = _texture;
        if (texture is not null && texture.Description.Width == width && texture.Description.Height == height)
        {
            return texture;
        }

        texture?.Dispose();
        TextureDescription description = new(width, height, Format, TextureUsage.ShaderRead | TextureUsage.CopyDestination) { Name = "Game UI" };
        return _device.CreateTexture(description);
    }
}
