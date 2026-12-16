using Straylight.Editor.Assets.References;
using Straylight.Editor.Assets;

namespace Straylight.Editor.Assets.Tests.References;

/// <summary>
/// A content folder and a code folder holding the files given, and the reference index over them.
/// </summary>
internal sealed class ReferenceIndexTestsBuilder : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "FlickerVoidReferenceIndexTests", Path.GetRandomFileName());

    public ReferenceIndexTestsBuilder()
    {
        Directory.CreateDirectory(ContentFolder);
        Directory.CreateDirectory(CodeFolder);
        Content = new ContentManager(ContentFolder);
    }

    public string ContentFolder => Path.Combine(_root, "Content");

    public string CodeFolder => Path.Combine(_root, "Source");

    public ContentManager Content { get; }

    public ReferenceIndexTestsBuilder WithFile(string path, string contents)
    {
        Write(ContentFolder, path, contents);
        return this;
    }

    /// <summary>The project file beside the content folder, as a project keeps it.</summary>
    public ReferenceIndexTestsBuilder WithProject(string name, string contents)
    {
        Write(_root, name, contents);
        return this;
    }

    public ReferenceIndexTestsBuilder WithCode(string path, string contents)
    {
        Write(CodeFolder, path, contents);
        return this;
    }

    public ReferenceIndex Build()
    {
        ReferenceIndex index = new(Content, CodeFolder);
        index.Build();
        return index;
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private static void Write(string folder, string path, string contents)
    {
        string fullPath = Path.Combine(folder, path);
        string parent = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(parent);
        File.WriteAllText(fullPath, contents);
    }
}
