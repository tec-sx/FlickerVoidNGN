using System.Numerics;

using FlickerVoid.Engine.Graphics.Buffers;
using FlickerVoid.Engine.Graphics.Commands;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Graphics.Textures;

using SkiaSharp;

namespace FlickerVoid.Engine.Ui.Text;

/// <summary>
/// The glyphs the interface's text is drawn with, each drawn by Skia once per face, pixel size, glyph and quarter-pixel offset into a
/// one-channel page texture (1024 by 1024, a new page when one is full). New glyphs are kept in memory and go to the GPU with
/// <see cref="Upload"/>, only the rectangle of each page that changed.
/// </summary>
public sealed class GlyphAtlas : IDisposable
{
    public const int PageSize = 1024;

    /// <summary>Glyphs are placed at quarter pixels, as Skia places them.</summary>
    public const int Subpixels = 4;

    private const PixelFormat Format = PixelFormat.R8UNorm;

    /// <summary>Transparent pixels around each glyph, so smoothed sampling never reads a neighbour.</summary>
    private const int Padding = 1;

    private const int FramesInFlight = 3;

    private readonly IGraphicsDevice _device;
    private readonly List<Page> _pages = [];
    private readonly Dictionary<GlyphKey, AtlasGlyph> _glyphs = [];
    private readonly IBuffer?[] _uploads = new IBuffer?[FramesInFlight];
    private int _slot;

    public GlyphAtlas(IGraphicsDevice device)
    {
        _device = device;
    }

    /// <summary>How many glyphs Skia has drawn into the atlas.</summary>
    public int GlyphsDrawn { get; private set; }

    public int PageCount => _pages.Count;

    /// <summary>
    /// The glyph of a face at a pixel size, drawn at a quarter-pixel offset (0 to 3) to the right of a whole pixel; drawn into the
    /// atlas the first time it is asked for.
    /// </summary>
    public AtlasGlyph Get(FontFace face, float pixelSize, ushort glyph, int subpixel)
    {
        int size = (int)MathF.Round(pixelSize * 64);
        GlyphKey key = new(face.Id, size, glyph, (byte)subpixel);
        if (_glyphs.TryGetValue(key, out AtlasGlyph found))
        {
            return found;
        }

        AtlasGlyph drawn = Draw(face, size / 64f, glyph, subpixel);
        _glyphs.Add(key, drawn);
        return drawn;
    }

    /// <summary>Sends the glyphs drawn since the last upload to the GPU; leaves every page readable by shaders.</summary>
    public void Upload(ICommandList commands)
    {
        long total = 0;
        foreach (Page page in _pages)
        {
            if (page.HasChanges)
            {
                total += AlignedSize(page);
            }
        }

        if (total == 0)
        {
            return;
        }

        _slot = (_slot + 1) % FramesInFlight;
        IBuffer upload = UploadBuffer(total);
        long offset = 0;
        foreach (Page page in _pages)
        {
            if (!page.HasChanges)
            {
                continue;
            }

            int width = page.Right - page.Left;
            int height = page.Bottom - page.Top;
            int pitch = Format.GetCopyRowPitch(width);
            for (int y = 0; y < height; y++)
            {
                int start = ((page.Top + y) * PageSize) + page.Left;
                ReadOnlySpan<byte> row = page.Pixels.AsSpan(start, width);
                upload.Write(row, offset + ((long)y * pitch));
            }

            commands.Barrier(page.Texture, ResourceState.CopyDestination);
            commands.CopyBufferToTexture(upload, offset, page.Texture, page.Left, page.Top, width, height);
            commands.Barrier(page.Texture, ResourceState.ShaderRead);
            offset += AlignedSize(page);
            page.ClearChanges();
        }
    }

    public void Dispose()
    {
        foreach (Page page in _pages)
        {
            page.Texture.Dispose();
        }

        foreach (IBuffer? upload in _uploads)
        {
            upload?.Dispose();
        }
    }

    private static long AlignedSize(Page page)
    {
        int width = page.Right - page.Left;
        int height = page.Bottom - page.Top;
        long size = (long)Format.GetCopyRowPitch(width) * height;
        const int alignment = 512;
        return (size + alignment - 1) / alignment * alignment;
    }

