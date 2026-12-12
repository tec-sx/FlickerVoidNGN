namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>Builds a repository on disk out of solution and project files, and reads its project graph.</summary>
internal sealed class ProjectGraphTestsBuilder : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("layers-");

    public string Root => _root.FullName;

    public ProjectGraphTestsBuilder WithFile(string path, string text)
    {
        string full = Path.Combine(_root.FullName, path);
        string? folder = Path.GetDirectoryName(full);
        Directory.CreateDirectory(folder!);
        File.WriteAllText(full, text);
        return this;
    }

    /// <summary>Writes a project file with references written as given.</summary>
    public ProjectGraphTestsBuilder WithProject(string path, params string[] references)
    {
        string items = string.Concat(references.Select(reference => $"""<ProjectReference Include="{reference}" />"""));
        string text = $"""<Project Sdk="Microsoft.NET.Sdk"><ItemGroup>{items}</ItemGroup></Project>""";
        return WithFile(path, text);
    }

    public ProjectGraph Read(params string[] solutions)
    {
        return ProjectGraph.Read(_root.FullName, solutions);
    }

    public void Dispose()
    {
        _root.Delete(true);
    }
}
