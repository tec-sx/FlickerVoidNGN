using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

/// <summary>A folder of Content for music tests, with sound files written into it and a preview that plays from it; deleted on dispose.</summary>
internal sealed class MusicTestContent : IDisposable
{
    private MusicPreview? _preview;

    public MusicTestContent()
    {
        Directory.CreateDirectory(Folder);
    }

    public string Folder { get; } = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    /// <summary>Writes a mono 48 kHz sound file of a saw tone peaking near 0.3.</summary>
    public MusicTestContent WithWav(string name, double seconds)
    {
        int frames = (int)(48000 * seconds);
        byte[] bytes = Wav(frames);
        string path = Path.Combine(Folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return this;
    }

    public MusicTestContent WithText(string name, string text)
    {
        string path = Path.Combine(Folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return this;
    }

    public MusicPreview Preview()
    {
        if (_preview is null)
        {
            ContentManager content = new(Folder);
            _preview = new MusicPreview(content);
        }

        return _preview;
    }

    public void Dispose()
    {
        _preview?.Dispose();
        Directory.Delete(Folder, true);
    }

    private static byte[] Wav(int frames)
    {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        int bytes = frames * 2;
        writer.Write("RIFF"u8.ToArray());
        writer.Write(36 + bytes);
        writer.Write("WAVEfmt "u8.ToArray());
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(48000);
        writer.Write(96000);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8.ToArray());
        writer.Write(bytes);
        for (int frame = 0; frame < frames; frame++)
        {
            writer.Write((short)(frame % 100 * 100));
        }

        writer.Flush();
        return stream.ToArray();
    }
}
