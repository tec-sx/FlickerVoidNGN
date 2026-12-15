using System.Buffers.Binary;
using System.Security.Cryptography;

using Straylight.Engine.Managers.Graphics.Textures;

using StbImageSharp;

using FlickerVoid.Tools.Builder.Formats;

namespace FlickerVoid.Tools.Builder.Textures;

/// <summary>
/// Keeps each texture <see cref="TextureCompressor"/> made in a folder by a hash of what it was made from, so building the same
/// image again (a model reimported with other settings, a texture whose settings changed back) reads it instead of compressing
/// it anew, which takes BC7 tens of seconds for a large image. Entries no build read for <see cref="KeepTime"/> are deleted.
/// </summary>
public sealed class TextureCache(string folder)
{
    /// <summary>Changes whenever the compressor would make other bytes from the same image, so older entries are not read.</summary>
    private const int Version = 1;

    /// <summary>How long an entry no build reads is kept.</summary>
    public static readonly TimeSpan KeepTime = TimeSpan.FromDays(30);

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
            Touch(path);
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

    /// <summary>Deletes the entries of a cache folder that no build read for <see cref="KeepTime"/> before <paramref name="now"/>.</summary>
    public static void Prune(string folder, DateTime now)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        DateTime oldest = now - KeepTime;
        foreach (string path in Directory.EnumerateFiles(folder))
        {
            try
            {
                DateTime used = File.GetLastWriteTimeUtc(path);
                if (used < oldest)
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Another builder reading or writing it; a later build prunes it.
            }
        }
    }

    /// <summary>Marks an entry as read now, so pruning keeps it.</summary>
    private static void Touch(string path)
    {
        try
        {
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Another builder holding it; it was read now all the same.
        }
    }

    /// <summary>
    /// Writes whole, under a name of its own first, so two builders never read half an entry; an entry that can't be written
    /// (another builder moving its copy over it) is left to the next build, as the texture was made all the same.
    /// </summary>
    private void Write(string path, DdsImage image)
    {
        string written = $"{path}.{Environment.ProcessId}.new";
        try
        {
            Directory.CreateDirectory(folder);
            using (FileStream stream = File.Create(written))
            {
                image.Write(stream);
            }

            File.Move(written, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TryDelete(written);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Pruned by a later build.
        }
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
