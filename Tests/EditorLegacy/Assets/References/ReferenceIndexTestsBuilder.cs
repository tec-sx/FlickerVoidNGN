using FlickerVoid.EditorLegacy.Assets.References;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EditorLegacy.Assets.Tests.References;

/// <summary>
/// A content folder and a code folder holding the files given, a game that registers a <c>signpost</c> component and an
/// <c>errand</c> data asset, and the reference index over them.
/// </summary>
internal sealed class ReferenceIndexTestsBuilder : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "FlickerVoidReferenceIndexTests", Path.GetRandomFileName());
    private readonly Game _game = new(NullLoggerFactory.Instance);

    public ReferenceIndexTestsBuilder()
    {
        Directory.CreateDirectory(ContentFolder);
        Directory.CreateDirectory(CodeFolder);
        _game.Spawner.Register("signpost", ReferenceIndexTestsJsonContext.Default.Signpost);
        _game.Data.AddResolver(ReferenceIndexTestsJsonContext.Default);
        _game.Data.Register<Errand>("errand");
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
        ReferenceIndex index = new(Content, () => _game, CodeFolder);
        index.Build();
        return index;
    }

    public void Dispose()
    {
        _game.Dispose();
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
