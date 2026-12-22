using System.Runtime.InteropServices;

using Straylight.Engine.Managers.Graphics.Textures;

using StbImageSharp;

using Straylight.Tools.Builder.Formats;

namespace Straylight.Tools.Builder.Textures;

/// <summary>
/// Reads an image as a mask: every channel as 16 bits (an 8-bit image widened), kept linear in half floats, one level. A grey
/// image holds red alone, a quarter of the memory, which a shader reads with green and blue 0 and alpha 1.
/// </summary>
internal static class MaskDecoder
{
    private const int Channels = 4;
    private const int GreyChannels = 2;

    public static unsafe DdsImage Decode(byte[] encoded)
    {
        using MemoryStream stream = new(encoded);
        StbImage.stbi__context context = new(stream);
        int width;
        int height;
        int components;
        ushort* texels = (ushort*)StbImage.stbi__load_and_postprocess_16bit(context, &width, &height, &components, Channels);
        if (texels is null)
        {
            throw new InvalidDataException($"The mask could not be read: {StbImage.stbi__g_failure_reason}.");
        }

        try
        {
            int kept = Channels;
            PixelFormat format = PixelFormat.Rgba16Float;
            if (components <= GreyChannels)
            {
                kept = 1;
                format = PixelFormat.R16Float;
            }

            int count = width * height;
            Half[] halves = new Half[count * kept];
            for (int texel = 0; texel < count; texel++)
            {
                for (int channel = 0; channel < kept; channel++)
                {
                    float value = texels[(texel * Channels) + channel] / (float)ushort.MaxValue;
                    halves[(texel * kept) + channel] = (Half)value;
                }
            }

            byte[] data = MemoryMarshal.AsBytes(halves.AsSpan()).ToArray();
            return new DdsImage(width, height, format, 1, data);
        }
        finally
        {
            // StbImageSharp allocates its results with Marshal.AllocHGlobal.
            Marshal.FreeHGlobal((nint)texels);
        }
    }
}
