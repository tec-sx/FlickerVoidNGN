using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using Straylight.Editor.Core.Water;
using Straylight.Extensions.Water.Looks;

namespace Straylight.Editor.Viewports;

/// <summary>The small picture of a look of water: a shore running into its depths.</summary>
public sealed class WaterLookPicture : Control
{
    public static readonly StyledProperty<WaterLook?> LookProperty = AvaloniaProperty.Register<WaterLookPicture, WaterLook?>(nameof(Look));

    private const int Wide = 160;
    private const int High = 100;

    private WriteableBitmap? _picture;

    static WaterLookPicture()
    {
        AffectsRender<WaterLookPicture>(LookProperty);
    }

    public WaterLook? Look
    {
        get { return GetValue(LookProperty); }
        set { SetValue(LookProperty, value); }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = Wide / 2;
        if (!double.IsInfinity(availableSize.Width))
        {
            width = availableSize.Width;
        }

        return new Size(width, width * High / Wide);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LookProperty)
        {
            _picture = null;
        }
    }

    public override void Render(DrawingContext context)
    {
        WaterLook? look = Look;
        if (look is null || Bounds.Width <= 0)
        {
            return;
        }

        WriteableBitmap? picture = _picture;
        if (picture is null)
        {
            picture = Paint(look);
            _picture = picture;
        }

        Rect all = new Rect(0, 0, Bounds.Width, Bounds.Height);
        RoundedRect rounded = new RoundedRect(all, 3);
        using DrawingContext.PushedState clipped = context.PushClip(rounded);
        context.DrawImage(picture, all);
    }

    private static WriteableBitmap Paint(WaterLook look)
    {
        byte[] pixels = new byte[Wide * High * 4];
        WaterLookPainter.Paint(look, pixels, Wide, High);
        PixelSize size = new PixelSize(Wide, High);
        Vector dpi = new Vector(96, 96);
        WriteableBitmap picture = new WriteableBitmap(size, dpi, PixelFormats.Rgba8888, AlphaFormat.Opaque);
        using (ILockedFramebuffer frame = picture.Lock())
        {
            for (int row = 0; row < High; row++)
            {
                nint to = frame.Address + (row * frame.RowBytes);
                Marshal.Copy(pixels, row * Wide * 4, to, Wide * 4);
            }
        }

        return picture;
    }
}
