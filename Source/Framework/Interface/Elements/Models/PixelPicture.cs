using System;

namespace Straylight.Framework.Elements.Models;

/// <summary>A picture a model has as pixels, not as a file: the picture kept with a save.</summary>
public sealed class PixelPicture
{
    public readonly int Width;
    public readonly int Height;

    /// <summary>Red, green and blue, a byte each, row by row from the top left.</summary>
    public readonly byte[] Pixels;

    public PixelPicture(int width, int height, byte[] pixels)
    {
        if (width < 1 || height < 1 || pixels.Length != width * height * 3)
        {
            throw new ArgumentException("A picture has three bytes for each of its pixels.", nameof(pixels));
        }

        Width = width;
        Height = height;
        Pixels = pixels;
    }
}
