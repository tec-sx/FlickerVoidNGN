using FlickerVoid.EditorLegacy.Assets;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Tests;

/// <summary>Builds a finder over a temporary content folder holding the files given.</summary>
internal sealed class ContentFileFinderTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public ContentFileFinderTestsBuilder()
    {
        Directory.CreateDirectory(_folder);
    }

    public ContentFileFinderTestsBuilder WithFile(string path, string contents)
    {
        string fullPath = Path.Combine(_folder, path);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(fullPath, contents);
        return this;
    }

    public ContentFileFinder Build()
    {
        ContentManager content = new(_folder);
        return new ContentFileFinder(content);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
