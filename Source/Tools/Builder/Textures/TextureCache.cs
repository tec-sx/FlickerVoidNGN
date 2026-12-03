using System.Buffers.Binary;
using System.Security.Cryptography;

using FlickerVoid.Engine.Graphics.Textures;

using StbImageSharp;

namespace FlickerVoid.Tools.Builder.Textures;

/// <summary>
/// Keeps each texture <see cref="TextureCompressor"/> made in a folder by a hash of what it was made from, so building the same
/// image again (a model reimported with other settings, a texture whose settings changed back) reads it instead of compressing
/// it anew, which takes BC7 tens of seconds for a large image.
/// </summary>
public sealed class TextureCache(string folder)
{
    /// <summary>Changes whenever the compressor would make other bytes from the same image, so older entries are not read.</summary>
    private const int Version = 1;

    /// <summary>How many textures were read from the cache rather than compressed.</summary>
    public int Hits { get; private set; }

    /// <summary>Compresses an encoded image (PNG, JPEG, TGA, BMP) as sRGB color, keyed by its encoded bytes so a hit skips decoding.</summary>
    public DdsImage Compress(byte[] encodedImage)
    {
        string key = Hash(encodedImage, 0, 0, PixelFormat.None);
        return ReadOrMake(key, () =>
        {
            ImageResult decoded = ImageResult.FromMemory(encodedImage, ColorComponents.RedGreenBlueAlpha);
            return TextureCompressor.Compress(decoded.Data, decoded.Width, decoded.Height, PixelFormat.Bc7UNormSrgb);
        });
    }

    /// <summary>Compresses RGBA texels as <see cref="TextureCompressor.Compress(byte[], int, int, PixelFormat)"/> does.</summary>
    public DdsImage Compress(byte[] rgba, int width, int height, PixelFormat format)
    {
        string key = Hash(rgba, width, height, format);
        return ReadOrMake(key, () => TextureCompressor.Compress(rgba, width, height, format));
    }

    private DdsImage ReadOrMake(string key, Func<DdsImage> make)
    {
        string path = Path.Combine(folder, key + ".dds");
        if (TryRead(path) is { } cached)
        {
            Hits++;
            return cached;
        }

        DdsImage made = make();
        Write(path, made);
        return made;
    }

    private static DdsImage? TryRead(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using FileStream stream = File.OpenRead(path);
            return DdsImage.Read(stream);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Writes whole, under a name of its own first, so two builders never read half an entry.</summary>
    private void Write(string path, DdsImage image)
    {
        Directory.CreateDirectory(folder);
        string written = $"{path}.{Environment.ProcessId}.new";
        using (FileStream stream = File.Create(written))
        {
            image.Write(stream);
        }

        File.Move(written, path, overwrite: true);
    }

    private static string Hash(byte[] data, int width, int height, PixelFormat format)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> header = stackalloc byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(header, Version);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], width);
        BinaryPrimitives.WriteInt32LittleEndian(header[8..], height);
        BinaryPrimitives.WriteInt32LittleEndian(header[12..], (int)format);
        hash.AppendData(header);
        hash.AppendData(data);
        byte[] digest = hash.GetHashAndReset();
        return Convert.ToHexStringLower(digest);
    }
}
