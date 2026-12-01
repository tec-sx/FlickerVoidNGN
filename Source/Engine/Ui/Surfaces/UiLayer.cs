using Avalonia;
using Avalonia.Media.Imaging;

namespace FlickerVoid.Engine.Ui.Surfaces;

/// <summary>
/// One part of a surface drawn on its own, such as the minimap: a control drawn into a bitmap its size each frame, so a part that
/// changes costs its own pixels rather than the whole window's, and compared with its last drawing to tell where it changed.
/// </summary>
internal sealed unsafe class UiLayer(Visual visual) : IDisposable
{
    private RenderTargetBitmap? _bitmap;
    private byte[] _previous = [];

    public Visual Visual { get; } = visual;

    /// <summary>Where it stands on the surface, in whole pixels; empty before its first drawing.</summary>
    public PixelRect Bounds { get; private set; }

    /// <summary>Its last drawing: BGRA rows as wide as <see cref="Bounds"/>, alpha premultiplied.</summary>
    public byte[] Pixels { get; private set; } = [];

    /// <summary>Whether the frame found it among the surface's parts.</summary>
    public bool Found { get; set; }

    /// <summary>Draws the control standing at <paramref name="bounds"/>; returns the part of the surface that looks different, empty when nothing does.</summary>
    public PixelRect Draw(PixelRect bounds)
    {
        PixelRect before = Bounds;
        bool resized = _bitmap is null || bounds.Width != before.Width || bounds.Height != before.Height;
        if (resized)
        {
            _bitmap?.Dispose();
            PixelSize size = new(bounds.Width, bounds.Height);
            _bitmap = new RenderTargetBitmap(size);
            Pixels = new byte[bounds.Width * bounds.Height * 4];
            _previous = new byte[Pixels.Length];
        }

        Bounds = bounds;
        RenderTargetBitmap bitmap = _bitmap!;
        bitmap.Render(Visual);
        (_previous, Pixels) = (Pixels, _previous);
        PixelRect area = new(0, 0, bounds.Width, bounds.Height);
        fixed (byte* pixels = Pixels)
        {
            bitmap.CopyPixels(area, (nint)pixels, Pixels.Length, bounds.Width * 4);
        }

        if (resized || bounds.Position != before.Position)
        {
            return Union(before, bounds);
        }

        PixelRect changed = PixelChanges.Find(Pixels, _previous, bounds.Width, bounds.Height);
        if (changed.Width == 0)
        {
            return default;
        }

        return changed.Translate(new PixelVector(bounds.X, bounds.Y));
    }

    public void Dispose()
    {
        _bitmap?.Dispose();
    }

    /// <summary>The smallest rectangle holding both; an empty one adds nothing.</summary>
    public static PixelRect Union(PixelRect first, PixelRect second)
    {
        if (first.Width == 0 || first.Height == 0)
        {
            return second;
        }

        if (second.Width == 0 || second.Height == 0)
        {
            return first;
        }

        return first.Union(second);
    }
}