    private AtlasGlyph Draw(FontFace face, float pixelSize, ushort glyph, int subpixel)
    {
        GlyphsDrawn++;
        using SKFont font = face.CreateSkiaFont(pixelSize);
        ReadOnlySpan<ushort> glyphs = [glyph];
        Span<float> widths = stackalloc float[1];
        Span<SKRect> bounds = stackalloc SKRect[1];
        font.GetGlyphWidths(glyphs, widths, bounds);
        SKRect box = bounds[0];
        if (box.Width <= 0 || box.Height <= 0)
        {
            return default;
        }

        // A pixel more on each side than the outline reaches, for the smoothed edge and the quarter-pixel offset.
        int left = (int)MathF.Floor(box.Left) - 1;
        int top = (int)MathF.Floor(box.Top) - 1;
        int right = (int)MathF.Ceiling(box.Right) + 2;
        int bottom = (int)MathF.Ceiling(box.Bottom) + 1;
        int width = right - left;
        int height = bottom - top;
        SKImageInfo info = new(width, height, SKColorType.Alpha8, SKAlphaType.Premul);
        using SKBitmap bitmap = new(info);
        using (SKCanvas canvas = new(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using SKPaint paint = new() { Color = SKColors.White, IsAntialias = true };
            using SKTextBlobBuilder builder = new();
            SKPositionedRunBuffer run = builder.AllocatePositionedRun(font, 1);
            run.SetGlyphs(glyphs);
            ReadOnlySpan<SKPoint> positions = [new SKPoint(-left + ((float)subpixel / Subpixels), -top)];
            run.SetPositions(positions);
            using SKTextBlob? blob = builder.Build();
            if (blob is not null)
            {
                canvas.DrawText(blob, 0, 0, paint);
            }
        }

        Page page = Place(width + (Padding * 2), height + (Padding * 2), out int x, out int y);
        ReadOnlySpan<byte> pixels = bitmap.GetPixelSpan();
        int rowBytes = bitmap.RowBytes;
        for (int row = 0; row < height; row++)
        {
            ReadOnlySpan<byte> source = pixels.Slice(row * rowBytes, width);
            int start = ((y + Padding + row) * PageSize) + x + Padding;
            source.CopyTo(page.Pixels.AsSpan(start, width));
        }

        page.Change(x, y, width + (Padding * 2), height + (Padding * 2));
        float u0 = (float)(x + Padding) / PageSize;
        float v0 = (float)(y + Padding) / PageSize;
        float u1 = (float)(x + Padding + width) / PageSize;
        float v1 = (float)(y + Padding + height) / PageSize;
        Vector4 uv = new(u0, v0, u1, v1);
        return new AtlasGlyph(page.Texture.BindlessIndex, uv, width, height, left, top);
    }

    private Page Place(int width, int height, out int x, out int y)
    {
        if (_pages.Count > 0 && _pages[^1].Packer.TryPlace(width, height, out x, out y))
        {
            return _pages[^1];
        }

        Page page = new(_device, _pages.Count);
        _pages.Add(page);
        if (!page.Packer.TryPlace(width, height, out x, out y))
        {
            throw new InvalidOperationException($"A glyph of {width} by {height} pixels is larger than an atlas page.");
        }

        return page;
    }

    private IBuffer UploadBuffer(long size)
    {
        IBuffer? upload = _uploads[_slot];
        if (upload is not null && upload.Description.Size >= size)
        {
            return upload;
        }

        upload?.Dispose();
        BufferDescription description = new(size, BufferUsage.CopySource, MemoryLocation.Upload) { Name = $"Glyph atlas upload {_slot}" };
        upload = _device.CreateBuffer(description);
        _uploads[_slot] = upload;
        return upload;
    }

    private readonly record struct GlyphKey(int Face, int Size, ushort Glyph, byte Subpixel);

    /// <summary>One page texture, its pixels in memory, and the rectangle changed since its last upload.</summary>
    private sealed class Page
    {
        public Page(IGraphicsDevice device, int index)
        {
            TextureDescription description = new(PageSize, PageSize, Format, TextureUsage.ShaderRead | TextureUsage.CopyDestination) { Name = $"Glyph atlas {index}" };
            Texture = device.CreateTexture(description, Pixels);
        }

        public ITexture Texture { get; }

        public byte[] Pixels { get; } = new byte[PageSize * PageSize];

        public ShelfPacker Packer { get; } = new(PageSize, PageSize);

        public int Left { get; private set; } = PageSize;

        public int Top { get; private set; } = PageSize;

        public int Right { get; private set; }

        public int Bottom { get; private set; }

        public bool HasChanges => Right > Left;

        public void Change(int x, int y, int width, int height)
        {
            Left = Math.Min(Left, x);
            Top = Math.Min(Top, y);
            Right = Math.Max(Right, x + width);
            Bottom = Math.Max(Bottom, y + height);
        }

        public void ClearChanges()
        {
            Left = PageSize;
            Top = PageSize;
            Right = 0;
            Bottom = 0;
        }
    }
}
