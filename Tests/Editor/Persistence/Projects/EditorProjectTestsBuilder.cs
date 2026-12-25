using Straylight.Editor.Persistence.Projects;
using Straylight.Editor.Tests;

namespace Straylight.Editor.Persistence.Tests.Projects;

/// <summary>Opens projects in a temporary folder with a builder that only records what it was asked to build.</summary>
internal sealed class EditorProjectTestsBuilder : IDisposable
{
    private readonly List<string> _built = [];
    private readonly IProjectBuilder _builder = Substitute.For<IProjectBuilder>();

    public EditorProjectTestsBuilder()
    {
        string folderName = Path.GetRandomFileName();
        Folder = Path.Combine(Path.GetTempPath(), folderName);
        Directory.CreateDirectory(Folder);
        _builder.Build(Arg.Any<string>(), Arg.Any<IProgress<BuildProgress>?>()).Returns(call =>
        {
            _built.Add(call.ArgAt<string>(0));
            Progress = call.ArgAt<IProgress<BuildProgress>?>(1);
            return TestProject.Build(call.ArgAt<string>(0));
        });
    }

    public string Folder { get; }

    public IReadOnlyList<string> Built => _built;

    /// <summary>The progress the last build was given to report to.</summary>
    public IProgress<BuildProgress>? Progress { get; private set; }

    /// <summary>A project file in the folder's own Config, with no C# project beside it.</summary>
    public string WithConfig(string json)
    {
        string file = Path.Combine(Folder, "Config", "Hollow.slproject");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, json);
        return file;
    }

    /// <summary>A project with its game in Source.</summary>
    public string WithProject(string json = "{ }")
    {
        return TestProject.Write(Folder, "Hollow", json);
    }

    public EditorProjectTestsBuilder WithFile(string name)
    {
        string path = Path.Combine(Folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
        return this;
    }

    public EditorProject Open(string file, IProgress<BuildProgress>? progress = null) => EditorProject.Open(file, _builder, progress);

    public void Dispose()
    {
        Directory.Delete(Folder, recursive: true);
    }
}
