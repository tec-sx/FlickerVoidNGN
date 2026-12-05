using FlickerVoid.Tools.Builder.Textures;

namespace FlickerVoid.Tools.Builder.Tests.Textures;

/// <summary>Makes caches over a new temporary folder, deleted when disposed.</summary>
internal sealed class TextureCacheTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public TextureCache Build() => new(_folder);

    /// <summary>A 4x4 image of one colour, RGBA rows from the top.</summary>
    public static byte[] Solid(byte red, byte green, byte blue)
    {
        byte[] rgba = new byte[4 * 4 * 4];
        for (int texel = 0; texel < 16; texel++)
        {
            rgba[texel * 4] = red;
            rgba[(texel * 4) + 1] = green;
            rgba[(texel * 4) + 2] = blue;
            rgba[(texel * 4) + 3] = 255;
        }

        return rgba;
    }

    /// <summary>Makes the cache's entries look last read that long ago.</summary>
    public void AgeEntries(TimeSpan age)
    {
        DateTime then = DateTime.UtcNow - age;
        foreach (string path in Directory.GetFiles(_folder))
        {
            File.SetLastWriteTimeUtc(path, then);
        }
    }

    /// <summary>Cuts every entry short, as a builder stopped halfway through writing would leave it.</summary>
    public void TruncateEntries()
    {
        foreach (string path in Directory.GetFiles(_folder, "*.dds"))
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Write);
            stream.SetLength(10);
        }
    }

    public void Prune() => TextureCache.Prune(_folder, DateTime.UtcNow);

    public int CountEntries() => Directory.Exists(_folder) ? Directory.GetFiles(_folder, "*.dds").Length : 0;

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
