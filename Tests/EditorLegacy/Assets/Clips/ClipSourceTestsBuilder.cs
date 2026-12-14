using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Clips;

/// <summary>A content folder of its own for <see cref="Assets.Clips.ClipSource"/>, with the files written into it.</summary>
internal sealed class ClipSourceTestsBuilder : IDisposable
{
    private readonly string _folder;

    public ClipSourceTestsBuilder()
    {
        string name = Path.GetRandomFileName();
        _folder = Path.Combine(Path.GetTempPath(), name);
        Directory.CreateDirectory(_folder);
        Content = new ContentManager(_folder);
    }

    public ContentManager Content { get; }

    public ClipSourceTestsBuilder WithFile(string path, string text)
    {
        string fullPath = Path.Combine(_folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, text);
        return this;
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }
}
