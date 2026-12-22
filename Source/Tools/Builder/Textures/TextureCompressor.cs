using BCnEncoder.Encoder;
using BCnEncoder.Shared;
using Straylight.Tools.Builder.Formats;
using StbImageSharp;
using EncoderPixelFormat = BCnEncoder.Encoder.PixelFormat;
using PixelFormat = Straylight.Engine.Managers.Graphics.Textures.PixelFormat;

namespace Straylight.Tools.Builder.Textures;

/// <summary>Decodes images (PNG, JPEG, TGA, BMP), or takes raw texels, and compresses them with their full mip chain: colors to BC7, sRGB, and one channel of numbers to BC4.</summary>
public static class TextureCompressor
{
    public static DdsImage Compress(byte[] encodedImage)
    {
        ImageResult decoded = ImageResult.FromMemory(encodedImage, ColorComponents.RedGreenBlueAlpha);
        return Compress(decoded.Data, decoded.Width, decoded.Height, PixelFormat.Bc7UNormSrgb);
    }

    /// <summary>Compresses RGBA texels, rows from the top, as <see cref="PixelFormat.Bc7UNormSrgb"/> color, or their red as <see cref="PixelFormat.Bc4UNorm"/>.</summary>
    public static DdsImage Compress(byte[] rgba, int width, int height, PixelFormat format)
    {
        CompressionFormat compression = CompressionFormat.Bc7;
        if (format == PixelFormat.Bc4UNorm)
        {
            compression = CompressionFormat.Bc4;
        }

        BcEncoder encoder = new(compression);
        encoder.OutputOptions.GenerateMipMaps = true;
        encoder.OutputOptions.Quality = CompressionQuality.Balanced;
        byte[][] levels = encoder.EncodeToRawBytes(rgba, width, height, EncoderPixelFormat.Rgba32);
        byte[] data = [.. levels.SelectMany(static level => level)];
        return new DdsImage(width, height, format, levels.Length, data);
    }
}
