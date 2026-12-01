using System.Runtime.InteropServices;

using HarfBuzzSharp;

using SkiaSharp;

namespace FlickerVoid.Engine.Ui.Text;

/// <summary>
/// A font file the interface's text is set in: HarfBuzz shapes text with it and Skia draws its glyphs, as Avalonia does. One face
/// per file, such as a regular and a semi-bold weight.
/// </summary>
public sealed class FontFace : IDisposable
{
    private static int _nextId;

    private readonly Blob _blob;
    private readonly Face _face;

    private FontFace(byte[] data)
    {
        Id = Interlocked.Increment(ref _nextId);
        _blob = CreateBlob(data);
        _face = new Face(_blob, 0);
        Shaper = new Font(_face);
        Shaper.SetFunctionsOpenType();
        UnitsPerEm = _face.UnitsPerEm;
        using SKData skiaData = SKData.CreateCopy(data);
        Typeface = SKTypeface.FromData(skiaData) ?? throw new ArgumentException("The data is not a font Skia can read.", nameof(data));
        Shaper.TryGetHorizontalFontExtents(out FontExtents extents);
        Ascender = extents.Ascender;
        Descender = extents.Descender;
        LineGap = extents.LineGap;
    }

    /// <summary>Tells glyphs of different faces apart in the glyph atlas.</summary>
    public int Id { get; }

    public int UnitsPerEm { get; }

    /// <summary>How far the font reaches above the baseline, in font units.</summary>
    public int Ascender { get; }

    /// <summary>How far the font reaches below the baseline, in font units, negative.</summary>
    public int Descender { get; }

    public int LineGap { get; }

    internal Font Shaper { get; }

    internal SKTypeface Typeface { get; }

    public static FontFace FromFile(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        return new FontFace(data);
    }

    public static FontFace FromBytes(byte[] data) => new(data);

    /// <summary>
    /// A Skia font at a size in pixels, set up as Avalonia draws text into a bitmap: full hinting, glyphs placed at quarter pixels,
    /// grey edges, metrics unhinted.
    /// </summary>
    public SKFont CreateSkiaFont(float pixelSize)
    {
        return new SKFont(Typeface, pixelSize)
        {
            LinearMetrics = true,
            Hinting = SKFontHinting.Full,
            Subpixel = true,
            Edging = SKFontEdging.Antialias,
            BaselineSnap = true,
        };
    }

    /// <summary>
    /// The font's bytes in native memory that HarfBuzz frees with the blob. HarfBuzzSharp's <c>Blob.FromStream</c> hands HarfBuzz an
    /// unpinned managed array, which the garbage collector moves or frees while the face still reads it.
    /// </summary>
    private static unsafe Blob CreateBlob(byte[] data)
    {
        nint memory = (nint)NativeMemory.Alloc((nuint)data.Length);
        data.CopyTo(new Span<byte>((void*)memory, data.Length));
        return new Blob(memory, data.Length, MemoryMode.ReadOnly, () => NativeMemory.Free((void*)memory));
    }

    public void Dispose()
    {
        Typeface.Dispose();
        Shaper.Dispose();
        _face.Dispose();
        _blob.Dispose();
    }
}
