using System;
using System.Globalization;
using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using Straylight.Editor.Game;

namespace Straylight.Editor.Viewports;

/// <summary>A drawn picture as a bitmap to show.</summary>
public sealed class TilePictureConverter : IValueConverter
{
    public static TilePictureConverter Instance { get; } = new TilePictureConverter();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        TilePicture? picture = value as TilePicture;
        if (picture is null)
        {
            return null;
        }

        PixelSize size = new PixelSize(picture.Width, picture.Height);
        Avalonia.Vector dpi = new Avalonia.Vector(96, 96);
        WriteableBitmap bitmap = new WriteableBitmap(size, dpi, PixelFormats.Rgba8888, AlphaFormat.Premul);
        using ILockedFramebuffer frame = bitmap.Lock();
        int rowBytes = picture.Width * 4;
        for (int y = 0; y < picture.Height; y++)
        {
            nint row = frame.Address + (y * frame.RowBytes);
            Marshal.Copy(picture.Pixels, y * rowBytes, row, rowBytes);
        }

        return bitmap;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
